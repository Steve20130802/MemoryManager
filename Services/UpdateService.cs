using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MemoryManager.Services
{
    public class UpdateService
    {
        private const string CurrentVersion = "2.0.0";
        private const string UpdateCheckUrl = "https://api.github.com/repos/Steve20130802/MemoryManager/releases/latest";
        // 超时压到 10 秒：更新检查只是附加能力，不能长期占着一个连接和线程
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        static UpdateService()
        {
            // 只在静态构造里加一次；原来每次检查都 Add 同名头，第二次会直接抛异常导致更新检查永远失败
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("MemoryManager/2.0");
        }

        public class UpdateInfo
        {
            public string Version { get; set; }
            public string DownloadUrl { get; set; }
            public string Changelog { get; set; }
            public bool HasUpdate { get; set; }
        }

        public async Task<UpdateInfo> CheckForUpdateAsync()
        {
            try
            {
                var response = await _httpClient.GetStringAsync(UpdateCheckUrl);
                var release = JsonDocument.Parse(response);
                
               var latestVersion = release.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v');
                // assets 可能为空数组（未挂附件），取 [0] 前先做边界检查
                string downloadUrl = null;
                var assets = release.RootElement.GetProperty("assets");
                if (assets.ValueKind == JsonValueKind.Array && assets.GetArrayLength() > 0)
                {
                    downloadUrl = assets[0].GetProperty("browser_download_url").GetString();
                }
               var changelog = release.RootElement.GetProperty("body").GetString();

                var hasUpdate = IsNewerVersion(CurrentVersion, latestVersion);

                return new UpdateInfo
                {
                    Version = latestVersion,
                    DownloadUrl = downloadUrl,
                    Changelog = changelog,
                    HasUpdate = hasUpdate
                };
            }
            catch (Exception ex)
            {
                Logger.Warn($"Update check failed: {ex.Message}");
                return null;
            }
        }

        public string GetCurrentVersion() => CurrentVersion;

        private bool IsNewerVersion(string current, string latest)
        {
            if (string.IsNullOrEmpty(latest)) return false;
            
            var currentParts = current.Split('.');
            var latestParts = latest.Split('.');

            for (int i = 0; i < Math.Min(currentParts.Length, latestParts.Length); i++)
            {
                if (int.TryParse(currentParts[i], out int c) && int.TryParse(latestParts[i], out int l))
                {
                    if (l > c) return true;
                    if (l < c) return false;
                }
            }

            return latestParts.Length > currentParts.Length;
        }

        public async Task<string> DownloadUpdateAsync(string url)
        {
            var tempPath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MemoryManager",
                "updates",
                $"MemoryManager-{DateTime.Now:yyyyMMddHHmmss}.exe"
            );

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(tempPath));

            using var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            await using var fs = new System.IO.FileStream(tempPath, System.IO.FileMode.Create);
            await response.Content.CopyToAsync(fs);

            return tempPath;
        }
    }
}
