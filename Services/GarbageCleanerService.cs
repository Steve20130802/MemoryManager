using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MemoryManager.Services
{
    /// <summary>
    /// 系统垃圾文件清理服务
    /// </summary>
    public class GarbageCleanerService
    {
        /// <summary>
        /// 扫描并清理系统垃圾文件，返回清理结果
        /// </summary>
        public GarbageCleanResult CleanAll()
        {
            var result = new GarbageCleanResult();

            // 1. Windows 临时文件夹
            CleanDirectory(Path.GetTempPath(), "Windows 临时文件", result);

            // 2. 用户临时文件夹
            var userTemp = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");
            CleanDirectory(userTemp, "用户临时文件", result);

            // 3. Windows Prefetch（预读取缓存）
            var prefetch = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
            CleanDirectory(prefetch, "预读取缓存", result);

            // 4. Windows 日志文件
            var logsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs");
            CleanFilesByExtension(logsDir, new[] { ".log", ".etl", ".evtx" }, "系统日志", result);

            // 5. Windows Update 下载缓存
            var wuCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download");
            CleanDirectory(wuCache, "Windows Update 缓存", result);

            // 6. 缩略图缓存
            var thumbCache = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Explorer");
            CleanFilesByPattern(thumbCache, "thumbcache_*.db", "缩略图缓存", result);

            // 7. 最近文件记录
            var recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            CleanFilesByExtension(recent, new[] { ".lnk" }, "最近文件记录", result);

            // 8. 浏览器缓存（Chrome / Edge）
            CleanBrowserCache(result);

            return result;
        }

        /// <summary>
        /// 扫描垃圾文件大小（不删除，仅统计）
        /// </summary>
        public GarbageCleanResult ScanOnly()
        {
            var result = new GarbageCleanResult();
            result.DryRun = true;

            var tempPath = Path.GetTempPath();
            ScanDirectory(tempPath, "Windows 临时文件", result);

            var userTemp = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");
            ScanDirectory(userTemp, "用户临时文件", result);

            var prefetch = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
            ScanDirectory(prefetch, "预读取缓存", result);

            return result;
        }

        private void CleanDirectory(string path, string category, GarbageCleanResult result)
        {
            if (!Directory.Exists(path)) return;

            try
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        result.FreedBytes += fi.Length;
                        result.FilesCleaned++;
                        if (!result.DryRun)
                            fi.Delete();
                    }
                    catch { /* 被占用的文件跳过 */ }
                }

                // 清理空目录
                if (!result.DryRun)
                {
                    foreach (var dir in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories)
                                 .OrderByDescending(d => d.Length))
                    {
                        try
                        {
                            if (!Directory.EnumerateFileSystemEntries(dir).Any())
                                Directory.Delete(dir);
                        }
                        catch { }
                    }
                }

                result.Categories.Add(category);
            }
            catch { /* 无权限的目录跳过 */ }
        }

        private void ScanDirectory(string path, string category, GarbageCleanResult result)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        result.FreedBytes += new FileInfo(file).Length;
                        result.FilesCleaned++;
                    }
                    catch { }
                }
                result.Categories.Add(category);
            }
            catch { }
        }

        private void CleanFilesByExtension(string path, string[] extensions, string category, GarbageCleanResult result)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                foreach (var ext in extensions)
                {
                    foreach (var file in Directory.EnumerateFiles(path, $"*{ext}", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var fi = new FileInfo(file);
                            result.FreedBytes += fi.Length;
                            result.FilesCleaned++;
                            if (!result.DryRun)
                                fi.Delete();
                        }
                        catch { }
                    }
                }
                result.Categories.Add(category);
            }
            catch { }
        }

        private void CleanFilesByPattern(string path, string pattern, string category, GarbageCleanResult result)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                foreach (var file in Directory.EnumerateFiles(path, pattern))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        result.FreedBytes += fi.Length;
                        result.FilesCleaned++;
                        if (!result.DryRun)
                            fi.Delete();
                    }
                    catch { }
                }
                result.Categories.Add(category);
            }
            catch { }
        }

        private void CleanBrowserCache(GarbageCleanResult result)
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            var cachePaths = new (string path, string name)[]
            {
                (Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Cache"), "Chrome 缓存"),
                (Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Code Cache"), "Chrome 代码缓存"),
                (Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Cache"), "Edge 缓存"),
                (Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Code Cache"), "Edge 代码缓存"),
            };

            foreach (var (path, name) in cachePaths)
                CleanDirectory(path, name, result);
        }
    }

    public class GarbageCleanResult
    {
        public long FreedBytes { get; set; }
        public int FilesCleaned { get; set; }
        public List<string> Categories { get; set; } = new List<string>();
        public bool DryRun { get; set; }

        public string FreedBytesFormatted
        {
            get
            {
                if (FreedBytes < 1024L * 1024) return $"{FreedBytes / 1024.0:F1} KB";
                if (FreedBytes < 1024L * 1024 * 1024) return $"{FreedBytes / (1024.0 * 1024):F1} MB";
                return $"{FreedBytes / (1024.0 * 1024 * 1024):F2} GB";
            }
        }
    }
}
