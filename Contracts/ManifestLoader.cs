using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MemoryManager.Contracts
{
    /// <summary>
    /// plugin.json 清单解析 + 校验器。
    ///
    /// 规则（Phase 1）：
    /// 1) 必填字段：id / name / version / contractVersion / entryType / minHostVersion
    /// 2) contractVersion 必须与宿主当前 Contracts 主版本一致（major 相等即可）
    /// 3) entryType 不能为空；若 entryAssembly 非空，则宿主版本最低要 >= MinHostVersion
    /// 4) 任何字段 / 版本不兼容 → 返回错误列表，不抛未捕获异常
    ///
    /// 无平台依赖，宿主 / 外部插件都可直接引用。
    /// </summary>
    public static class ManifestLoader
    {
        /// <summary>
        /// 当前 Contracts 的契约版本。宿主和插件都用它做版本比较。
        /// 主版本号（第一个数字）是强兼容门槛。
        /// </summary>
        public const string CurrentContractVersion = "1.0.0";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public class ManifestValidationError
        {
            public string Field { get; set; }
            public string Message { get; set; }
            public override string ToString() => $"[{Field}] {Message}";
        }

        public class LoadResult
        {
            public bool Success { get; set; }
            public PluginManifest Manifest { get; set; }
            public List<ManifestValidationError> Errors { get; set; } = new();
        }

        /// <summary>
        /// 从文件加载并校验。失败时 Success=false，Errors 包含具体原因。
        /// </summary>
        public static LoadResult LoadFromFile(string manifestPath, string hostVersion)
        {
            var result = new LoadResult();

            if (!File.Exists(manifestPath))
            {
                result.Errors.Add(new ManifestValidationError { Field = "file", Message = $"plugin.json 不存在: {manifestPath}" });
                return result;
            }

            PluginManifest manifest;
            try
            {
                var json = File.ReadAllText(manifestPath);
                manifest = JsonSerializer.Deserialize<PluginManifest>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                result.Errors.Add(new ManifestValidationError { Field = "json", Message = $"解析 JSON 失败: {ex.Message}" });
                return result;
            }

            if (manifest == null)
            {
                result.Errors.Add(new ManifestValidationError { Field = "json", Message = "plugin.json 为空" });
                return result;
            }

            manifest.BaseDirectory = Path.GetDirectoryName(manifestPath);

            Validate(manifest, hostVersion, result.Errors);
            if (result.Errors.Count == 0)
            {
                result.Success = true;
                result.Manifest = manifest;
            }
            return result;
        }

        /// <summary>
        /// 校验 manifest 内容。把所有错误攒起来一次返回，不提前 return。
        /// </summary>
        public static void Validate(PluginManifest manifest, string hostVersion, List<ManifestValidationError> errors)
        {
            if (errors == null) throw new ArgumentNullException(nameof(errors));

            // 必填字段
            if (string.IsNullOrWhiteSpace(manifest.Id)) errors.Add(new ManifestValidationError { Field = "id", Message = "id 不能为空" });
            if (string.IsNullOrWhiteSpace(manifest.Name)) errors.Add(new ManifestValidationError { Field = "name", Message = "name 不能为空" });
            if (string.IsNullOrWhiteSpace(manifest.Version)) errors.Add(new ManifestValidationError { Field = "version", Message = "version 不能为空" });
            if (string.IsNullOrWhiteSpace(manifest.ContractVersion)) errors.Add(new ManifestValidationError { Field = "contractVersion", Message = "contractVersion 不能为空" });
            if (string.IsNullOrWhiteSpace(manifest.EntryType)) errors.Add(new ManifestValidationError { Field = "entryType", Message = "entryType 不能为空" });
            if (string.IsNullOrWhiteSpace(manifest.MinHostVersion)) errors.Add(new ManifestValidationError { Field = "minHostVersion", Message = "minHostVersion 不能为空" });

            if (errors.Count > 0) return; // 缺字段就别往下校验了

            // 契约主版本兼容
            if (!IsMajorCompatible(manifest.ContractVersion, CurrentContractVersion))
                errors.Add(new ManifestValidationError
                {
                    Field = "contractVersion",
                    Message = $"契约主版本不兼容：插件要求 {manifest.ContractVersion}，宿主提供 {CurrentContractVersion}"
                });

            // 宿主版本 >= minHostVersion
            if (!IsVersionAtLeast(hostVersion, manifest.MinHostVersion))
                errors.Add(new ManifestValidationError
                {
                    Field = "minHostVersion",
                    Message = $"宿主版本 {hostVersion} 低于插件要求的最低版本 {manifest.MinHostVersion}"
                });

            // entryAssembly + base directory 文件存在性（有 entryAssembly 才做）
            if (!string.IsNullOrWhiteSpace(manifest.EntryAssembly) && !string.IsNullOrWhiteSpace(manifest.BaseDirectory))
            {
                var path = Path.Combine(manifest.BaseDirectory, manifest.EntryAssembly);
                if (!File.Exists(path))
                    errors.Add(new ManifestValidationError { Field = "entryAssembly", Message = $"指定的入口程序集不存在: {path}" });
            }
        }

        /// <summary>主版本号相同 → 兼容。major.m... 与 major.n... 比 major，忽略 build</summary>
        public static bool IsMajorCompatible(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            var am = a.Split('.');
            var bm = b.Split('.');
            if (am.Length == 0 || bm.Length == 0) return false;
            return int.TryParse(am[0], out var ai) && int.TryParse(bm[0], out var bi) && ai == bi;
        }

        /// <summary>宿主版本是否 >= 最低要求版本</summary>
        public static bool IsVersionAtLeast(string host, string min)
        {
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(min)) return false;
            if (!Version.TryParse(host, out var hv)) return false;
            if (!Version.TryParse(min, out var mv)) return false;
            return hv >= mv;
        }
    }
}
