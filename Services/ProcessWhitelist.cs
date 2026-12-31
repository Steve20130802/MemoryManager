using System;
using System.Collections.Generic;
using System.Linq;

namespace MemoryManager.Services
{
    /// <summary>
    /// 进程白名单管理：保护系统关键进程不被误清理
    /// </summary>
    public class ProcessWhitelist
    {
        private readonly HashSet<string> _whitelist;

        /// <summary>
        /// 默认白名单：系统关键进程，清理这些进程可能导致系统不稳定
        /// </summary>
        private static readonly string[] DefaultWhitelist = new[]
        {
            "svchost.exe",        // 服务宿主
            "explorer.exe",       // 资源管理器/桌面
            "csrss.exe",          // 客户端/服务器运行时子系统
            "lsass.exe",          // 本地安全认证子系统
            "wininit.exe",        // 系统初始化
            "winlogon.exe",       // 登录管理
            "services.exe",       // 服务控制管理器
            "smss.exe",           // 会话管理器
            "dwm.exe",            // 桌面窗口管理器
            "System",             // 系统内核进程
            "Idle",               // 空闲进程
            "Memory Manager.exe", // 自身进程（备用名称）
        };

        public ProcessWhitelist()
        {
            _whitelist = new HashSet<string>(
                DefaultWhitelist.Select(s => s.ToLowerInvariant()),
                StringComparer.OrdinalIgnoreCase);
        }

        public ProcessWhitelist(IEnumerable<string> customEntries) : this()
        {
            foreach (var entry in customEntries)
                Add(entry);
        }

        /// <summary>检查进程是否在白名单中</summary>
        public bool IsWhitelisted(string processName)
        {
            if (string.IsNullOrEmpty(processName))
                return true; // 未知进程名默认保护
            return _whitelist.Contains(processName.ToLowerInvariant());
        }

        /// <summary>添加到白名单</summary>
        public void Add(string processName)
        {
            if (!string.IsNullOrEmpty(processName))
                _whitelist.Add(processName.ToLowerInvariant());
        }

        /// <summary>从白名单移除</summary>
        public bool Remove(string processName)
        {
            if (string.IsNullOrEmpty(processName))
                return false;
            return _whitelist.Remove(processName.ToLowerInvariant());
        }

        /// <summary>获取当前白名单列表</summary>
        public IReadOnlyList<string> GetList()
        {
            return _whitelist.ToList().AsReadOnly();
        }

        /// <summary>白名单条目数量</summary>
        public int Count => _whitelist.Count;
    }
}
