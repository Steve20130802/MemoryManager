using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MemoryManager.NativeApi;
using MemoryManager.Services;

namespace MemoryManager.Views
{
    public partial class MainWindow : Window
    {
        private NativeTrayIcon _trayIcon;
        private bool _isClosing;
        private readonly bool _silent;
        private bool _trayHintShown;

        public MainWindow(bool silent = false)
        {
            _silent = silent;
            InitializeComponent();
            FitToWorkArea();
            Services.StartupTrace.Mark("MainWindow.InitializeComponent");
            if (_silent) { Hide(); WindowState = WindowState.Minimized; SetUiVisible(false); }
            // 托盘图标要加载 Shell 组件（约 60ms），不放在首帧关键路径上：
            // 正常启动时等首帧渲染完再建；静默启动没有 ContentRendered，必须立即建。
            if (_silent)
            {
                InitializeTrayIcon();
                Services.StartupTrace.Mark("托盘图标创建(silent)");
                // 静默启动没有可见窗口，起来后立刻把自身工作集压回去
                TrimSelfSoon(500);
            }
            else
            {
                ContentRendered += (_, _) =>
                {
                    Services.StartupTrace.Mark("首个窗口渲染完成(ContentRendered)");
                    InitializeTrayIcon();
                    Services.StartupTrace.Mark("托盘图标创建(延迟)");
                    // 首帧后还有动画/布局余量，等 1.2 秒再瘦身，避免回收后又立刻缺页
                    TrimSelfSoon(1200);
                };
            }
            // 把 TrayIcon.ShowBalloon 注册到通知桥，插件体系就能发托盘通知了
            Plugins.NotificationBridge.Register((title, text) => _trayIcon?.ShowBalloon(title, text));
            // 插件激活 UI 时统一走这里，插件不持有窗口引用
            Plugins.PluginUiBridge.Register(() => Dispatcher.BeginInvoke(new Action(ShowWindow)));
            SourceInitialized += MainWindow_SourceInitialized;
        }

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;

            // 1. 启用非客户区渲染策略（开启系统阴影）
            int ncRenderingPolicy = NativeMethods.DWMNCRP_ENABLED;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_NCRENDERING_POLICY, ref ncRenderingPolicy, Marshal.SizeOf(ncRenderingPolicy));

            // 2. 扩展 frame 到整个客户区（MARGINS.All = -1 四边）
            var margins = NativeMethods.MARGINS.All;
            NativeMethods.DwmExtendFrameIntoClientArea(hwnd, ref margins);

