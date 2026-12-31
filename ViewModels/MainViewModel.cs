using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MemoryManager.Contracts;
using MemoryManager.Models;
using MemoryManager.Plugins;
using MemoryManager.Services;
using MemoryManager.Views;
using MemoryManager.Views.Pages;

namespace MemoryManager.ViewModels
{
    public class RelayCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
        public RelayCommand(Action execute, Func<bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute(object parameter) => _canExecute?.Invoke() ?? true;
        public void Execute(object parameter) => _execute();
    }

    public class RelayCommand<T> : ICommand
    {
        private readonly Action<T> _execute;
        private readonly Func<T, bool> _canExecute;
        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
        public RelayCommand(Action<T> execute, Func<T, bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute(object parameter) => _canExecute?.Invoke((T)parameter) ?? true;
        public void Execute(object parameter) => _execute((T)parameter);
    }

    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly MemoryCleanerService _cleanerService;
        private readonly GarbageCleanerService _garbageCleaner;
        private readonly StartupService _startupService;
        private readonly UpdateService _updateService;
        private readonly AppConfig _config;
        private readonly DispatcherTimer _configSaveTimer;
        private readonly PluginManager _pluginManager;
        private readonly PluginInstaller _pluginInstaller;
        private bool _isDisposed;
        private readonly ObservableCollection<Models.MemoryHistoryPoint> _memoryHistory = new();

        private readonly Action<SystemMemoryInfo> _memListener;
        private readonly Action<List<ProcessMemoryInfo>> _procListener;
        private readonly List<(PluginManifest Manifest, string Reason)> _discoveryDiagnostics = new();

        private DateTime _lastAutoCleanUtc = DateTime.MinValue;

        public event PropertyChangedEventHandler PropertyChanged;

        // ═══════════════════════════════════════════════════════
        // 原有属性区
        // ═══════════════════════════════════════════════════════
        #region Properties
        private SystemMemoryInfo _systemInfo;
        public SystemMemoryInfo SystemInfo { get => _systemInfo; set { _systemInfo = value; OnPropertyChanged(); } }
        private uint _memoryUsagePercent;
        public uint MemoryUsagePercent { get => _memoryUsagePercent; set { _memoryUsagePercent = value; OnPropertyChanged(); } }
        private string _totalMemory;
        public string TotalMemory { get => _totalMemory; set { _totalMemory = value; OnPropertyChanged(); } }
        private string _availableMemory;
        public string AvailableMemory { get => _availableMemory; set { _availableMemory = value; OnPropertyChanged(); } }
        private string _usedMemory;
        public string UsedMemory { get => _usedMemory; set { _usedMemory = value; OnPropertyChanged(); } }
        private string _statusMessage;
        public string StatusMessage { get => _statusMessage; set { _statusMessage = value; OnPropertyChanged(); } }
        private bool _isAdmin;
        public bool IsAdmin { get => _isAdmin; set { _isAdmin = value; OnPropertyChanged(); } }
        private bool _isCleaning;
        public bool IsCleaning { get => _isCleaning; set { _isCleaning = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); } }
        private string _cleanButtonText;
        public string CleanButtonText { get => _cleanButtonText; set { _cleanButtonText = value; OnPropertyChanged(); } }
        private bool _autoCleanEnabled;
        public bool AutoCleanEnabled { get => _autoCleanEnabled; set { _autoCleanEnabled = value; OnPropertyChanged(); _config.AutoCleanEnabled = value; RequestConfigSave(); if (value) StatusMessage = Lang.Get("AutoCleanEnabled", AutoCleanThreshold, _config.CleanIntervalSeconds); else StatusMessage = Lang.Get("AutoCleanDisabled"); } }
        private int _autoCleanThreshold;
        public int AutoCleanThreshold { get => _autoCleanThreshold; set { _autoCleanThreshold = value; _config.AutoCleanThreshold = value; RequestConfigSave(); OnPropertyChanged(); } }
        private bool _isAutoStartEnabled;
        public bool IsAutoStartEnabled { get => _isAutoStartEnabled; set { if (_isAutoStartEnabled == value) return; var s = value ? _startupService.EnableAutoStart() : _startupService.DisableAutoStart(); if (s) { _isAutoStartEnabled = value; _config.StartWithWindows = value; _config.Save(); OnPropertyChanged(); StatusMessage = value ? Lang.Get("AutoStartEnabled") : Lang.Get("AutoStartDisabled"); } else StatusMessage = value ? Lang.Get("AutoStartFailed") : Lang.Get("AutoStartDisableFailed"); } }
        private string _selectedLanguage;
        public string SelectedLanguage { get => _selectedLanguage; set { if (_selectedLanguage == value) return; _selectedLanguage = value; _config.Language = value; _config.Save(); Lang.SetLanguage(value); OnPropertyChanged(); RefreshAllText(); } }
        public string WindowTitle => Lang.Get("AppTitle") + " v" + UpdateService.CurrentVersion;
        private ObservableCollection<ProcessMemoryInfo> _processList;
        public ObservableCollection<ProcessMemoryInfo> ProcessList { get => _processList; set { _processList = value; OnPropertyChanged(); } }
        private ProcessMemoryInfo _selectedProcess;
        public ProcessMemoryInfo SelectedProcess { get => _selectedProcess; set { _selectedProcess = value; OnPropertyChanged(); } }
        public ObservableCollection<Models.MemoryHistoryPoint> MemoryHistory => _memoryHistory;

