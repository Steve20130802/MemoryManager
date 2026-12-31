using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MemoryManager.Models;
using MemoryManager.NativeApi;

namespace MemoryManager.Services
{
    /// <summary>
    /// 内存监控服务：提供系统级和进程级内存信息采集。
    ///
    /// 设计定位：
    /// - 作为唯一的"进程枚举 / 系统采样"权威实现，MonitorPlugin、MemoryCleanerService
    ///   全部复用这里的逻辑，不再各处各自 CreateToolhelp32Snapshot 一份。
    /// - 进程枚举是耗时 API，调用方应放到 Task.Run 线程池（硬约束），
    ///   本类本身只是纯算法实现，不做调度。
    /// </summary>
    public class MemoryMonitorService
    {
        /// <summary>进程榜最多保留的条目数：排行榜只关注头部，全量保留只会增加 GC 和渲染负担</summary>
        private const int MaxListedProcesses = 200;

        private readonly uint _selfProcessId;

        public MemoryMonitorService()
        {
            _selfProcessId = NativeMethods.GetCurrentProcessId();
        }

        /// <summary>
        /// 获取系统全局内存状态。轻量（<1ms），放 UI 线程也无妨。
        /// </summary>
        public SystemMemoryInfo GetSystemMemoryInfo()
        {
            var status = NativeMethods.MEMORYSTATUSEX.Create();
            if (!NativeMethods.GlobalMemoryStatusEx(ref status))
            {
                // 静默失败：宿主/插件不应该因为一次系统采样失败就崩掉
                return new SystemMemoryInfo();
            }

            return new SystemMemoryInfo
            {
                MemoryLoad = status.dwMemoryLoad,
                TotalPhysical = status.ullTotalPhys,
                AvailablePhysical = status.ullAvailPhys,
                TotalPageFile = status.ullTotalPageFile,
                AvailablePageFile = status.ullAvailPageFile,
                TotalVirtual = status.ullTotalVirtual,
                AvailableVirtual = status.ullAvailVirtual
            };
        }

        /// <summary>
        /// 枚举所有运行中的进程并按内存占用降序排列。
        /// 失败时返回空列表而不是抛异常——调用方（MonitorPlugin）在循环里跑，
        /// 一次快照失败不应该拖垮整个采样周期。
        /// </summary>
        public List<ProcessMemoryInfo> GetProcessMemoryList()
        {
            var result = new List<ProcessMemoryInfo>();
            IntPtr snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.TH32CS_SNAPPROCESS, 0);
            if (snapshot == (IntPtr)NativeMethods.INVALID_HANDLE_VALUE)
                return result;

            try
            {
                var entry = new NativeMethods.PROCESSENTRY32();
                entry.dwSize = (uint)Marshal.SizeOf(typeof(NativeMethods.PROCESSENTRY32));
                if (!NativeMethods.Process32First(snapshot, ref entry))
                    return result;

                do
                {
                    if (entry.th32ProcessID == 0 || entry.th32ProcessID == _selfProcessId)
                        continue;

                    var info = GetProcessMemory(entry.th32ProcessID, entry.szExeFile);
                    if (info != null)
                        result.Add(info);

                } while (NativeMethods.Process32Next(snapshot, ref entry));
            }
            finally
            {
                NativeMethods.CloseHandle(snapshot);
            }

            result.Sort((a, b) => b.WorkingSetSize.CompareTo(a.WorkingSetSize));
            if (result.Count > MaxListedProcesses)
                result.RemoveRange(MaxListedProcesses, result.Count - MaxListedProcesses);
            return result;
        }

        /// <summary>
        /// 获取单个进程的内存信息。无权限访问（系统进程）时返回 null。
        /// </summary>
        public static ProcessMemoryInfo GetSingleProcessMemory(uint pid, string processName)
        {
            IntPtr hProcess = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION,
                false, pid);
            if (hProcess == IntPtr.Zero)
                return null;

            try
            {
                var counters = new NativeMethods.PROCESS_MEMORY_COUNTERS();
                counters.cb = (uint)Marshal.SizeOf(typeof(NativeMethods.PROCESS_MEMORY_COUNTERS));
                if (!NativeMethods.GetProcessMemoryInfo(hProcess, out counters, counters.cb))
                    return null;

                return new ProcessMemoryInfo
                {
                    ProcessId = pid,
                    ProcessName = processName,
                    WorkingSetSize = counters.WorkingSetSize.ToInt64(),
                    PrivateMemorySize = counters.PagefileUsage.ToInt64(),
                    PeakWorkingSetSize = counters.PeakWorkingSetSize.ToInt64(),
                    PageFaultCount = counters.PageFaultCount
                };
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }
        }

        private ProcessMemoryInfo GetProcessMemory(uint pid, string processName)
            => GetSingleProcessMemory(pid, processName);
    }
}
