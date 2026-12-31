using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MemoryManager.Contracts;
using MemoryManager.Plugins;

namespace MemoryManager.Views.Pages
{
    /// <summary>插件管理页：列出所有插件状态，支持安装/启用/禁用/卸载。任何失败都在页面底部红字显示，不只写日志。</summary>
    public partial class PluginManagerPage : Page
    {
        private readonly PluginInstaller _installer;
        private readonly Action _onRequestReload;

        public PluginManagerPage(PluginInstaller installer, Action onRequestReload)
        {
            InitializeComponent();
            _installer = installer;
            _onRequestReload = onRequestReload;
            // 目录扫描 + 反射放到 Loaded 后的后台线程，避免打开 Tab 时卡 UI
            Loaded += async (_, _) => await RefreshListAsync();
        }

        /// <summary>刷新插件列表：目录扫描与反射在后台线程执行，结果回 UI 线程绑定</summary>
        private async System.Threading.Tasks.Task RefreshListAsync()
        {
            try
            {
                var items = await System.Threading.Tasks.Task.Run(() => _installer.List().ToList());
                PluginGrid.ItemsSource = items.Select(BuildRow).ToList();
                HeaderText.Text = $"共 {items.Count} 个插件";
                ErrorText.Text = "";
                ErrorText.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                ShowError($"刷新失败: {ex.Message}");
            }
        }

        private RowViewModel BuildRow(PluginInstaller.PluginItem item)
        {
            return new RowViewModel
            {
                Id = item.Id,
                Name = item.Name,
                Version = item.Version,
                SourceText = item.Source == PluginInstaller.PluginSource.Builtin ? "内置" : "已安装",
                InstallPath = item.InstallPath,
                StatusText = item.BrokenReason != null
                    ? $"⚠ 损坏: {item.BrokenReason}"
                    : item.IsEnabled
                        ? item.RuntimeState == PluginState.Running ? "✅ 运行中"
                          : item.RuntimeState == PluginState.Initialized ? "✓ 已初始化"
                          : "✓ 已启用"
                        : "⏸ 已禁用"
            };
        }

        private void ShowError(string msg)
        {
            ErrorText.Text = msg;
            ErrorText.Visibility = Visibility.Visible;
        }

        private async void OnRefresh(object sender, RoutedEventArgs e) => await RefreshListAsync();

        private async void OnInstallPackage(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog
                {
                    Filter = "MemoryManager 插件包|*.mmplug|Zip 文件|*.zip|所有文件|*.*",
                    Title = "选择插件包 (.mmplug)"
                };
                if (dlg.ShowDialog() != true) return;

                var result = _installer.Install(dlg.FileName);
                if (result.Success)
                {
                    _onRequestReload?.Invoke();
                    ShowError($"✅ 安装成功: {result.PluginId}");
                }
                else ShowError($"❌ 安装失败: {result.Error}");
                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                ShowError($"❌ 操作失败: {ex.Message}");
            }
        }

        private async void OnEnableRow(object sender, RoutedEventArgs e)
        {
            try
            {
                var id = (string)((Button)sender).Tag;
                var res = _installer.Enable(id);
                if (res.Success) { ShowError($"✅ {id} 已启用"); _onRequestReload?.Invoke(); }
                else ShowError($"❌ {id} 启用失败: {res.Error}");
                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                ShowError($"❌ 操作失败: {ex.Message}");
            }
        }

        private async void OnDisableRow(object sender, RoutedEventArgs e)
        {
            try
            {
                var id = (string)((Button)sender).Tag;
                var res = _installer.Disable(id);
                if (res.Success) { ShowError($"⏸ {id} 已禁用"); _onRequestReload?.Invoke(); }
                else ShowError($"❌ {id} 禁用失败: {res.Error}");
                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                ShowError($"❌ 操作失败: {ex.Message}");
            }
        }

        private async void OnUninstallRow(object sender, RoutedEventArgs e)
        {
            try
            {
                var id = (string)((Button)sender).Tag;
                var confirm = MessageBox.Show($"确定卸载插件 \"{id}\"？此操作会删除 {id} 整个目录。",
                    "确认卸载", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes) return;

                var res = _installer.Uninstall(id);
                if (res.Success) { ShowError($"🗑 {id} 已卸载"); _onRequestReload?.Invoke(); }
                else ShowError($"❌ {id} 卸载失败: {res.Error}");
                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                ShowError($"❌ 操作失败: {ex.Message}");
            }
        }

        /// <summary>DataGrid 行 ViewModel</summary>
        public class RowViewModel
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Version { get; set; }
            public string SourceText { get; set; }
            public string StatusText { get; set; }
            public string InstallPath { get; set; }
        }
    }
}
