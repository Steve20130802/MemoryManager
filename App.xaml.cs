using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using MemoryManager.Contracts;
using MemoryManager.Models;
using MemoryManager.Plugins;
using MemoryManager.Services;
using MemoryManager.Views;

namespace MemoryManager
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            StartupTrace.Mark("App.OnStartup");
            DispatcherUnhandledException += (s, args) =>
            {
                Logger.Error("DispatcherUnhandledException", args.Exception);
                args.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                Logger.Fatal("AppDomain UnhandledException", args.ExceptionObject as Exception);
            };

            // ═══ 宿主自检：--selftest 在没有 Dispatcher 的环境里跑，避免 base.OnStartup 启动消息循环卡死 ═══
            if (e.Args.Contains("--selftest"))
            {
                RunSelfTest();
                return;
            }

            base.OnStartup(e);
            StartupTrace.Mark("base.OnStartup 返回");

            var logsDir = Path.Combine(AppContext.BaseDirectory, "logs");
            Directory.CreateDirectory(logsDir);

            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default;

            bool silent = e.Args.Contains("--silent");
            try
            {
                var mainWindow = new MainWindow(silent);
                StartupTrace.Mark("MainWindow 构造完成");
                if (!silent) mainWindow.Show();
                StartupTrace.Mark("MainWindow.Show() 返回");
            }
            catch (Exception ex)
            {
                Logger.Fatal("Startup MainWindow failed", ex);
                MessageBox.Show(ex.ToString(), "MemoryManager Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(-1);
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);
        private const int ATTACH_PARENT_PROCESS = -1;

        /// <summary>
        /// 宿主自检入口：在完整 WPF 依赖上下文里扫 Plugins/、实例化、初始化、启动，
        /// 把每步结果打到 Console。退出码 0 表示全通，非 0 表示有失败。
        /// 不构造 MainWindow / MainViewModel，避免绑 DispatcherTimer。
        /// </summary>
        private static void RunSelfTest()
        {
            // WinExe 默认没有 console，必须手动 attach 到父进程 PowerShell 的输出管道
            AttachConsole(ATTACH_PARENT_PROCESS);
            try
            {
                Console.WriteLine("=== MemoryManager Plugin Self-Test ===");

                // 插件根（与 PluginManager 默认保持一致）
                var pluginsRoot = Path.Combine(AppContext.BaseDirectory, "Plugins");
                Console.WriteLine($"Plugins root   : {pluginsRoot}");
                Console.WriteLine($"Root exists    : {Directory.Exists(pluginsRoot)}");

                var hostAssembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
                Console.WriteLine($"Host assembly  : {hostAssembly.FullName}");
                Console.WriteLine();

                // Config（只需要 AppConfig 里的 DisabledPlugins / Plugins 字典，selftest 不持久化）
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var config = AppConfig.Load();
                Console.WriteLine($"[T] AppConfig.Load              : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();

                var hostVersion = UpdateService.CurrentVersion;
                var mgr = new PluginManager(config, hostVersion, hostAssembly);
                Console.WriteLine($"[T] PluginManager ctor          : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();

                // 主界面构造里非插件部分的耗时（不涉及任何窗口）
                var cleaner = new MemoryCleanerService(new ProcessWhitelist(), new MemoryMonitorService());
                Console.WriteLine($"[T] MemoryCleanerService ctor   : {sw.Elapsed.TotalMilliseconds:F1} ms (IsElevated={cleaner.IsElevated})");
                sw.Restart();

                _ = new GarbageCleanerService();
                Console.WriteLine($"[T] GarbageCleanerService ctor  : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();

                var startupSvc = new StartupService();
                var autoStart = startupSvc.IsAutoStartEnabled();
                Console.WriteLine($"[T] StartupService.IsAutoStart  : {sw.Elapsed.TotalMilliseconds:F1} ms (enabled={autoStart})");
                sw.Restart();

                _ = new UpdateService();
                Console.WriteLine($"[T] UpdateService ctor          : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();

                // ═══ 1. 发现 + 实例化 ═══
                Console.WriteLine("[1] Discover + CreateInstance");
                var skipped = mgr.DiscoverAndRegister();
                Console.WriteLine($"[T] DiscoverAndRegister         : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();

                if (mgr.LastManifestErrors.Count > 0)
                {
                    Console.WriteLine($"  Manifest validation errors ({mgr.LastManifestErrors.Count}):");
                    foreach (var err in mgr.LastManifestErrors)
                        Console.WriteLine($"    [FAIL] {err}");
                }

                var totalDiscovered = mgr.Registrations.Count + skipped.Count;
                Console.WriteLine($"  Total discovered    : {totalDiscovered}");
                Console.WriteLine($"  PluginsRoots        : {string.Join(", ", mgr.PluginsRoots)}");

                var instanceOk = 0;
                var instanceFail = skipped.Count; // skipped 里的实例化失败已经算在 skipped 里
                Console.WriteLine("  Registered plugins:");
                foreach (var reg in mgr.Registrations)
                {
                    Console.WriteLine($"    [OK]   {reg.Manifest.Id} (priority={reg.Manifest.Priority}) -> {reg.Plugin.GetType().FullName}");
                    instanceOk++;
                }
                foreach (var (m, reason) in skipped)
                {
                    Console.WriteLine($"    [FAIL] {m?.Id ?? "?"}: {reason}");
                }

                // ═══ 2. 初始化 ═══
                Console.WriteLine();
                Console.WriteLine("[2] InitializeAllAsync");
                var initOk = 0;
                var initFail = 0;
                // 不 await——InitializeAllAsync 内部已经处理超时 + 异常隔离，但 selftest 要等它跑完
                mgr.InitializeAllAsync().Wait();
                Console.WriteLine($"[T] InitializeAllAsync          : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();
                foreach (var reg in mgr.Registrations)
                {
                    var ok = reg.Initialized;
                    Console.WriteLine($"    {(ok ? "[OK]" : "[FAIL]")}  {reg.Manifest.Id}  (State={reg.Plugin?.State})");
                    if (ok) initOk++; else initFail++;
                }

                // ═══ 3. 启动 ═══
                Console.WriteLine();
                Console.WriteLine("[3] StartAllAsync");
                mgr.StartAllAsync().Wait();
                Console.WriteLine($"[T] StartAllAsync               : {sw.Elapsed.TotalMilliseconds:F1} ms");
                sw.Restart();
                var viewCount = mgr.Views.All.Count;
                Console.WriteLine($"  Views registered : {viewCount}  (expected >= 4)");
                foreach (var v in mgr.Views.All)
                    Console.WriteLine($"    - {v.Key}  order={v.Order}  title=\"{v.Title}\"");

                // ═══ 4. 汇总 ═══
                Console.WriteLine();
                Console.WriteLine("=== Summary ===");
                Console.WriteLine($"  Discovered  : {totalDiscovered}");
                Console.WriteLine($"  Skipped     : {skipped.Count}");
                Console.WriteLine($"  Instances   : {instanceOk} ok, {instanceFail} fail");
                Console.WriteLine($"  Initialized : {initOk} ok, {initFail} fail");
                Console.WriteLine($"  Views       : {viewCount}");
                Console.WriteLine();

                var anyFail = skipped.Count > 0 || instanceFail > 0 || initFail > 0 || viewCount == 0;
                Console.WriteLine(anyFail ? "RESULT: FAIL" : "RESULT: OK");
                Environment.Exit(anyFail ? 1 : 0);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"=== SELFTEST FATAL: {ex}");
                Environment.Exit(2);
            }
        }
    }
}