        private bool _isWindowVisible = true;

        /// <summary>
        /// 主窗口当前是否可见。最小化到托盘时停更进程表和历史曲线：
        /// 隐藏状态下这些绑定没人看，却会持续产生 ObservableCollection 变更和渲染开销。
        /// 恢复可见时通过总线请求立即补一次采样，避免等下一个周期。
        /// </summary>
        public bool IsWindowVisible
        {
            get => _isWindowVisible;
            set
            {
                if (_isWindowVisible == value) return;
                _isWindowVisible = value;
                if (value) _pluginManager?.Bus.Publish(BusTopics.UiRefreshRequested, "");
            }
        }

        /// <summary>主窗口导航页：由插件视图注册表装配，主窗口 XAML 不再硬写页面</summary>
        public ObservableCollection<PageDescriptor> Pages { get; } = new();
        public ObservableCollection<string> Languages { get; } = new(Lang.GetSupportedLanguages());
        public ICommand RefreshCommand { get; }
        public ICommand CleanAllCommand { get; }
        public ICommand CleanGarbageCommand { get; }
        public ICommand CleanProcessCommand { get; }

        public PluginManager Plugins => _pluginManager;

        // 从插件注册表里取出的具体插件实例（UI 绑定用）
        public GameModePlugin GameMode { get; private set; }
        public DevModePlugin DevMode { get; private set; }
        public LogAnalysisPlugin LogAnalysis { get; private set; }

        // ═══ 模式插件 Enabled 开关（CheckBox 双向绑定） ═══
        public bool GameModeEnabled
        {
            get => GameMode?.GetState().IsEnabled ?? false;
            set { GameMode?.ApplyConfiguration(new Dictionary<string, object> { ["Enabled"] = value }); _pluginManager.SavePluginConfigPublic(GameMode?.Id ?? "", GameMode?.GetConfiguration()); OnPropertyChanged(); }
        }
        public bool DevModeEnabled
        {
            get => DevMode?.GetState().IsEnabled ?? false;
            set { DevMode?.ApplyConfiguration(new Dictionary<string, object> { ["Enabled"] = value }); _pluginManager.SavePluginConfigPublic(DevMode?.Id ?? "", DevMode?.GetConfiguration()); OnPropertyChanged(); }
        }
        public bool LogAnalysisEnabled
        {
            get => LogAnalysis?.GetState().IsEnabled ?? false;
            set { LogAnalysis?.ApplyConfiguration(new Dictionary<string, object> { ["Enabled"] = value }); _pluginManager.SavePluginConfigPublic(LogAnalysis?.Id ?? "", LogAnalysis?.GetConfiguration()); OnPropertyChanged(); }
        }
        public int DevModeThreshold
        {
            get { var cfg = DevMode?.GetConfiguration(); if (cfg != null && cfg.TryGetValue("WarnThresholdPct", out var v) && v is int i) return i; return 85; }
            set { DevMode?.ApplyConfiguration(new Dictionary<string, object> { ["WarnThresholdPct"] = value }); _pluginManager.SavePluginConfigPublic(DevMode?.Id ?? "", DevMode?.GetConfiguration()); OnPropertyChanged(); }
        }
        #endregion

        // ═══════════════════════════════════════════════════════
        // Tab 2 — GameMode 绑定属性
        // ═══════════════════════════════════════════════════════
        #region GameMode UI Bindings
        private bool _gameModeDetected;
        public bool GameModeDetected { get => _gameModeDetected; set { _gameModeDetected = value; OnPropertyChanged(); OnPropertyChanged(nameof(GameDetectedText)); } }
        public string GameDetectedText => GameModeDetected ? Lang.Get("GameDetected") : Lang.Get("GameNotDetected");

        private string _gameName;
        public string GameName { get => _gameName; set { _gameName = value; OnPropertyChanged(); } }

        private string _gameDurationText;
        public string GameDurationText { get => _gameDurationText; set { _gameDurationText = value; OnPropertyChanged(); } }

        private string _gameKeywordsDisplay;
        public string GameKeywordsDisplay { get => _gameKeywordsDisplay; set { _gameKeywordsDisplay = value; OnPropertyChanged(); } }

        /// <summary>用户在 TextBox 里编辑的关键字（逗号分隔）</summary>
        private string _gameKeywordsInput;
        public string GameKeywordsInput
        {
            get => _gameKeywordsInput ?? GameMode?.GetKeywordsDisplay() ?? "";
            set { _gameKeywordsInput = value; OnPropertyChanged(); }
        }

        public ICommand SaveGameKeywordsCommand { get; }
        #endregion

        // ═══════════════════════════════════════════════════════
        // Tab 3 — DevMode 绑定属性
        // ═══════════════════════════════════════════════════════
        #region DevMode UI Bindings
        private double _devPeakPct;
        public double DevPeakPct { get => _devPeakPct; set { _devPeakPct = value; OnPropertyChanged(); OnPropertyChanged(nameof(DevPeakPctText)); } }
        public string DevPeakPctText => DevPeakPct > 0 ? $"{DevPeakPct:F1}%" : "--";

