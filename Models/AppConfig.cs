using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MemoryManager.Models
{
    public class AppConfig
    {
        public int AutoCleanThreshold { get; set; } = 80;
        public int CleanIntervalSeconds { get; set; } = 60;
        public List<string> ProcessWhitelist { get; set; } = new()
        {
            "System",
            "smss.exe",
            "csrss.exe",
            "wininit.exe",
            "winlogon.exe",
            "services.exe",
            "lsass.exe",
            "svchost.exe",
            "MemoryManager.exe"
        };
        public bool AutoCleanEnabled { get; set; } = true;
        public string Language { get; set; } = "zh-CN";
        public bool StartWithWindows { get; set; } = false;
        public bool StartMinimized { get; set; } = false;
        public string LastVersion { get; set; } = "";
        public DateTime LastUpdateCheck { get; set; } = DateTime.MinValue;

        /// <summary>
        /// 插件持久化配置：key = plugin Id，value = 该插件自己的键值字典。
        /// PluginManager.SavePluginConfig 写入、ApplyConfiguration 读取。
        /// </summary>
        public Dictionary<string, Dictionary<string, object>> Plugins { get; set; } = new();

        /// <summary>
        /// 插件崩溃标记：key = plugin Id，value = 最近一次失败信息。
        /// PluginManager.RecordFault 写入；重启后仍然保留，便于诊断。
        /// </summary>
        public Dictionary<string, PluginFaultInfo> PluginFaults { get; set; } = new();

        /// <summary>
        /// 已禁用的插件 Id 列表。PluginManager.DiscoverAndRegister 会过滤这些 Id，
        /// 等价于"禁用 = 不发现、不实例化"。
        /// </summary>
        public List<string> DisabledPlugins { get; set; } = new();

        private static readonly string ConfigPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "config.json"
        );

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath);
                    return JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
                }
            }
            catch
            {
                // 配置加载失败，使用默认配置
            }
            
            var config = new AppConfig();
            config.Save();
            return config;
        }

        /// <summary>串行化落盘：插件后台线程与 UI 线程可能并发写 config.json，加锁避免交错覆盖</summary>
        private static readonly object SaveLock = new();

        public void Save()
        {
            lock (SaveLock)
            {
                try
                {
                    var json = JsonSerializer.Serialize(this, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                    File.WriteAllText(ConfigPath, json);
                }
                catch
                {
                    // 保存失败，静默处理
                }
            }
        }
    }
}
