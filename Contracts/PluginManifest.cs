using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MemoryManager.Contracts
{
    /// <summary>
    /// plugin.json 清单模型。与宿主版本强解耦，字段缺失会被清单校验器拒绝，
    /// 不会在后面运行时才炸。
    /// </summary>
    public class PluginManifest
    {
        /// <summary>插件唯一 ID，与 IPlugin.Id 必须一致</summary>
        [JsonPropertyName("id")]
        public string Id { get; set; }

        /// <summary>显示名称</summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }

        /// <summary>语义化版本 "major.minor.patch"</summary>
        [JsonPropertyName("version")]
        public string Version { get; set; }

        /// <summary>描述</summary>
        [JsonPropertyName("description")]
        public string Description { get; set; }

        /// <summary>
        /// 本插件使用的契约版本，宿主据此判断是否兼容。
        /// 与 MemoryManager.Contracts 版本号绑定。
        /// </summary>
        [JsonPropertyName("contractVersion")]
        public string ContractVersion { get; set; }

        /// <summary>
        /// 插件入口程序集文件名（不需要含路径，宿主从 plugin.json 所在目录找）。
        /// 内置插件留空 —— 宿主直接用 entryType 反射主程序集。
        /// </summary>
        [JsonPropertyName("entryAssembly")]
        public string EntryAssembly { get; set; }

        /// <summary>
        /// 入口类型全名（namespace.ClassName），必须实现 IPlugin。
        /// </summary>
        [JsonPropertyName("entryType")]
        public string EntryType { get; set; }

        /// <summary>
        /// 最低宿主版本要求，格式 "major.minor.patch"。
        /// 宿主版本低于该值时拒绝加载。
        /// </summary>
        [JsonPropertyName("minHostVersion")]
        public string MinHostVersion { get; set; }

        /// <summary>
        /// 插件声明的能力集合（可选），宿主可根据能力做路由。
        /// Phase 2 真正消费，Phase 1 只记录并原样透传。
        /// </summary>
        [JsonPropertyName("capabilities")]
        public List<string> Capabilities { get; set; } = new();

        /// <summary>
        /// 初始化超时秒数（可选）。宿主默认 15s，插件可自行缩短。
        /// </summary>
        [JsonPropertyName("initTimeoutSeconds")]
        public int? InitTimeoutSeconds { get; set; }

        /// <summary>
        /// 插件加载优先级，越小越先加载（可选）。
        /// 未指定时按发现顺序。
        /// </summary>
        [JsonPropertyName("priority")]
        public int Priority { get; set; } = 100;

        /// <summary>解析后宿主填的"从哪个目录加载"，清单本身不含</summary>
        [JsonIgnore]
        public string BaseDirectory { get; set; }

        /// <summary>解析后宿主填的"入口类型是否需要外部 DLL"</summary>
        [JsonIgnore]
        public bool IsExternal => !string.IsNullOrWhiteSpace(EntryAssembly);
    }
}