        private string _devPeakProcess;
        public string DevPeakProcess { get => _devPeakProcess; set { _devPeakProcess = value; OnPropertyChanged(); } }

        private double _devPeakMB;
        public double DevPeakMB { get => _devPeakMB; set { _devPeakMB = value; OnPropertyChanged(); OnPropertyChanged(nameof(DevPeakMBText)); } }
        public string DevPeakMBText => DevPeakMB > 0 ? $"{DevPeakMB:F0} MB" : "--";

        private string _devLastActivity;
        public string DevLastActivity { get => _devLastActivity; set { _devLastActivity = value; OnPropertyChanged(); } }

        private string _devKeywordsInput;
        public string DevKeywordsInput
        {
            get => _devKeywordsInput ?? DevMode?.GetKeywordsDisplay() ?? "";
            set { _devKeywordsInput = value; OnPropertyChanged(); }
        }

        public ObservableCollection<AlertRecord> DevAlerts { get; } = new();

        // 告警列表只在真的新增告警时重建，避免每轮采样 Clear + Add 反复触发 UI 更新
        private int _devAlertCount;
        private DateTime _devAlertLastTime = DateTime.MinValue;

        public ICommand ResetDevPeakCommand { get; }
        public ICommand SaveDevKeywordsCommand { get; }
        #endregion

        // ═══════════════════════════════════════════════════════
        // Tab 4 — LogAnalysis 绑定属性
        // ═══════════════════════════════════════════════════════
        #region LogAnalysis UI Bindings
        private long _logSamples;
        public long LogSamples { get => _logSamples; set { _logSamples = value; OnPropertyChanged(); } }

        private double _logSizeMB;
        public double LogSizeMB { get => _logSizeMB; set { _logSizeMB = value; OnPropertyChanged(); OnPropertyChanged(nameof(LogSizeText)); } }
        public string LogSizeText => $"{LogSizeMB:F1} MB";

        private string _logPeakLoadText;
        public string LogPeakLoadText { get => _logPeakLoadText; set { _logPeakLoadText = value; OnPropertyChanged(); } }

        private string _logAverageLoadText;
        public string LogAverageLoadText { get => _logAverageLoadText; set { _logAverageLoadText = value; OnPropertyChanged(); } }

        private string _logSampleCountText;
        public string LogSampleCountText { get => _logSampleCountText; set { _logSampleCountText = value; OnPropertyChanged(); } }

        public ObservableCollection<string> LogPeakHours { get; } = new();

        /// <summary>查询统计用的时间范围索引（0=1h,1=6h,2=24h,3=7d,4=30d）</summary>
        private int _logQueryRangeIndex = 3; // 默认 7 天
        public int LogQueryRangeIndex { get => _logQueryRangeIndex; set { _logQueryRangeIndex = value; OnPropertyChanged(); } }
        private static readonly int[] RangeHoursMap = { 1, 6, 24, 168, 720 };

        public ICommand QueryLogStatsCommand { get; }
        public ICommand RefreshLogStatusCommand { get; }
        #endregion

