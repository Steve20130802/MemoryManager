using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace MemoryManager.Contracts
{
    /// <summary>
    /// 插件发现器：扫描 Plugins/*/plugin.json，校验后按优先级排序返回。
    /// Phase 1 只负责扫、校验、排序；真正的实例化由宿主在主工程做。
    ///
    /// 纯无平台依赖，宿主和测试都可复用。
    /// </summary>
    public class PluginDiscoverer
    {
        private readonly string _pluginsRoot;
        private readonly string _hostVersion;

        public PluginDiscoverer(string pluginsRoot, string hostVersion)
        {
            _pluginsRoot = pluginsRoot;
            _hostVersion = hostVersion;
        }

        /// <summary>
        /// 返回所有发现到的有效清单，按 priority 升序（小的先加载）。
        /// 无效的（文件缺失 / 校验失败）会记录到 Errors 列表。
        /// </summary>
        public List<PluginManifest> Discover(out List<ManifestLoader.ManifestValidationError> errors)
        {
            errors = new List<ManifestLoader.ManifestValidationError>();
            var valid = new List<PluginManifest>();

            if (!Directory.Exists(_pluginsRoot)) return valid;

            // 扫描 Plugins/<id>/plugin.json —— 每个插件一个子目录
            var manifests = Directory.GetFiles(_pluginsRoot, "plugin.json", SearchOption.AllDirectories);
            foreach (var manifestPath in manifests)
            {
                var loadResult = ManifestLoader.LoadFromFile(manifestPath, _hostVersion);
                if (!loadResult.Success)
                {
                    foreach (var err in loadResult.Errors)
                    {
                        errors.Add(new ManifestLoader.ManifestValidationError
                        {
                            Field = $"[{Path.GetDirectoryName(manifestPath)}] {err.Field}",
                            Message = err.Message
                        });
                    }
                    continue;
                }

                // 避免重复 id
                if (valid.Any(m => m.Id == loadResult.Manifest.Id))
                {
                    errors.Add(new ManifestLoader.ManifestValidationError
                    {
                        Field = "id",
                        Message = $"发现重复的插件 id: {loadResult.Manifest.Id}，跳过后加载的那个"
                    });
                    continue;
                }

                valid.Add(loadResult.Manifest);
            }

            valid.Sort((a, b) => a.Priority.CompareTo(b.Priority));
            return valid;
        }

        /// <summary>
        /// Phase 1 宿主用的反射入口：根据 manifest 创建 IPlugin 实例。
        /// - 内置插件（entryAssembly 为空）：从 entryAssembly 同目录程序集反射
        ///   若 manifest.BaseDirectory 不在 AppDomain 里，宿主要先把主程序集拷贝过去。
        /// Phase 1 我们统一让主程序把内置插件的 plugin.json 放到 Plugins/<id>/，
        /// 宿主从主程序集反射 entryType（忽略 entryAssembly 字段）。
        /// - 外部插件（entryAssembly 非空）：AssemblyLoadContext.LoadFromAssemblyPath 后反射
        /// </summary>
        public static IPlugin CreateInstance(PluginManifest manifest, Assembly fallbackAssembly = null)
        {
            // 清单里的 entryType 可能是程序集限定名 "FQN, AssemblyName"。
            // 对内置插件我们已经有 hostAssembly 可用，用程序集限定名再让 CLR 去解析一次 assembly 反而会
            // 因为 loader 上下文不一致（WPF 宿主里 entry 与 executing assembly 可能不同）返回 null。
            // 策略：先剥离 ", ..." 后缀拿 fullName，用目标 assembly.GetType(fullName, false) 直接查，
            // 再 fallback 回 Type.GetType(qualifier) 走全局解析。
            var entryType = manifest.EntryType ?? "";
            var comma = entryType.IndexOf(',');
            var fullName = comma > 0 ? entryType.Substring(0, comma).Trim() : entryType.Trim();

            Assembly assembly;
            if (!manifest.IsExternal)
            {
                assembly = fallbackAssembly ?? Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            }
            else
            {
                var asmPath = Path.Combine(manifest.BaseDirectory, manifest.EntryAssembly);
                assembly = Assembly.LoadFrom(asmPath);
            }

            var type = assembly.GetType(fullName, throwOnError: false, ignoreCase: false)
                       ?? (comma > 0 ? Type.GetType(entryType, throwOnError: false, ignoreCase: false) : null);

            if (type == null)
            {
                // 把目标 assembly 里所有实现了 IPlugin 的类型列出来，诊断更清楚
                var candidates = new List<string>();
                try
                {
                    foreach (var t in assembly.GetTypes())
                    {
                        if (typeof(IPlugin).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract)
                            candidates.Add(t.FullName);
                    }
                }
                catch { /* reflection 失败不影响主错误 */ }

                var tip = candidates.Count == 0
                    ? $"目标 assembly({assembly.GetName().Name}) 里没有任何 IPlugin 实现，可能清单 entryAssembly/entryType 写错"
                    : $"目标 assembly({assembly.GetName().Name}) 里可反射到的 IPlugin: [{string.Join(", ", candidates)}]";
                throw new InvalidOperationException($"插件入口类型未找到: {entryType} (assembly={assembly.GetName().Name}). {tip}");
            }
            if (!typeof(IPlugin).IsAssignableFrom(type))
                throw new InvalidOperationException($"类型 {type.FullName} 未实现 MemoryManager.Contracts.IPlugin");

            try
            {
                return (IPlugin)Activator.CreateInstance(type);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"插件实例化失败: {manifest.EntryType}", ex);
            }
        }
    }
}
