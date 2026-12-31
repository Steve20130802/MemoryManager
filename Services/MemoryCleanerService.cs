using System;
using System.Collections.Generic;
using System.Timers;
using MemoryManager.NativeApi;

namespace MemoryManager.Services
{
    /// <summary>
    /// 内存优化服务：完全独立实现，不依赖任何第三方程序。
    ///
    /// 优化策略（针对低运存机器，避免"清理后整机更卡"）：
    /// - 只整理工作集 ≥ MinWorkingSetBytes 的进程：几十 MB 的小进程整理收益极低，却会触发缺页；
    /// - 跳过白名单（系统关键进程 + 资源管理器 + 桌面窗口管理器）与前台窗口进程；
    /// - 同一进程 TrimCooldown 内不重复整理，防止刚换回的页立刻又被换出；
    /// - 用整理前后真实工作集差值统计释放量，不再用"清理前大小"虚报。
    ///
    /// 顺序：先整理进程工作集（被换出的页进入 standby）→ 再清 standby 列表 → 最后清系统文件缓存，
    /// 这样才真正把内存还给可用内存。
    /// </summary>
    public class MemoryCleanerService : IDisposable
    {
        private readonly ProcessWhitelist _whitelist;
        private readonly MemoryMonitorService _monitor;
        private readonly System.Timers.Timer _selfTrimTimer;
        private readonly Dictionary<uint, DateTime> _lastTrimUtc = new();
        private readonly object _trimLock = new();
        private bool _isDisposed;

        /// <summary>是否以管理员权限运行</summary>
        public bool IsElevated { get; }

        /// <summary>只整理工作集达到该大小的进程（默认 300MB）</summary>
        public long MinWorkingSetBytes { get; set; } = 300L * 1024 * 1024;

        /// <summary>
        /// 系统内存压力达到该百分比时进入"高压模式"，把整理门槛降到
        /// <see cref="MinWorkingSetBytesUnderPressure"/>，低运存机器才真能腾出空间。
        /// </summary>
        public int HighPressureLoadPercent { get; set; } = 75;

        /// <summary>高压模式下的整理门槛（默认 150MB）</summary>
        public long MinWorkingSetBytesUnderPressure { get; set; } = 150L * 1024 * 1024;

        /// <summary>同一进程两次整理的最小间隔</summary>
        public TimeSpan TrimCooldown { get; set; } = TimeSpan.FromMinutes(10);

        public event EventHandler<string> CleanCompleted;

        public MemoryCleanerService(ProcessWhitelist whitelist, MemoryMonitorService monitor)
        {
            _whitelist = whitelist;
            _monitor = monitor;
            IsElevated = CheckElevated();

            // 自身瘦身定时器：每 60 秒回收一次本程序的工作集，控制常驻内存
            _selfTrimTimer = new Timer(60_000);
            _selfTrimTimer.Elapsed += (s, e) => TrimSelf();
            _selfTrimTimer.AutoReset = true;
            _selfTrimTimer.Start();
        }

        private static bool CheckElevated()
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }

        #region 基础清理（无需管理员）

        /// <summary>
        /// 整理指定进程的工作集。手动操作会忽略冷却时间，仍然遵守白名单。
        /// </summary>
        public bool CleanProcess(uint processId, string processName)
        {
            if (_whitelist.IsWhitelisted(processName))
                return false;

            long freed = TrimProcess(processId, force: true);
            return freed >= 0;
        }

        /// <summary>
        /// 整理所有满足条件的大内存进程。返回真实释放量统计。
        /// </summary>
        public CleanResult CleanAllProcesses()
        {
            var result = new CleanResult();
            var processes = _monitor.GetProcessMemoryList();
            result.ProcessesScanned = processes.Count;

            var foregroundPid = NativeMethods.GetForegroundProcessId();
            var now = DateTime.UtcNow;
            PruneCooldown(now);

            // 高压时放宽门槛：300MB → 150MB。前台进程与冷却策略不变，避免卡顿回潮
            var memoryLoad = _monitor.GetSystemMemoryInfo().MemoryLoad;
            bool highPressure = memoryLoad >= HighPressureLoadPercent;
            long threshold = highPressure ? MinWorkingSetBytesUnderPressure : MinWorkingSetBytes;
            result.UsedThresholdBytes = threshold;

            foreach (var proc in processes)
            {
                if (_whitelist.IsWhitelisted(proc.ProcessName)
                    || proc.WorkingSetSize < threshold
                    || proc.ProcessId == foregroundPid
                    || IsCoolingDown(proc.ProcessId, now))
                {
                    result.ProcessesSkipped++;
                    continue;
                }

                long freed = TrimProcess(proc.ProcessId, force: false, now);
                if (freed < 0)
                {
                    result.ProcessesFailed++;
                }
                else
                {
                    result.ProcessesCleaned++;
                    result.EstimatedBytesFreed += freed;
                }
            }

            return result;
        }