        // ═══════════════════════════════════════════════════════
        // 构造 + 初始化
        // ═══════════════════════════════════════════════════════
        public MainViewModel()
        {
            _processList = new ObservableCollection<ProcessMemoryInfo>();
            Logger.Info("MemoryManager v2.0.0 starting...");
            StartupTrace.Mark("MainViewModel.ctor 开始");

            _config = AppConfig.Load();
            StartupTrace.Mark("AppConfig.Load");
            Lang.SetLanguage(_config.Language);
            _selectedLanguage = _config.Language;
            _cleanerService = new MemoryCleanerService(new ProcessWhitelist(_config.ProcessWhitelist), new MemoryMonitorService());
            _garbageCleaner = new GarbageCleanerService();
            _startupService = new StartupService();
            _updateService = new UpdateService();
            StartupTrace.Mark("服务构造(MemoryCleaner/Garbage/Startup/Update)");

            // ─── 插件管理器：只做构造（廉价）；发现 / 实例化 / 初始化 / 启动全部放后台，先出窗口 ───
            var hostVersion = _updateService.GetCurrentVersion();
            _pluginManager = new PluginManager(_config, hostVersion);
            _pluginInstaller = new PluginInstaller(_config, _pluginManager, hostVersion);

            // UI 层（MainViewModel）订阅 DataBus 在插件 StartAsync 之前，
            // 防止插件启动后第一波采样被丢掉
            _memListener = OnSystemMemorySampled;
            _procListener = OnProcessListUpdated;
            _pluginManager.Bus.Subscribe(BusTopics.SystemMemorySampled, _memListener);
            _pluginManager.Bus.Subscribe(BusTopics.ProcessListUpdated, _procListener);

            // 启动占位页：窗口一出现就有内容，插件就绪后整体替换
            Pages.Add(new PageDescriptor(Lang.Get("LoadingPlugins"), BuildLoadingView()));
            StartupTrace.Mark("插件后台加载已排队");

            // ─── 后台：发现 → 实例化 → 初始化 → 启动，完成后回 UI 线程抽实例 + 重建页面 ───
            _ = Task.Run(async () =>
            {
                List<(PluginManifest Manifest, string Reason)> skipped;
                try
                {
                    skipped = _pluginManager.DiscoverAndRegister();
                }
                catch (Exception ex)
                {
                    Logger.Error("[Plugin] 插件发现失败", ex);
                    skipped = new List<(PluginManifest, string)>();
                }

                try
                {
                    await _pluginManager.InitializeAllAsync();
                    await _pluginManager.StartAllAsync();
                }
                catch (Exception ex)
                {
                    Logger.Error("[Plugin] 插件初始化/启动失败", ex);
                }

                Application.Current?.Dispatcher.InvokeAsync(() =>
                {
                    foreach (var (manifest, reason) in skipped)
                        Logger.Warn($"[Discovery] 跳过 {manifest?.Id ?? "?"}: {reason}");
                    _discoveryDiagnostics.Clear();
                    _discoveryDiagnostics.AddRange(skipped);

                    // 插件实例就绪后才抽出来给 UI 绑定（发现阶段实例还不存在）
                    AttachPluginInstances();
                    BuildPages();
                    StartupTrace.Mark("插件就绪并重建页面");
                });
            });

            _autoCleanThreshold = _config.AutoCleanThreshold;
            IsAdmin = _cleanerService.IsElevated;
            StartupTrace.Mark("IsElevated(提权检测)");
            _isAutoStartEnabled = _startupService.IsAutoStartEnabled();
            StartupTrace.Mark("读开机自启(注册表)");
            _autoCleanEnabled = _config.AutoCleanEnabled;
            CleanButtonText = Lang.Get("OneClickClean");
            StatusMessage = IsAdmin ? Lang.Get("AdminMode") : Lang.Get("NormalMode");

            RefreshCommand = new RelayCommand(ManualRefresh);
            CleanAllCommand = new RelayCommand(ExecuteCleanAll, () => !IsCleaning);
            CleanGarbageCommand = new RelayCommand(ExecuteCleanGarbage, () => !IsCleaning);
            CleanProcessCommand = new RelayCommand<object>(ExecuteCleanProcess);

            // ═══ 新增 Commands ═══
            SaveGameKeywordsCommand = new RelayCommand(SaveGameKeywords);
            SaveDevKeywordsCommand = new RelayCommand(SaveDevKeywords);
            ResetDevPeakCommand = new RelayCommand(ResetDevPeak);
            QueryLogStatsCommand = new RelayCommand(async () => await QueryLogStatsAsync());
            RefreshLogStatusCommand = new RelayCommand(RefreshLogStatus);

            _configSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _configSaveTimer.Tick += (s, e) => { _configSaveTimer.Stop(); _config.Save(); };

            Logger.Info($"v2.0.0 UI 就绪: Admin={IsAdmin}, Lang={_config.Language}, Threshold={_autoCleanThreshold}%, AutoClean={_autoCleanEnabled}");
            // 只在版本号变化时落盘，避免每次启动都写 config.json（同步 IO）
            if (!string.Equals(_config.LastVersion, hostVersion, StringComparison.Ordinal))
            {
                _config.LastVersion = hostVersion;
                _config.Save();
            }
            StartupTrace.Mark("MainViewModel.ctor 结束");
            Task.Run(CheckForUpdateInBackground);
        }

        /// <summary>
        /// 插件初始化完成后，把 UI 直接绑定的三个具体插件实例抽出来，并刷新依赖它们的绑定属性。
        /// 必须在 UI 线程调用。
        /// </summary>
        private void AttachPluginInstances()
        {
            foreach (var reg in _pluginManager.Registrations)
            {
                switch (reg.Manifest.Id)
                {
                    case "mode.game.builtin" when reg.Plugin is GameModePlugin gm: GameMode = gm; break;
                    case "mode.dev.builtin" when reg.Plugin is DevModePlugin dm: DevMode = dm; break;
                    case "loganalysis.builtin" when reg.Plugin is LogAnalysisPlugin la: LogAnalysis = la; break;
                }
            }

            _gameKeywordsInput = GameMode?.GetKeywordsDisplay() ?? "";
            _devKeywordsInput = DevMode?.GetKeywordsDisplay() ?? "";

            OnPropertyChanged(nameof(GameModeEnabled));
            OnPropertyChanged(nameof(DevModeEnabled));
            OnPropertyChanged(nameof(LogAnalysisEnabled));
            OnPropertyChanged(nameof(DevModeThreshold));
            OnPropertyChanged(nameof(GameKeywordsInput));
            OnPropertyChanged(nameof(DevKeywordsInput));

            Logger.Info($"v2.0.0 插件就绪: Plugins={_pluginManager.Registrations.Count}");
        }

        /// <summary>启动占位页：插件加载期间给用户一个明确的"正在加载"提示，避免空白可交互区</summary>
        private static FrameworkElement BuildLoadingView()
        {
            return new TextBlock
            {
                Text = Lang.Get("LoadingPlugins"),
                FontSize = 16,
                Foreground = Brushes.Gray,
                Margin = new Thickness(24, 20, 24, 20)
            };
        }

