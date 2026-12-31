# MemoryManager

轻量级 Windows 内存管理工具，基于 .NET 9 + WPF，采用插件化架构，内置内存概览、游戏模式、开发模式、日志分析四大功能插件，支持深度的系统级内存清理（PCL 同款）。

## 下载

最新版本 **v2.1.0** 请到 [GitHub Releases](https://github.com/Steve20130802/MemoryManager/releases) 下载 `MemoryManager-v2.1.0-win-x64.zip`，解压后直接运行 `MemoryManager.exe`（自包含，无需安装 .NET 运行时）。

## 主要功能

### 🧩 插件化架构
- 插件通过 `IPlugin` 契约（`Contracts/` 项目）加载，内置 4 个插件：
  - **monitor.builtin** — 内存概览：系统/进程内存监控与单进程清理
  - **mode.game.builtin** — 游戏模式：游戏进程识别与自动内存优化
  - **mode.dev.builtin** — 开发模式：关键字过滤、峰值重置、开发进程管理
  - **loganalysis.builtin** — 日志分析：内存峰值/平均负载统计
- 支持用户级插件目录 `%LOCALAPPDATA%\MemoryManager\Plugins`，插件管理页可直接安装/启用/禁用/卸载插件包。

### 🧹 深度内存清理
- **基础清理**：`EmptyWorkingSet` 压缩全部进程工作集（无需管理员）。
- **深度清理（管理员）**：启用 `SeIncreaseQuotaPrivilege` / `SeProfileSingleProcessPrivilege` 后通过 `NtSetSystemInformation` 依次执行：
  1. `MemoryEmptyWorkingSets` — 清空全部工作集
  2. `MemoryFlushModifiedList` — 刷出修改页列表
  3. `MemoryPurgeStandbyList` — 清除备用内存列表（PCL 同款）
- **高压自动降级**：物理内存占用 ≥ 75% 时自动整理（阈值 300MB → 150MB），静默常驻私有内存约 50MB。

### 🎨 界面与体验
- 四功能页 + 插件管理页，Win11 Acrylic 液态玻璃风格（Indigo 主题）
- 专属应用图标（indigo→violet 渐变内存芯片），exe / 窗口 / 托盘视觉统一
- 系统托盘常驻：单击/双击恢复窗口，关闭/最小化到托盘，右键菜单快捷清理
- 中英双语即时切换，界面语言自动保存
- PerMonitorV2 高 DPI 感知，窗口自动适配工作区，不再超出屏幕
- 启动时后台检查 GitHub Releases 更新（每天最多一次）
- `--selftest` 命令行自检：插件发现/初始化/启动全链路诊断

## 构建与发布

```bash
# 构建
dotnet build -c Release

# 轻量化单文件发布（win-x64，约 57MB）
dotnet publish -p:PublishProfile=WinX64Light
```

发布产物位于 `publish/win-x64-light/`：单文件 `MemoryManager.exe` + `Plugins/` 内置插件目录。

## 权限模型

| 功能 | 权限要求 |
|------|---------|
| 系统内存状态查询 | 无需管理员 |
| 进程列表枚举 | 无需管理员 |
| 进程工作集清理 (EmptyWorkingSet) | 无需管理员 |
| 备用内存列表清理 (PurgeStandbyList) | 需管理员 |
| 修改页列表刷出 (FlushModifiedList) | 需管理员 |

## 技术栈

- **语言**：C#（.NET 9.0，无第三方 NuGet 依赖）
- **UI**：WPF（MVVM）
- **底层调用**：P/Invoke（kernel32 / psapi / ntdll / advapi32 / user32）
- **托盘图标**：纯 Win32 API（Shell_NotifyIcon + CreateDIBSection）
- **配置**：System.Text.Json
- **部署**：自包含单文件 exe（启用压缩）

## 文件结构

```
MemoryManager/
├── Contracts/                    # 插件契约（IPlugin / PluginManifest / PluginDiscoverer）
├── Plugins/                      # 内置插件目录（4 个 *.builtin，plugin.json 清单）
├── NativeApi/NativeMethods.cs    # P/Invoke 声明 + 权限提升封装
├── Models/                       # ProcessMemoryInfo / SystemMemoryInfo / AppConfig
├── Services/                     # 清理/监控/垃圾清理/白名单/自启/更新/多语言/日志
├── ViewModels/MainViewModel.cs   # 主视图模型
├── Views/                        # MainWindow + Pages/（5 个页面）+ Themes/IndigoTheme
├── Converters/ Helpers/          # 值转换器与绑定代理
├── NativeTrayIcon.cs             # Win32 托盘图标
├── app.ico                       # 应用图标
└── Properties/PublishProfiles/WinX64Light.pubxml   # 轻量化发布配置
```

## 已知限制

- 无权限访问的系统进程（如 csrss.exe）自动跳过，内存信息无法获取
- 深度清理需以管理员身份运行，否则自动降级为基础清理模式
- `EmptyWorkingSet` 释放的内存可能被系统重新分配，释放量为估算值
- 单文件 exe 体积约 57MB（WPF 不支持 .NET trimming）
- 未签名 exe 使用敏感 API 可能被 Windows Defender / 杀毒软件误报

## 免责声明

本工具通过 Windows 原生 API 管理系统内存，清理内存不必然提升系统性能。使用进阶清理功能（NtSetSystemInformation 等敏感 API）时，未被签名的 exe 可能被 Windows Defender 或杀毒软件误报，请自行判断并添加白名单。使用本工具产生的一切后果由用户自行承担。
