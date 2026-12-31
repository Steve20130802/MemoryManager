namespace MemoryManager.Contracts
{
    /// <summary>
    /// 数据总线事件名常量——集中定义避免字符串拼写错误。
    /// 无平台依赖，外部插件也可用。
    /// </summary>
    public static class BusTopics
    {
        /// <summary>
        /// 系统内存采样事件。payload = SystemMemoryInfo
        /// MonitorPlugin 发布；GameModePlugin / DevModePlugin / LogAnalysisPlugin 订阅。
        /// </summary>
        public const string SystemMemorySampled = "memory.system.sampled";

        /// <summary>进程列表刷新事件。payload = List{ProcessMemoryInfo}</summary>
        public const string ProcessListUpdated = "process.list.updated";

        /// <summary>某个插件清理动作触发事件。payload = (pluginId, description)</summary>
        public const string CleanPerformed = "clean.performed";

        /// <summary>
        /// UI 恢复可见时请求立即刷新一次采样。payload = 任意字符串（不使用）。
        /// 隐藏期间 UI 会停更绑定，恢复可见时用它避免等待下一个采样周期。
        /// </summary>
        public const string UiRefreshRequested = "ui.refresh.requested";
    }
}
