using System;
using System.IO;
using System.Threading;

namespace MemoryManager.Services
{
    /// <summary>
    /// 轻量日志服务：直接写入 TXT 文件，无第三方依赖，方便用户随时查看和编辑。
    /// </summary>
    public static class Logger
    {
        private static readonly object _lock = new();
        private static readonly string _logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        private static readonly string _logFile = Path.Combine(_logDir, "MemoryManager.txt");
        private static readonly string _archivePattern = Path.Combine(_logDir, "MemoryManager.{0}.txt");

        /// <summary>单个日志文件大小上限（1 MB），超过后自动归档</summary>
        private const long MaxFileSize = 1024 * 1024;

        /// <summary>最多保留的归档文件数</summary>
        private const int MaxArchiveFiles = 5;

        static Logger()
        {
            try
            {
                if (!Directory.Exists(_logDir))
                    Directory.CreateDirectory(_logDir);
            }
            catch { /* 创建目录失败时静默处理 */ }
        }

        public static void Debug(string message) => Write("DEBUG", message, null);
        public static void Info(string message) => Write("INFO", message, null);
        public static void Warn(string message) => Write("WARN", message, null);

        public static void Error(string message, Exception ex = null) => Write("ERROR", message, ex);
        public static void Fatal(string message, Exception ex = null) => Write("FATAL", message, ex);

        private static void Write(string level, string message, Exception ex)
        {
            // 异步写入，不阻塞调用线程
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.ffff} [{level}] {message}";
                    if (ex != null)
                        line += Environment.NewLine + ex.ToString();

                    lock (_lock)
                    {
                        // 检查文件大小，超限则归档
                        CheckRotation();

                        // 追加写入
                        File.AppendAllText(_logFile, line + Environment.NewLine);
                    }
                }
                catch { /* 日志写入失败时静默处理，不影响主程序 */ }
            });
        }

        /// <summary>
        /// 日志文件超过 MaxFileSize 时重命名为 .1.txt，
        /// 旧的归档文件依次后移，超出 MaxArchiveFiles 的最旧文件被删除。
        /// </summary>
        private static void CheckRotation()
        {
            try
            {
                if (!File.Exists(_logFile))
                    return;

                var fi = new FileInfo(_logFile);
                if (fi.Length < MaxFileSize)
                    return;

                // 删除最旧的归档文件
                string oldest = string.Format(_archivePattern, MaxArchiveFiles);
                if (File.Exists(oldest))
                    File.Delete(oldest);

                // 从高到低依次重命名：.4 → .5, .3 → .4, ..., .1 → .2
                for (int i = MaxArchiveFiles - 1; i >= 1; i--)
                {
                    string current = string.Format(_archivePattern, i);
                    string next = string.Format(_archivePattern, i + 1);
                    if (File.Exists(current))
                        File.Move(current, next);
                }

                // 当前日志文件 → .1.txt
                File.Move(_logFile, string.Format(_archivePattern, 1));
            }
            catch { /* 归档失败时静默处理 */ }
        }
    }
}
