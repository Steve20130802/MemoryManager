using System;

namespace MemoryManager.Models
{
    /// <summary>插件崩溃标记：跨运行持久化在 config.json 的 PluginFaults 节点</summary>
    public class PluginFaultInfo
    {
        /// <summary>累计失败次数</summary>
        public int Count { get; set; }

        /// <summary>最后一次失败发生的阶段（Initialize / Start / ViewFactory）</summary>
        public string LastPhase { get; set; } = "";

        public string LastError { get; set; } = "";

        public DateTime LastTime { get; set; }
    }
}