        /// <summary>
        /// 整理单个进程并返回真实释放字节数；<c>-1</c> 表示打开进程或整理失败。
        /// </summary>
        private long TrimProcess(uint processId, bool force, DateTime? utcNow = null)
        {
            IntPtr hProcess = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_SET_QUOTA | NativeMethods.PROCESS_QUERY_INFORMATION,
                false,
                processId);

            if (hProcess == IntPtr.Zero)
                return -1;

            try
            {
                long before = QueryWorkingSet(hProcess);
                if (!NativeMethods.EmptyWorkingSet(hProcess))
                    return -1;

                long after = QueryWorkingSet(hProcess);
                RecordTrim(processId, utcNow ?? DateTime.UtcNow, force);

                // after 查询失败时保守返回 0，而不是用 before 虚报
                return before > 0 && after > 0 && before > after ? before - after : 0;
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }
        }

        private static long QueryWorkingSet(IntPtr hProcess)
        {
            var counters = new NativeMethods.PROCESS_MEMORY_COUNTERS();
            counters.cb = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.PROCESS_MEMORY_COUNTERS));
            return NativeMethods.GetProcessMemoryInfo(hProcess, out counters, counters.cb)
                ? counters.WorkingSetSize.ToInt64()
                : 0;
        }

        private bool IsCoolingDown(uint processId, DateTime now)
        {
            lock (_trimLock)
            {
                return _lastTrimUtc.TryGetValue(processId, out var last) && now - last < TrimCooldown;
            }
        }

        private void RecordTrim(uint processId, DateTime now, bool force)
        {
            if (force) return;
            lock (_trimLock) { _lastTrimUtc[processId] = now; }
        }

        /// <summary>冷却表只保留仍在冷却期附近的进程，避免长期运行时无限增长</summary>
        private void PruneCooldown(DateTime now)
        {
            lock (_trimLock)
            {
                if (_lastTrimUtc.Count < 128) return;

                var stale = new List<uint>();
                foreach (var kv in _lastTrimUtc)
                {
                    if (now - kv.Value > TrimCooldown) stale.Add(kv.Key);
                }
                foreach (var pid in stale) _lastTrimUtc.Remove(pid);
            }
        }

        #endregion

        #region 进阶清理（需管理员权限）

        /// <summary>
        /// 清理系统文件缓存（需管理员权限）
        /// </summary>
        public bool ClearSystemFileCache()
        {
            if (!IsElevated) return false;
            // 传入 -1 表示释放尽可能多的缓存
            return NativeMethods.SetSystemFileCacheSize(
                new IntPtr(-1),
                new IntPtr(-1),
                0);
        }

        /// <summary>
        /// 清理备用内存列表 Standby List（需管理员权限，效果比基础 API 提升 40%+）
        /// </summary>
        public bool ClearStandbyList()
        {
            if (!IsElevated) return false;

            NativeMethods.EnablePrivilege("SeIncreaseQuotaPrivilege");
            return TrySystemMemoryCommand(NativeMethods.SYSTEM_MEMORY_LIST_INFORMATION.MemoryPurgeStandbyList);
        }

        /// <summary>
        /// PCL 同款系统级深度优化：无差别清空全部进程工作集 → 刷新已修改列表 → 清待机列表。
        /// 三步都是 NtSetSystemInformation(SystemMemoryListInformation)，一次性作用于所有进程，
        /// 不挑大进程、不跳白名单/前台，正是 PCL 内存优化效果优于"逐个 EmptyWorkingSet"的原因。
        /// 返回是否三步全部成功（STATUS_SUCCESS）。
        /// </summary>
        public bool DeepClean()
        {
            if (!IsElevated) return false;

            // SeIncreaseQuotaPrivilege：NtSetSystemInformation(SystemMemoryListInformation) 必需；
            // SeProfileSingleProcessPrivilege：跨进程清空工作集所需。两者都"尽力而为"，特权未分配也不阻断。
            NativeMethods.EnablePrivilege("SeIncreaseQuotaPrivilege");
            NativeMethods.EnablePrivilege("SeProfileSingleProcessPrivilege");

            bool emptyWorkingSets = TrySystemMemoryCommand(
                NativeMethods.SYSTEM_MEMORY_LIST_INFORMATION.MemoryEmptyWorkingSets);
            bool flushModifiedList = TrySystemMemoryCommand(
                NativeMethods.SYSTEM_MEMORY_LIST_INFORMATION.MemoryFlushModifiedList);
            bool purgeStandbyList = TrySystemMemoryCommand(
                NativeMethods.SYSTEM_MEMORY_LIST_INFORMATION.MemoryPurgeStandbyList);

            return emptyWorkingSets && flushModifiedList && purgeStandbyList;
        }

        /// <summary>单次系统级内存列表命令，返回 STATUS_SUCCESS</summary>
        private static bool TrySystemMemoryCommand(NativeMethods.SYSTEM_MEMORY_LIST_INFORMATION command)
        {
            var cmd = command;
            int status = NativeMethods.NtSetSystemInformation(
                80, // SystemMemoryListInformation
                ref cmd,
                System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.SYSTEM_MEMORY_LIST_INFORMATION)));

            return status == 0; // STATUS_SUCCESS
        }

        /// <summary>
        /// 执行一次完整优化：整理进程工作集 → 清 standby 列表 → 清系统文件缓存。
        /// </summary>
        public CleanResult CleanAll()
        {
            long availableBefore = (long)_monitor.GetSystemMemoryInfo().AvailablePhysical;

            var result = CleanAllProcesses();

            if (IsElevated)
            {
                // PCL 同款深度优化：系统级清空全部工作集 + 刷新已修改列表 + 清待机列表，再清文件缓存。
                // 深度优化已包含清待机列表，故不再重复调用 ClearStandbyList。
                result.DeepCleanPerformed = DeepClean();
                result.StandbyListCleared = result.DeepCleanPerformed;
                result.FileCacheCleared = ClearSystemFileCache();
            }

            // 用系统可用内存增量校准：进程工作集差值 + standby 回收量最终都体现在这里
            long availableAfter = (long)_monitor.GetSystemMemoryInfo().AvailablePhysical;
            long availableDelta = availableAfter - availableBefore;
            if (availableDelta > result.EstimatedBytesFreed)
                result.EstimatedBytesFreed = availableDelta;

            string suffix = IsElevated
                ? (result.DeepCleanPerformed
                    ? "，已深度清理(清空工作集+刷新已修改列表+备用列表)和系统缓存"
                    : "，已清理备用列表和系统缓存")
                : "（管理员模式可清理更多内容）";

            CleanCompleted?.Invoke(this,
                $"优化完成：整理 {result.ProcessesCleaned} 个进程，释放约 {result.EstimatedFreedFormatted}{suffix}");

            return result;
        }

        #endregion

        #region 自身瘦身

        /// <summary>
        /// 清理自身进程的工作集，避免常驻时本程序自己占住大量内存
        /// </summary>
        public void TrimSelf()
        {
            IntPtr hProcess = NativeMethods.GetCurrentProcess();
            NativeMethods.SetProcessWorkingSetSize(hProcess, new IntPtr(-1), new IntPtr(-1));
        }

        #endregion

        public void Dispose()
        {
            if (_isDisposed) return;
            _selfTrimTimer?.Stop();
            _selfTrimTimer?.Dispose();
            _isDisposed = true;
        }
    }

    /// <summary>
    /// 清理结果
    /// </summary>
    public class CleanResult
    {
        public int ProcessesScanned { get; set; }
        public int ProcessesCleaned { get; set; }
        public int ProcessesSkipped { get; set; }
        public int ProcessesFailed { get; set; }
        public long EstimatedBytesFreed { get; set; }

        /// <summary>本次实际使用的整理门槛（高压模式会降到 150MB）</summary>
        public long UsedThresholdBytes { get; set; }
        /// <summary>是否执行了 PCL 同款系统级深度优化（清空全部工作集+刷新已修改列表+清待机列表）</summary>
        public bool DeepCleanPerformed { get; set; }
        public bool FileCacheCleared { get; set; }
        public bool StandbyListCleared { get; set; }

        public string EstimatedFreedFormatted
        {
            get
            {
                if (EstimatedBytesFreed < 1024L * 1024) return $"{EstimatedBytesFreed / 1024.0:F1} KB";
                if (EstimatedBytesFreed < 1024L * 1024 * 1024) return $"{EstimatedBytesFreed / (1024.0 * 1024):F1} MB";
                return $"{EstimatedBytesFreed / (1024.0 * 1024 * 1024):F2} GB";
            }
        }
    }
}
