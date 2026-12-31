using System;
using System.Collections.Generic;

namespace MemoryManager.Contracts
{
    /// <summary>
    /// 宿主注入给插件的能力集合。
    ///
    /// 硬约束：禁止把根 IServiceProvider、主窗口、任何 WPF 类型暴露到 Contracts。
    /// 宿主应在实现里按"插件维度"隔离能力（配置存、日志、数据总线、通知、视图注册）。
    /// </summary>
    public interface IPluginHostServices
    {
        // ---- 日志 ----
        void LogInfo(string message);
        void LogWarn(string message);
        void LogError(string message, Exception ex = null);

        // ---- 数据总线（Pub/Sub，进程内） ----
        /// <summary>订阅 topic，handler 在 Publish 调用者线程执行</summary>
        void Subscribe<T>(string topic, Action<T> handler);
        /// <summary>取消订阅，需要传入与 Subscribe 同一委托实例</summary>
        void Unsubscribe<T>(string topic, Action<T> handler);
        /// <summary>发布事件，异常逐个隔离</summary>
        void Publish<T>(string topic, T payload);

        // ---- 视图注册表 ----
        /// <summary>
        /// 插件把"页面视图工厂"注册到宿主，主窗口按 order 排序后挂载。
        /// 宿主保证 factory 只在 UI 线程调用，插件不要在这里直接创建 WPF 对象。
        /// </summary>
        void RegisterView(string viewKey, string title, int order, Func<object> factory);

        // ---- 按插件维度的配置存储 ----
        /// <summary>读取当前插件的持久化配置；若宿主未设置过则返回空字典</summary>
        Dictionary<string, object> LoadPluginConfig();
        /// <summary>保存当前插件的持久化配置（宿主内部负责合并到全局 config.json）</summary>
        void SavePluginConfig(Dictionary<string, object> config);

        // ---- 通知 ----
        /// <summary>托盘气泡通知，宿主负责防抖</summary>
        void ShowNotification(string title, string message);

        // ---- 激活 UI（宿主决定怎么处理，Phase 2 对接 MainWindow） ----
        void ActivatePluginUi();
    }
}