        /// <summary>插件页面构造失败时的占位视图：把失败原因显示在该 Tab 内，而不是留空白</summary>
        private static FrameworkElement BuildViewFaultView(string key, Exception ex)
        {
            return new TextBlock
            {
                Text = ex == null
                    ? $"页面 {key} 的工厂未返回内容（详见 logs/MemoryManager.txt）"
                    : $"页面 {key} 构造失败：{ex.Message}\n详细错误见 logs/MemoryManager.txt",
                FontSize = 13,
                Foreground = Brushes.Orange,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(24, 20, 24, 20)
            };
        }

        // ═══════════════════════════════════════════════════════
        // DataBus 回调 —— MonitorPlugin 推过来的数据
        // ═══════════════════════════════════════════════════════
        #region DataBus Callbacks
        private void OnSystemMemorySampled(SystemMemoryInfo info)
        {
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                // 隐藏到托盘时跳过所有 UI 绑定更新，只保留自动清理判断
                if (IsWindowVisible)
                {
                    SystemInfo = info;
                    MemoryUsagePercent = info.MemoryLoad;
                    TotalMemory = info.TotalPhysicalFormatted;
                    AvailableMemory = info.AvailablePhysicalFormatted;
                    UsedMemory = info.UsedPhysicalFormatted;

                    _memoryHistory.Add(new Models.MemoryHistoryPoint { Value = info.MemoryLoad });
                    if (_memoryHistory.Count > 60) _memoryHistory.RemoveAt(0);
                    OnPropertyChanged(nameof(MemoryHistory));

                    RefreshDevModeState();
                }

                // 自动清理必须遵守 CleanIntervalSeconds：否则 3 秒一次的采样会让它在内存高位反复清理
                var cleanInterval = Math.Max(10, _config.CleanIntervalSeconds);
                if (_autoCleanEnabled && !_isCleaning && info.MemoryLoad >= _autoCleanThreshold
                    && (DateTime.UtcNow - _lastAutoCleanUtc).TotalSeconds >= cleanInterval)
                {
                    _lastAutoCleanUtc = DateTime.UtcNow;
                    _ = ExecuteAutoOptimize(info.MemoryLoad);
                }
            });
        }

        private void OnProcessListUpdated(List<ProcessMemoryInfo> list)
        {
            if (!IsWindowVisible) return;
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (!IsWindowVisible) return;
                // 原位合并更新：保留已有行对象，DataGrid 选中与滚动位置不丢
                if (_processList == null)
                {
                    ProcessList = new ObservableCollection<ProcessMemoryInfo>(list);
                    RefreshGameModeState();
                    return;
                }
                var byPid = new Dictionary<uint, ProcessMemoryInfo>();
                foreach (var item in _processList) byPid[item.ProcessId] = item;
                var seen = new HashSet<uint>();
                int insertAt = 0;
                foreach (var item in list)
                {
                    seen.Add(item.ProcessId);
                    if (byPid.TryGetValue(item.ProcessId, out var old))
                    {
                        old.ProcessName = item.ProcessName;
                        old.WorkingSetSize = item.WorkingSetSize;
                        old.PrivateMemorySize = item.PrivateMemorySize;
                        old.PeakWorkingSetSize = item.PeakWorkingSetSize;
                        old.PageFaultCount = item.PageFaultCount;
                    }
                    else
                    {
                        _processList.Insert(Math.Min(insertAt, _processList.Count), item);
                    }
                    insertAt++;
                }
                for (int i = _processList.Count - 1; i >= 0; i--)
                    if (!seen.Contains(_processList[i].ProcessId)) _processList.RemoveAt(i);
                RefreshGameModeState();
            });
        }
        #endregion

        // ═══════════════════════════════════════════════════════
        // 插件状态刷新
        // ═══════════════════════════════════════════════════════
        #region Plugin State Refresh
        private void RefreshGameModeState()
        {
            if (GameMode == null) return;
            var (_, detected, name, startTime, _) = GameMode.GetState();
            GameModeDetected = detected;
            GameName = name ?? "—";
            // 关键字展示不再每轮覆写输入框：否则用户正在编辑时会被采样刷新顶掉
            var display = GameMode.GetKeywordsDisplay();
            if (display != _gameKeywordsDisplay) GameKeywordsDisplay = display;

            if (detected && startTime.HasValue)
            {
                var dur = DateTime.Now - startTime.Value;
                GameDurationText = dur.TotalHours >= 1 ? $"{dur.TotalHours:F1} 小时" : $"{dur.TotalMinutes:F0} 分钟";
            }
            else
            {
                GameDurationText = "—";
            }
        }

        private void RefreshDevModeState()
        {
            if (DevMode == null) return;
            var state = DevMode.GetState();
            DevPeakPct = state.PeakMemoryPct;
            DevPeakProcess = state.PeakProcessName ?? "—";
            DevPeakMB = state.PeakProcessMB;
            DevLastActivity = state.LastActivity;

            var lastAlertTime = state.Alerts.Count > 0 ? state.Alerts[state.Alerts.Count - 1].Time : DateTime.MinValue;
            if (state.Alerts.Count != _devAlertCount || lastAlertTime != _devAlertLastTime)
            {
                _devAlertCount = state.Alerts.Count;
                _devAlertLastTime = lastAlertTime;
                DevAlerts.Clear();
                foreach (var a in state.Alerts) DevAlerts.Add(a);
            }
        }

        private void RefreshLogStatus()
        {
            if (LogAnalysis == null) return;
            var (_, path, samples, sizeMB) = LogAnalysis.GetState();
            LogSamples = samples;
            LogSizeMB = sizeMB;
        }
        #endregion

        // ═══════════════════════════════════════════════════════
        // 插件操作 Commands
        // ═══════════════════════════════════════════════════════
        #region Plugin Commands
        private void SaveGameKeywords()
        {
            GameMode?.UpdateKeywords(GameKeywordsInput);
            _pluginManager.SavePluginConfigPublic(GameMode?.Id ?? "", GameMode?.GetConfiguration());
            RefreshGameModeState();
            StatusMessage = Lang.Get("GameKeywordsSaved");
        }

        private void SaveDevKeywords()
        {
            DevMode?.UpdateKeywords(DevKeywordsInput);
            _pluginManager.SavePluginConfigPublic(DevMode?.Id ?? "", DevMode?.GetConfiguration());
            RefreshDevModeState();
            StatusMessage = Lang.Get("DevKeywordsSaved");
        }

        private void ResetDevPeak()
        {
            DevMode?.ResetPeak();
            RefreshDevModeState();
            StatusMessage = Lang.Get("DevPeakReset");
        }

        private async Task QueryLogStatsAsync()
        {
            if (LogAnalysis == null) return;
            try
            {
                StatusMessage = Lang.Get("QueryingLogStats");
                var range = LogQueryRangeIndex >= 0 && LogQueryRangeIndex < RangeHoursMap.Length ? RangeHoursMap[LogQueryRangeIndex] : 168;
                var stats = await Task.Run(() => LogAnalysis.QueryStats(
                    DateTime.Now.AddHours(-range),
                    DateTime.Now));

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    LogPeakLoadText = stats.PeakLoad > 0 ? $"{stats.PeakLoad:F1}%" : "--";
                    LogAverageLoadText = stats.AverageLoad > 0 ? $"{stats.AverageLoad:F1}%" : "--";
                    LogSampleCountText = stats.SampleCount > 0 ? stats.SampleCount.ToString("N0") : "--";

                    LogPeakHours.Clear();
                    foreach (var h in stats.PeakHours) LogPeakHours.Add(h);

                    StatusMessage = Lang.Get("LogQueryComplete", stats.SampleCount, stats.PeakLoad, stats.AverageLoad);
                });
            }
            catch (Exception ex)
            {
                StatusMessage = Lang.Get("LogQueryFailed", ex.Message);
            }
        }
        #endregion

        // ═══════════════════════════════════════════════════════
        // 插件页面装配（视图注册表 → 主窗口 Region）
        // ═══════════════════════════════════════════════════════
        #region Plugin Pages
        /// <summary>
        /// 在 UI 线程把插件注册的视图工厂变成真实页面。
        /// 单个插件建视图失败只记录崩溃标记并跳过，不影响其他页面。
        ///
        /// 兜底：当没有任何插件工作时，追加一个诊断占位 Tab，列出发现/跳过/运行时失败数，
        /// 避免主窗口标题栏下面整条空白（用户完全无反馈）。
        /// </summary>
        private void BuildPages()
        {
            if (_isDisposed) return;
            StartupTrace.Mark($"BuildPages 开始(views={_pluginManager.Views.All.Count})");

            Pages.Clear();
            foreach (var rv in _pluginManager.Views.All)
            {
                // 惰性：只登记工厂，页面真正被选中时才构造（4 个插件页不再启动时全建一遍）
                var registration = rv;
                Pages.Add(new PageDescriptor(registration.Title, () =>
                {
                    try
                    {
                        if (registration.Factory() is FrameworkElement view)
                        {
                            view.DataContext = this;
                            return view;
                        }
                        Logger.Warn($"[View] 工厂未返回 FrameworkElement: {registration.Key}");
                        return BuildViewFaultView(registration.Key, null);
                    }
                    catch (Exception ex)
                    {
                        _pluginManager.RecordFault(registration.PluginId, "ViewFactory", ex, ex.Message);
                        return BuildViewFaultView(registration.Key, ex);
                    }
                }));
            }

            var registered = _pluginManager.Registrations.Count;
            var skipped = _discoveryDiagnostics.Count;
            var runtimeFaults = _pluginManager.SessionFaultCount;
            var viewCount = _pluginManager.Views.All.Count;
            // 兜底：只要"注册数 0 / 视图全空 / 运行时失败 > 0"任一成立，就追加诊断页。
            // Views.All.Count == 0 比 Pages.Count == 0 更早——ViewRegistry 里一个视图都没注册时就触发，
            // 不等到 BuildPages 清空 Pages 之后才发现问题。
            var needsFallback = registered == 0 || viewCount == 0 || runtimeFaults > 0;

            if (needsFallback)
            {
                Pages.Add(new PageDescriptor("⚠ 插件诊断", () => BuildDiagnosticView(registered, skipped, runtimeFaults)));
            }

            // 插件管理页：永远追加在正常插件页之后（内容按需加载，构造代价低）
            Pages.Add(new PageDescriptor("插件管理", () => new PluginManagerPage(_pluginInstaller, ReloadPlugins)));

            if (runtimeFaults > 0)
                StatusMessage = Lang.Get("PluginFaults", runtimeFaults);

            StartupTrace.Mark($"BuildPages 结束(pages={Pages.Count})");
        }

        /// <summary>
        /// 插件管理页触发 ReloadAllAsync（启用 / 禁用 / 卸载后）：
        /// 后台线程重走发现 + 初始化 + 启动，完成后 Dispatcher 重建 Pages。
        /// 故意不 await：避免阻塞 UI，也避免 ReloadAllAsync 内部 StopAsync 的 Wait() 阻塞。
        /// </summary>
        private void ReloadPlugins()
        {
            _ = Task.Run(async () =>
            {
                var result = await _pluginManager.ReloadAllAsync();
                if (!string.IsNullOrEmpty(result.FatalError))
                    Logger.Error($"[Plugin] ReloadAllAsync fatal: {result.FatalError}");
                Application.Current?.Dispatcher.InvokeAsync(BuildPages);
            });
        }

        private FrameworkElement BuildDiagnosticView(int registered, int skipped, int runtimeFaults)
        {
            var root = _pluginManager?.PluginsRoot ?? "(unknown)";

            var stack = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };

            stack.Children.Add(new TextBlock
            {
                Text = "⚠ 插件未正常加载",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 12)
            });

            stack.Children.Add(new TextBlock
            {
                Text = $"发现清单 {registered + skipped} 个 · 已注册 {registered} 个 · 跳过 {skipped} 个 · 运行时失败 {runtimeFaults} 个",
                FontSize = 13,
                Foreground = Brushes.LightGray,
                Margin = new Thickness(0, 0, 0, 16),
                TextWrapping = TextWrapping.Wrap
            });

            stack.Children.Add(new TextBlock
            {
                Text = $"扫描根目录：{root}",
                FontSize = 12,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 8),
                TextWrapping = TextWrapping.Wrap
            });

            stack.Children.Add(new TextBlock
            {
                Text = "详细错误日志在：logs/MemoryManager.txt",
                FontSize = 12,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 16)
            });

            if (_discoveryDiagnostics.Count > 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "跳过原因：",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 0, 0, 6)
                });
                foreach (var (m, reason) in _discoveryDiagnostics)
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = $"• {m?.Id ?? "?"} — {reason}",
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x43)),
                        Margin = new Thickness(8, 2, 0, 2),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
            }

            if (registered > 0 && Pages.Count > 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "（其他插件页已正常显示，此页为诊断附加信息）",
                    FontSize = 12,
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(0, 20, 0, 0)
                });
            }

            return new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }
        #endregion

        // ═══════════════════════════════════════════════════════
        // 手动操作
        // ═══════════════════════════════════════════════════════
        #region Manual Actions
        private void ManualRefresh()
        {
            StatusMessage = Lang.Get("RefreshData");
            RefreshLogStatus();
        }

        private async Task CheckForUpdateInBackground() { try { if ((DateTime.Now - _config.LastUpdateCheck).TotalDays < 1) return; var info = await _updateService.CheckForUpdateAsync(); _config.LastUpdateCheck = DateTime.Now; _config.Save(); if (info?.HasUpdate == true) { await Application.Current.Dispatcher.InvokeAsync(async () => { if (MessageBox.Show(Lang.Get("UpdateAvailable", info.Version), Lang.Get("UpdateTitle"), MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes) { try { StatusMessage = Lang.Get("Downloading"); var p = await _updateService.DownloadUpdateAsync(info.DownloadUrl); MessageBox.Show(Lang.Get("DownloadCompleteMessage", p), Lang.Get("UpdateTitle"), MessageBoxButton.OK, MessageBoxImage.Information); } catch (Exception ex) { MessageBox.Show(Lang.Get("DownloadFailed", ex.Message)); } } }); } } catch { } }

        private async void ExecuteCleanAll()
        {
            if (_isCleaning) return;
            IsCleaning = true;
            CleanButtonText = Lang.Get("Cleaning");
            StatusMessage = Lang.Get("Cleaning");
            try
            {
                var mt = Task.Run(() => _cleanerService.CleanAll());
                var gt = Task.Run(() => _garbageCleaner.CleanAll());
                await Task.WhenAll(mt, gt);
                StatusMessage = Lang.Get("CleanComplete",
                    mt.Result.EstimatedFreedFormatted,
                    mt.Result.ProcessesCleaned,
                    gt.Result.FreedBytesFormatted,
                    IsAdmin ? Lang.Get("SystemCacheCleaned") : Lang.Get("AdminModeMore"));
            }
            catch (Exception ex) { StatusMessage = Lang.Get("CleanFailed", ex.Message); }
            finally { IsCleaning = false; CleanButtonText = Lang.Get("OneClickClean"); TrimWorkingSetNow(); }
        }

        /// <summary>
        /// 自动触发的优化只做内存整理，不扫垃圾文件：
        /// 自动清理若每轮都递归删除临时目录/浏览器缓存，机械盘上会造成持续 IO 卡顿。
        /// </summary>
        private async Task ExecuteAutoOptimize(uint memoryLoad)
        {
            if (_isCleaning) return;
            IsCleaning = true;
            CleanButtonText = Lang.Get("Cleaning");
            StatusMessage = Lang.Get("AutoCleanTriggered", memoryLoad, _autoCleanThreshold);
            try
            {
                var r = await Task.Run(() => _cleanerService.CleanAll());
                StatusMessage = Lang.Get("AutoOptimizeComplete", r.EstimatedFreedFormatted, r.ProcessesCleaned);
                Logger.Info($"[AutoOptimize] load={memoryLoad}%, threshold={r.UsedThresholdBytes / (1024 * 1024)}MB, trimmed={r.ProcessesCleaned}, skipped={r.ProcessesSkipped}, failed={r.ProcessesFailed}, deepClean={r.DeepCleanPerformed}, freed={r.EstimatedFreedFormatted}");
            }
            catch (Exception ex) { StatusMessage = Lang.Get("CleanFailed", ex.Message); }
            finally { IsCleaning = false; CleanButtonText = Lang.Get("OneClickClean"); TrimWorkingSetNow(); }
        }

        /// <summary>
        /// 立即回收本程序的工作集：首帧稳定后、最小化到托盘时、每次优化完成后调用，
        /// 让常驻工作集尽快回到低位，而不是等 60 秒的自瘦身定时器。
        /// </summary>
        public void TrimWorkingSetNow() => _cleanerService?.TrimSelf();

        private async void ExecuteCleanGarbage()
        {
            if (_isCleaning) return;
            IsCleaning = true;
            StatusMessage = Lang.Get("GarbageCleaning");
            try
            {
                var r = await Task.Run(() => _garbageCleaner.CleanAll());
                StatusMessage = Lang.Get("GarbageCleanComplete", r.FreedBytesFormatted, r.FilesCleaned, string.Join(", ", r.Categories));
            }
            catch (Exception ex) { StatusMessage = Lang.Get("GarbageCleanFailed", ex.Message); }
            finally { IsCleaning = false; }
        }

        private void ExecuteCleanProcess(object p)
        {
            if (p is ProcessMemoryInfo proc)
            {
                var ok = _cleanerService.CleanProcess(proc.ProcessId, proc.ProcessName);
                StatusMessage = ok ? Lang.Get("ProcessCleaned", proc.ProcessName) : Lang.Get("ProcessCleanFailed", proc.ProcessName);
            }
        }
        #endregion

        // ═══════════════════════════════════════════════════════
        // UI 辅助文本 + 多语言
        // ═══════════════════════════════════════════════════════
        private void RefreshAllText()
        {
            CleanButtonText = Lang.Get("OneClickClean");
            StatusMessage = IsAdmin ? Lang.Get("AdminMode") : Lang.Get("NormalMode");
            OnPropertyChanged(nameof(WindowTitle)); OnPropertyChanged(nameof(MemoryUsageText));
            OnPropertyChanged(nameof(GameDetectedText));
            OnPropertyChanged(nameof(TotalMemoryText)); OnPropertyChanged(nameof(AvailableMemoryText));
            OnPropertyChanged(nameof(OptimizeSectionText));
            OnPropertyChanged(nameof(AutoCleanText)); OnPropertyChanged(nameof(ThresholdText));
            OnPropertyChanged(nameof(AutoStartText)); OnPropertyChanged(nameof(ProcessListText));
            OnPropertyChanged(nameof(ProcessNameHeader)); OnPropertyChanged(nameof(WorkingSetHeader));
            OnPropertyChanged(nameof(PrivateMemoryHeader)); OnPropertyChanged(nameof(CleanHeader));
            OnPropertyChanged(nameof(PermissionStatusText)); OnPropertyChanged(nameof(LanguageText));
            OnPropertyChanged(nameof(CleanGarbageText)); OnPropertyChanged(nameof(RefreshText));
        }

        public string MemoryUsageText => Lang.Get("MemoryUsage");
        public string TotalMemoryText => Lang.Get("TotalMemory");
        public string AvailableMemoryText => Lang.Get("AvailableMemory");
        public string OptimizeSectionText => Lang.Get("OptimizeSection");
        public string AutoCleanText => Lang.Get("AutoClean");
        public string ThresholdText => Lang.Get("AutoCleanThreshold");
        public string AutoStartText => Lang.Get("StartWithWindows");
        public string CleanGarbageText => Lang.Get("CleanGarbage");
        public string RefreshText => Lang.Get("RefreshData");
        public string ProcessListText => Lang.Get("ProcessList");
        public string ProcessNameHeader => Lang.Get("ProcessName");
        public string WorkingSetHeader => Lang.Get("WorkingSet");
        public string PrivateMemoryHeader => Lang.Get("PrivateMemory");
        public string CleanHeader => Lang.Get("Clean");
        public string PermissionStatusText => Lang.Get("PermissionStatus");
        public string LanguageText => Lang.Get("Language");

        private void RequestConfigSave()
        {
            _configSaveTimer.Stop();
            _configSaveTimer.Start();
        }

        protected void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _configSaveTimer?.Stop();
            _config.Save();
            _pluginManager?.Bus.Unsubscribe(BusTopics.SystemMemorySampled, _memListener);
            _pluginManager?.Bus.Unsubscribe(BusTopics.ProcessListUpdated, _procListener);
            _ = _pluginManager?.StopAllAsync();
            _pluginManager?.DisposeAll();
            _cleanerService?.Dispose();
        }
    }
}
