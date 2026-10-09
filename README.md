### 多语言支持
- 中文（zh-CN）
- 英文（en-US）
- 界面切换语言后即时生效
- 语言选择自动保存到配置文件

### 自动更新
- 启动时后台检查 GitHub Releases 最新版本
- 每天最多检查一次，避免频繁请求
- 发现新版本时弹窗提示，支持一键下载
- 下载完成后提示手动安装

### 更新公告
- 首次运行显示欢迎公告（功能介绍）
- 版本更新后显示更新公告（本次更新内容）
- 通过 `LastVersion` 字段追踪版本变化

---

## 技术特性

### 权限模型
| 功能 | 权限要求 |
|------|---------|
| 系统内存状态查询 | 无需管理员 |
| 进程列表枚举 | 无需管理员 |
| 进程工作集清理 (EmptyWorkingSet) | 无需管理员 |
| 系统文件缓存清理 | 需管理员 |
| 备用内存列表清理 (Standby List) | 需管理员 |

### 技术栈
- **语言**: C# (.NET 9.0)
- **UI 框架**: WPF (MVVM 架构)
- **底层调用**: P/Invoke (kernel32.dll / psapi.dll / ntdll.dll)
- **托盘图标**: 纯 Win32 API (Shell_NotifyIcon + CreateDIBSection)
- **日志**: NLog 6.2.1
- **配置**: System.Text.Json
- **部署**: 自包含单文件 exe

### 性能指标
| 指标 | 目标值 |
|------|--------|
| 常驻内存 | < 50MB |
| 空闲 CPU | < 1% |
| 清理 CPU 峰值 | < 20% |
| 进程枚举耗时 | < 500ms |

---

## 已知限制

- 无权限访问的系统进程（如 csrss.exe）无法获取内存信息，自动跳过
- 进阶清理功能需要以管理员身份运行，否则自动降级为基础清理模式
- 不同 Windows 版本的 Native API 行为可能存在微小差异
- EmptyWorkingSet 释放的内存可能被系统重新分配，实际释放量为估算值
- 自包含 exe 体积约 60MB（WPF 不支持 .NET trimming）
- 托盘图标在部分高 DPI 环境下可能显示异常

---

## 文件结构

```
MemoryManager/
├── NativeApi/
│   └── NativeMethods.cs          # P/Invoke 声明
├── Models/
│   ├── ProcessMemoryInfo.cs      # 进程内存模型
│   ├── SystemMemoryInfo.cs       # 系统内存模型
│   └── AppConfig.cs              # 配置模型
├── Services/
│   ├── MemoryMonitorService.cs   # 内存监控
│   ├── MemoryCleanerService.cs   # 内存清理
│   ├── GarbageCleanerService.cs  # 垃圾清理
│   ├── ProcessWhitelist.cs       # 进程白名单
│   ├── StartupService.cs         # 开机自启
│   ├── UpdateService.cs          # 自动更新
│   ├── Lang.cs                   # 多语言
│   └── Logger.cs                 # 日志
├── ViewModels/
│   └── MainViewModel.cs          # 主视图模型
├── Views/
│   ├── MainWindow.xaml           # 主窗口界面
│   ├── MainWindow.xaml.cs        # 窗口逻辑
│   ├── UpdateAnnouncementWindow.xaml    # 公告窗口
│   └── UpdateAnnouncementWindow.xaml.cs # 公告逻辑
├── Converters/
│   └── BoolToColorConverter.cs   # 值转换器
├── Helpers/
│   └── BindingProxy.cs           # 绑定代理
├── NativeTrayIcon.cs             # Win32 托盘图标
├── App.xaml / App.xaml.cs        # 应用入口
├── MemoryManager.csproj          # 项目文件
└── app.manifest                  # 应用清单
```

---

## 免责声明

本工具通过 Windows 原生 API 管理系统内存，清理内存不必然提升系统性能。使用进阶清理功能（NtSetSystemInformation 等敏感 API）时，未被签名的 exe 可能被 Windows Defender 或杀毒软件误报，请自行判断并添加白名单。使用本工具产生的一切后果由用户自行承担。