            // 3. 请求圆角（Win11 生效，Win10 忽略）
            int cornerPreference = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, Marshal.SizeOf(cornerPreference));

            // 4. Win11 22526+ Acrylic 原生半透明（GPU 合成，零 CPU 开销，比手写液态玻璃快 100×）
            //    DWM_SYSTEMBACKDROP_TYPE: 0=Disabled, 1=Mica, 2=Acrylic, 3=Tabbed, 4=MicaAlt
            if (IsWin11SystemBackdropSupported())
            {
                int backdrop = NativeMethods.DWM_SYSTEMBACKDROP_TYPE_ACRYLIC; // = 2
                var hr = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_SYSTEMBACKDROP, ref backdrop, Marshal.SizeOf(backdrop));
                System.Diagnostics.Debug.WriteLine($"DWMWA_SYSTEMBACKDROP(Acrylic) hr=0x{hr:X8}");
            }
        }

        /// <summary>
        /// 检测当前系统是否支持 DWMWA_SYSTEMBACKDROP（Win11 build 22526+）。
        /// Win10 没有这个 API，调用会返回 ERROR_INVALID_PARAMETER —— 但我们主动检测避免无谓调用。
        /// </summary>
        private static bool IsWin11SystemBackdropSupported()
        {
            try
            {
                var os = Environment.OSVersion;
                // Windows 11 是 Build 22000+，但 DWMWA_SYSTEMBACKDROP 需要 22526+
                return os.Version.Major >= 10 && os.Version.Build >= 22526;
            }
            catch { return false; }
        }

        private void InitializeTrayIcon()
        {
            _trayIcon = new NativeTrayIcon();
            _trayIcon.DoubleClick += (s, e) => ShowWindow();
            _trayIcon.Click += (s, e) => ShowWindow();
            _trayIcon.RightClick += (s, e) => ShowTrayMenu();
            _trayIcon.Add(Lang.Get("AppTitle"));
        }

        private void ShowWindow()
        {
            SetUiVisible(true);
            Show();
            WindowState = WindowState.Normal;
            Activate();
            SetForegroundWindow(new WindowInteropHelper(this).Handle);
        }

        /// <summary>把窗口可见状态同步给 ViewModel：隐藏时停更进程表和历史曲线，降低常驻开销</summary>
        private void SetUiVisible(bool visible)
        {
            if (DataContext is ViewModels.MainViewModel vm)
                vm.IsWindowVisible = visible;
        }

        /// <summary>按当前 DPI 与工作区约束窗口初始尺寸，避免高 DPI 下超屏</summary>
        private void FitToWorkArea()
        {
            var wa = SystemParameters.WorkArea;
            double scale = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
                scale = source.CompositionTarget.TransformToDevice.M11;
            else
            {
                try { scale = GetDpiForSystem() / 96.0; }
                catch { scale = 1.0; }
            }
            var w = Math.Min(Math.Max(Width, MinWidth), (wa.Width - 24) / scale);
            var h = Math.Min(Math.Max(Height, MinHeight), (wa.Height - 24) / scale);
            Width = w; Height = h;
            Left = wa.Left / scale + (wa.Width / scale - w) / 2;
            Top = wa.Top / scale + (wa.Height / scale - h) / 2;
        }

        /// <summary>立即回收本程序工作集（窗口隐藏、优化完成后调用）</summary>
        private void TrimSelfNow()
        {
            if (DataContext is ViewModels.MainViewModel vm)
                vm.TrimWorkingSetNow();
        }

        /// <summary>延迟回收：首帧刚渲染完还有后续布局，立刻瘦身会引起一次缺页抖动</summary>
        private void TrimSelfSoon(int delayMs)
        {
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs) };
            timer.Tick += (_, _) => { timer.Stop(); TrimSelfNow(); };
            timer.Start();
        }

        #region 无边框窗口交互

        private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ClickCount == 1)
                DragMove();
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            MinimizeToTray();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            // 点击窗口关闭按钮 → 最小化到系统托盘后台运行，永远不直接退出。
            // 真正的"退出"只在托盘菜单"退出"项里触发（那里设 _isClosing=true 再 Close()）。
            MinimizeToTray();
        }

        private void MinimizeToTray()
        {
            SetUiVisible(false);
            Hide();
            TrimSelfNow();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _trayIcon?.ShowBalloon(Lang.Get("AppTitle"), Lang.Get("MinimizedToTray"));
            }
        }

        #endregion

        private void ShowTrayMenu()
        {
            NativeTrayIcon.GetCursorPosition(out double cx, out double cy);
            // GetCursorPos 返回物理像素，先钳制到工作区再转 DIP，避免高 DPI 下菜单偏移
            var workArea = SystemParameters.WorkArea;
            cx = Math.Max(workArea.Left + 4, Math.Min(cx, workArea.Right - 172));
            cy = Math.Max(workArea.Top + 4, Math.Min(cy, workArea.Bottom - 180));
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
            {
                var point = source.CompositionTarget.TransformFromDevice.Transform(new Point(cx, cy));
                cx = point.X; cy = point.Y;
            }

            var menu = new Window
            {
                Width = 160, Height = 1,
                WindowStyle = WindowStyle.None,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x12, 0x12, 0x12, 0x1A)),
                ShowInTaskbar = false,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = cx, Top = cy
            };

            var border = new System.Windows.Controls.Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(0, 6, 0, 6),
                BorderThickness = new Thickness(1),
            };
            border.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xF0, 0x13, 0x13, 0x26));
            border.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

            var stack = new System.Windows.Controls.StackPanel();

            void AddItem(string text, Action action)
            {
                var btn = new System.Windows.Controls.Button
                {
                    Content = text,
                    Background = System.Windows.Media.Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(20, 10, 20, 10),
                    HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                btn.MouseEnter += (_, _) => btn.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF));
                btn.MouseLeave += (_, _) => btn.Background = System.Windows.Media.Brushes.Transparent;
                btn.Click += (_, _) => { menu.Close(); action(); };
                stack.Children.Add(btn);
            }

            AddItem(Lang.Get("TrayShow"), ShowWindow);
            AddItem(Lang.Get("TrayClean"), () => { ShowWindow(); if (DataContext is ViewModels.MainViewModel vm) vm.CleanAllCommand.Execute(null); });
            AddItem(Lang.Get("TrayGarbage"), () => { ShowWindow(); if (DataContext is ViewModels.MainViewModel vm) vm.CleanGarbageCommand.Execute(null); });

            var sep = new System.Windows.Controls.Border { Height = 1, Margin = new Thickness(10, 4, 10, 4), Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF)) };
            stack.Children.Add(sep);

            AddItem(Lang.Get("TrayExit"), () => { _isClosing = true; Close(); });

            border.Child = stack;
            menu.Content = border;
            menu.SizeToContent = SizeToContent.WidthAndHeight;
            menu.SourceInitialized += (_, _) =>
            {
                var h = new WindowInteropHelper(menu).Handle;
                int nc = NativeMethods.DWMNCRP_ENABLED;
                NativeMethods.DwmSetWindowAttribute(h, NativeMethods.DWMWA_NCRENDERING_POLICY, ref nc, Marshal.SizeOf(nc));
                var margins = NativeMethods.MARGINS.All;
                NativeMethods.DwmExtendFrameIntoClientArea(h, ref margins);
                int corner = NativeMethods.DWMWCP_ROUND;
                NativeMethods.DwmSetWindowAttribute(h, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, Marshal.SizeOf(corner));
            };

            menu.Deactivated += (_, _) =>
            {
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                timer.Tick += (_, _) => { timer.Stop(); menu.Close(); };
                timer.Start();
            };

            menu.Show();
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            // 最小化时只停更 UI，不再隐藏窗口/弹气泡（Win+D 也会触发该事件，曾导致托盘隐藏+气泡轰炸）
            SetUiVisible(WindowState != WindowState.Minimized);
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosing)
            {
                e.Cancel = true;
                MinimizeToTray();
            }
            else
            {
                _trayIcon?.Dispose();
                if (DataContext is IDisposable disposable) disposable.Dispose();
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();
    }
}
