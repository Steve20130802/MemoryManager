using System.Threading;
using System.Threading.Tasks;

namespace MemoryManager.Contracts
{
    /// <summary>
    /// 插件生命周期状态。为了让宿主和插件都能读同一套状态，
    /// 放在无平台依赖的 Contracts 层。
    /// </summary>
    public enum PluginState
    {
        Uninitialized,
        Initializing,
        Initialized,
        Starting,
        Running,
        Stopping,
        Stopped,
        Faulted,
        Disposed
    }

    /// <summary>
    /// 所有 MemoryManager 插件必须实现的最小契约。
    ///
    /// 与上一版 IMemoryManagerPlugin 的核心差异：
    /// 1) 生命周期改成 async InitializeAsync(CancellationToken) / ShutdownAsync(CancellationToken)，
    ///    宿主可统一超时控制、不阻塞 UI；
    /// 2) 不强制 IDisposable，宿主用 ShutdownAsync 作为统一退出；
    /// 3) 宿主能力通过 IPluginHostServices 注入，禁止插件反向拿主窗口 / IServiceProvider。
    /// </summary>
    public interface IPlugin
    {
        /// <summary>插件唯一 ID，格式建议 "name.type.builtin"，与 plugin.json 里的 id 一致</summary>
        string Id { get; }

        /// <summary>插件显示名称（中文/英文皆可）</summary>
        string Name { get; }

        /// <summary>语义化版本 "major.minor.patch"</summary>
        string Version { get; }

        /// <summary>简短描述，宿主可展示在插件管理页（Phase 2 再用）</summary>
        string Description { get; }

        /// <summary>当前生命周期状态，宿主和插件共同维护。get；set</summary>
        PluginState State { get; set; }

        /// <summary>
        /// 宿主在 InitializeAsync 之前调用一次，注入无平台依赖的宿主能力。
        /// 插件只应保存引用，禁止在 SetHostServices 里做任何耗时动作。
        /// </summary>
        void SetHostServices(IPluginHostServices host);

        /// <summary>
        /// 异步初始化：加载配置、验证依赖、订阅事件。
        /// CancellationToken 由宿主统一控制（默认 15s），超时即标记 Faulted 跳过。
        /// 抛异常会被宿主捕获并标记 Faulted，不会影响其他插件。
        /// </summary>
        Task InitializeAsync(CancellationToken cancellationToken);

        /// <summary>
        /// 异步启动周期工作。插件可在这里起采样循环 / 定时器。
        /// 宿主仅在 InitializeAsync 成功后调用一次。
        /// </summary>
        Task StartAsync(CancellationToken cancellationToken);

        /// <summary>
        /// 异步停止周期工作。要求幂等，可被多次调用。
        /// 宿主在卸载 / 关闭前一定调用一次。
        /// </summary>
        Task StopAsync(CancellationToken cancellationToken);

        /// <summary>
        /// 插件自定义配置字典。宿主会持久化到 config.json 的 plugins/{id} 节点。
        /// 返回 null 表示插件无配置。
        /// </summary>
        System.Collections.Generic.Dictionary<string, object> GetConfiguration();

        /// <summary>
        /// 应用从持久化存储读回的配置。允许未知 key 向前兼容。
        /// </summary>
        void ApplyConfiguration(System.Collections.Generic.Dictionary<string, object> config);
    }
}