### Multilingual Support
- Chinese (zh-CN)
- English (en-US)
- Takes effect immediately upon switching the interface language
- Language selection is automatically saved to the configuration file

### Automatic Updates
- Checks for the latest version on GitHub Releases in the background at startup
- Checks at most once per day to avoid frequent requests
- Displays a pop-up notification when a new version is found, supporting one-click download
- Prompts for manual installation after the download is complete

### Update Announcements
- Displays a welcome announcement (feature introduction) on the first run
- Displays an update announcement (details of the current update) after a version upgrade
- Tracks version changes via the `LastVersion` field

---

## Technical Features

### Permission Model
| Feature | Permission Requirement |
|------|---------|
| System memory status query | No admin required |
| Process list enumeration | No admin required |
| Process working set cleaning (EmptyWorkingSet) | No admin required |
| System file cache cleaning | Requires admin |
| Standby list cleaning | Requires admin |

### Tech Stack
- **Language**: C# (.NET 9.0)
- **UI Framework**: WPF (MVVM architecture)
- **Low-level Calls**: P/Invoke (kernel32.dll / psapi.dll / ntdll.dll)
- **Tray Icon**: Pure Win32 API (Shell_NotifyIcon + CreateDIBSection)
- **Logging**: NLog 6.2.1
- **Configuration**: System.Text.Json
- **Deployment**: Self-contained single-file exe

### Performance Metrics
| Metric | Target Value |
|------|--------|
| Resident Memory | < 50MB |
| Idle CPU | < 1% |
| Cleaning CPU Peak | < 20% |
| Process Enumeration Time | < 500ms |

---

## Known Limitations

- Memory information for system processes inaccessible without permissions (e.g., csrss.exe) is automatically skipped.
- Advanced cleaning features require running as administrator; otherwise, it automatically falls back to basic cleaning mode.
- Native API behavior may have minor differences across different Windows versions.
- Memory released by EmptyWorkingSet may be reallocated by the system, so the actual released amount is an estimate.
- The self-contained exe size is approximately 60MB (WPF does not support .NET trimming).
- The tray icon may display abnormally in some high-DPI environments.

---

## File Structure

```
MemoryManager/
├── NativeApi/
│   └── NativeMethods.cs          # P/Invoke declarations
├── Models/
│   ├── ProcessMemoryInfo.cs      # Process memory model
│   ├── SystemMemoryInfo.cs       # System memory model
│   └── AppConfig.cs              # Configuration model
├── Services/
│   ├── MemoryMonitorService.cs   # Memory monitoring
│   ├── MemoryCleanerService.cs   # Memory cleaning
│   ├── GarbageCleanerService.cs  # Garbage cleaning
│   ├── ProcessWhitelist.cs       # Process whitelist
│   ├── StartupService.cs         # Startup on boot
│   ├── UpdateService.cs          # Automatic updates
│   ├── Lang.cs                   # Multilingual support
│   └── Logger.cs                 # Logging
├── ViewModels/
│   └── MainViewModel.cs          # Main view model
├── Views/
│   ├── MainWindow.xaml           # Main window UI
│   ├── MainWindow.xaml.cs        # Window logic
│   ├── UpdateAnnouncementWindow.xaml    # Announcement window
│   └── UpdateAnnouncementWindow.xaml.cs # Announcement logic
├── Converters/
│   └── BoolToColorConverter.cs   # Value converter
├── Helpers/
│   └── BindingProxy.cs           # Binding proxy
├── NativeTrayIcon.cs             # Win32 tray icon
├── App.xaml / App.xaml.cs        # Application entry point
├── MemoryManager.csproj          # Project file
└── app.manifest                  # Application manifest
```

---

## Disclaimer

This tool manages system memory via Windows native APIs. Cleaning memory does not necessarily improve system performance. When using advanced cleaning features (sensitive APIs such as NtSetSystemInformation), unsigned executables may be flagged by Windows Defender or antivirus software; please use your own judgment and add them to the whitelist if necessary. All consequences arising from the use of this tool are borne by the user.
