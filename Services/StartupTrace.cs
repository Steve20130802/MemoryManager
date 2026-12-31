using System;
using System.Diagnostics;

namespace MemoryManager.Services
{
    /// <summary>
    /// 启动阶段计时：记录从进程创建到各里程碑的毫秒数，写入日志用于回归对比。
    /// 只在启动路径上调用若干次，开销可忽略。
    /// </summary>
    public static class StartupTrace
    {
        private static readonly Stopwatch _sw = Stopwatch.StartNew();
        private static readonly Process _proc = Process.GetCurrentProcess();
        private static long _last;

        /// <summary>打一个里程碑：输出距上个里程碑的增量 + 自进程创建的累计耗时</summary>
        public static void Mark(string stage)
        {
            long now = _sw.ElapsedMilliseconds;
            long sinceProc;
            try { sinceProc = (long)(DateTime.Now - _proc.StartTime).TotalMilliseconds; }
            catch { sinceProc = now; }

            Logger.Info($"[Startup] {stage}: +{now - _last}ms (自进程创建 {sinceProc}ms)");
            _last = now;
        }
    }
}
