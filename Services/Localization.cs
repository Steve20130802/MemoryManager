using System.Collections.Generic;
using System.Globalization;

namespace MemoryManager.Services
{
    public static class Lang
    {
        private static readonly Dictionary<string, Dictionary<string, string>> _translations = new()
        {
            ["zh-CN"] = new()
            {
                ["AppTitle"] = "MemoryManager - 内存管理工具",
                ["MemoryUsage"] = "内存使用率",
                ["TotalMemory"] = "总内存",
                ["AvailableMemory"] = "可用内存",
                ["OneClickClean"] = "一键优化",
                ["OptimizeSection"] = "内存优化",
                ["CleanGarbage"] = "清理垃圾",
                ["RefreshData"] = "刷新数据",
                ["AutoClean"] = "自动清理",
                ["AutoCleanThreshold"] = "自动清理阈值",
                ["StartWithWindows"] = "开机自启（静默）",
                ["ProcessList"] = "进程内存占用排行",
                ["ProcessName"] = "进程名称",
                ["PID"] = "PID",
                ["WorkingSet"] = "工作集",
                ["PrivateMemory"] = "私有内存",
                ["Clean"] = "清理",
                ["PermissionStatus"] = "权限状态",
                ["AdminMode"] = "以管理员权限运行 - 全部功能可用",
                ["NormalMode"] = "普通模式 - 进阶清理需管理员权限",
                ["AutoCleanEnabled"] = "自动清理已开启 - 阈值 {0}%，每 {1} 秒检测",
                ["AutoCleanDisabled"] = "自动清理已关闭",
                ["AutoCleanTriggered"] = "[自动清理] 内存占用 {0}% >= 阈值 {1}%，开始清理...",
                ["Cleaning"] = "正在清理内存和垃圾文件...",
                ["CleanComplete"] = "清理完成: 内存释放 {0}, 整理 {1} 个进程, 垃圾释放 {2}{3}",
                ["AutoOptimizeComplete"] = "[自动优化] 内存释放 {0}，整理 {1} 个进程",
                ["CleanFailed"] = "清理失败: {0}",
                ["GarbageCleaning"] = "正在扫描并清理垃圾文件...",
                ["GarbageCleanComplete"] = "垃圾清理完成: 释放 {0}, 清理 {1} 个文件 ({2})",
                ["GarbageCleanFailed"] = "垃圾清理失败: {0}",
                ["ProcessCleaned"] = "已清理 {0}",
                ["ProcessCleanFailed"] = "无法清理 {0}（可能在白名单中或无权限）",
                ["RefreshFailed"] = "刷新失败: {0}",
                ["AutoStartEnabled"] = "已设置开机自启（静默启动）",
                ["AutoStartDisabled"] = "已取消开机自启",
                ["AutoStartFailed"] = "设置开机自启失败",
                ["AutoStartDisableFailed"] = "取消开机自启失败",
                ["SystemCacheCleaned"] = " | 系统缓存和备用列表已清理",
                ["AdminModeMore"] = " | 管理员模式可清理更多",
                ["Language"] = "语言",
                ["LanguageChanged"] = "语言已切换，重启程序后生效",
                ["UpdateAvailable"] = "发现新版本 {0}，是否下载更新？",
                ["Downloading"] = "正在下载更新...",
                ["DownloadComplete"] = "下载完成，是否立即安装？",
                ["DownloadFailed"] = "下载失败: {0}",
                ["MinimizedToTray"] = "程序已最小化到系统托盘，双击图标可恢复窗口",
                ["TrayShow"] = "显示主窗口",
                ["TrayClean"] = "一键清理",
                ["TrayGarbage"] = "清理垃圾",
                ["TrayExit"] = "退出",
                ["LangZhCN"] = "中文",
                ["LangEnUS"] = "English",
                ["WelcomeTitle"] = "欢迎使用 MemoryManager",
                ["WelcomeSubtitle"] = "版本 {0} 已安装",
                ["WelcomeContent"] = "感谢您选择 MemoryManager！\n\n这是一款轻量级内存管理工具，可以帮助您：\n• 实时监控内存使用情况\n• 一键清理内存和垃圾文件\n• 自动清理（可配置阈值）\n• 支持开机自启\n• 多语言支持\n\n如有问题或建议，欢迎反馈。",
                ["UpdateTitle"] = "版本更新公告",
                ["UpdateSubtitle"] = "已更新至版本 {0}",
                ["UpdateContent"] = "MemoryManager 已更新至版本 {0}\n\n本次更新包含：\n• 性能优化\n• Bug 修复\n• 用户体验改进\n\n感谢您的使用！",
                ["DownloadCompleteMessage"] = "更新已下载至：\n{0}\n\n请手动运行安装程序完成更新。",
               ["PluginFaults"] = "插件异常：本次运行有 {0} 个插件失败，详见日志",
                ["GameDetected"] = "检测到游戏",
                ["GameNotDetected"] = "未检测到游戏",
                ["GameKeywordsSaved"] = "游戏关键字已保存",
                ["DevKeywordsSaved"] = "开发关键字已保存",
                ["DevPeakReset"] = "开发模式峰值已重置",
                ["QueryingLogStats"] = "正在查询历史统计...",
                ["LogQueryComplete"] = "查询完成：{0} 条样本 · 峰值 {1:F1}% · 均值 {2:F1}%",
                ["LogQueryFailed"] = "查询失败：{0}",
                ["LoadingPlugins"] = "正在加载插件…",
           },
           ["en-US"] = new()
            {
                ["AppTitle"] = "MemoryManager - Memory Management Tool",
                ["MemoryUsage"] = "Memory Usage",
                ["TotalMemory"] = "Total Memory",
                ["AvailableMemory"] = "Available Memory",
                ["OneClickClean"] = "Optimize Now",
                ["OptimizeSection"] = "Memory Optimization",
                ["CleanGarbage"] = "Clean Garbage",
                ["RefreshData"] = "Refresh",
                ["AutoClean"] = "Auto Clean",
                ["AutoCleanThreshold"] = "Auto Clean Threshold",
                ["StartWithWindows"] = "Start with Windows (Silent)",
                ["ProcessList"] = "Process Memory Usage Ranking",
                ["ProcessName"] = "Process Name",
                ["PID"] = "PID",
                ["WorkingSet"] = "Working Set",
                ["PrivateMemory"] = "Private Memory",
                ["Clean"] = "Clean",
                ["PermissionStatus"] = "Permission Status",
                ["AdminMode"] = "Running as Administrator - All features available",
                ["NormalMode"] = "Normal Mode - Advanced features require admin privileges",
                ["AutoCleanEnabled"] = "Auto clean enabled - Threshold {0}%, checking every {1} seconds",
                ["AutoCleanDisabled"] = "Auto clean disabled",
                ["AutoCleanTriggered"] = "[Auto Clean] Memory usage {0}% >= threshold {1}%, cleaning...",
                ["Cleaning"] = "Cleaning memory and garbage files...",
                ["CleanComplete"] = "Clean complete: memory freed {0}, {1} processes trimmed, garbage freed {2}{3}",
                ["AutoOptimizeComplete"] = "[Auto Optimize] Memory freed {0}, {1} processes trimmed",
                ["CleanFailed"] = "Clean failed: {0}",
                ["GarbageCleaning"] = "Scanning and cleaning garbage files...",
                ["GarbageCleanComplete"] = "Garbage clean complete: freed {0}, cleaned {1} files ({2})",
                ["GarbageCleanFailed"] = "Garbage clean failed: {0}",
                ["ProcessCleaned"] = "Cleaned {0}",
                ["ProcessCleanFailed"] = "Cannot clean {0} (may be in whitelist or no permission)",
                ["RefreshFailed"] = "Refresh failed: {0}",
                ["AutoStartEnabled"] = "Auto-start enabled (silent mode)",
                ["AutoStartDisabled"] = "Auto-start disabled",
                ["AutoStartFailed"] = "Failed to enable auto-start",
                ["AutoStartDisableFailed"] = "Failed to disable auto-start",
                ["SystemCacheCleaned"] = " | System cache and standby list cleaned",
                ["AdminModeMore"] = " | Admin mode can clean more",
                ["Language"] = "Language",
                ["LanguageChanged"] = "Language changed, restart application to take effect",
                ["UpdateAvailable"] = "New version {0} available, download update?",
                ["Downloading"] = "Downloading update...",
                ["DownloadComplete"] = "Download complete, install now?",
                ["DownloadFailed"] = "Download failed: {0}",
                ["MinimizedToTray"] = "Minimized to system tray, double-click icon to restore window",
                ["TrayShow"] = "Show Window",
                ["TrayClean"] = "Clean All",
                ["TrayGarbage"] = "Clean Garbage",
                ["TrayExit"] = "Exit",
                ["LangZhCN"] = "中文",
                ["LangEnUS"] = "English",
                ["WelcomeTitle"] = "Welcome to MemoryManager",
                ["WelcomeSubtitle"] = "Version {0} Installed",
                ["WelcomeContent"] = "Thank you for choosing MemoryManager!\n\nThis is a lightweight memory management tool that helps you:\n• Monitor memory usage in real-time\n• One-click memory and garbage cleanup\n• Automatic cleanup (configurable threshold)\n• Auto-start with Windows\n• Multi-language support\n\nFeedback is welcome if you have any questions or suggestions.",
                ["UpdateTitle"] = "Version Update Announcement",
                ["UpdateSubtitle"] = "Updated to Version {0}",
                ["UpdateContent"] = "MemoryManager has been updated to version {0}\n\nThis update includes:\n• Performance improvements\n• Bug fixes\n• User experience enhancements\n\nThank you for using!",
                ["DownloadCompleteMessage"] = "Update downloaded to:\n{0}\n\nPlease manually run the installer to complete the update.",
               ["PluginFaults"] = "{0} plugin(s) failed this session, see logs",
                ["GameDetected"] = "Game detected",
                ["GameNotDetected"] = "No game detected",
                ["GameKeywordsSaved"] = "Game keywords saved",
                ["DevKeywordsSaved"] = "Dev keywords saved",
                ["DevPeakReset"] = "Dev mode peak reset",
                ["QueryingLogStats"] = "Querying history stats...",
                ["LogQueryComplete"] = "Query complete: {0} samples · peak {1:F1}% · avg {2:F1}%",
                ["LogQueryFailed"] = "Query failed: {0}",
                ["LoadingPlugins"] = "Loading plugins...",
           }
       };

        private static string _currentLanguage = "zh-CN";

        public static void SetLanguage(string lang)
        {
            if (_translations.ContainsKey(lang))
            {
                _currentLanguage = lang;
                CultureInfo.CurrentUICulture = new CultureInfo(lang);
            }
        }

        public static string Get(string key, params object[] args)
        {
            if (_translations.TryGetValue(_currentLanguage, out var dict) && dict.TryGetValue(key, out var value))
            {
                return args.Length > 0 ? string.Format(value, args) : value;
            }
            
            // Fallback to zh-CN
            if (_translations["zh-CN"].TryGetValue(key, out var fallback))
            {
                return args.Length > 0 ? string.Format(fallback, args) : fallback;
            }
            
            return key;
        }

        public static IReadOnlyList<string> GetSupportedLanguages()
        {
            return new List<string>(_translations.Keys);
        }
    }
}
