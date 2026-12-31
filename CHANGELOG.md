
# MemoryManager 更新日志

## 🚀 v2.1.0（2026-12-31）

**平台**: Windows 10/11 x64　**运行时**: .NET 9.0 自包含（无需安装运行时）
**下载**: GitHub Releases 附带 `MemoryManager-v2.1.0-win-x64.zip`

### 应用图标与品牌视觉
- 新增应用图标（indigo→violet 渐变 + 内存芯片），exe 文件 / 窗口 / 任务栏统一展示
- 托盘图标升级为圆角渐变（与主图标同色系），替换旧纯蓝方块

### UI 打磨（19 项修复）
- 高 DPI：PerMonitorV2 感知 + 窗口自动适配工作区，不再超出屏幕
- 修复内存进度条恒为 0（转换器类型不匹配）
- 修复游戏 / 开发 / 日志页开关状态显示为颜色代码
- 托盘菜单、气泡、状态栏文本接入中英双语
- 关闭 / 最小化按钮改为最小化到托盘；Win+D 不再误触托盘隐藏 + 气泡轰炸
- 托盘菜单高 DPI 光标偏移修复；单击托盘即可恢复窗口
- 进程列表刷新不再丢失选中与滚动；新增「单进程清理」按钮
- 插件管理页 4 个异步操作补全异常捕获
- 移除公告窗口死代码

### 深度内存清理（PCL 同款）
- 管理员模式：启用 SeIncreaseQuotaPrivilege / SeProfileSingleProcessPrivilege 后依次执行 MemoryEmptyWorkingSets → MemoryFlushModifiedList → MemoryPurgeStandbyList
- 高压自动降级：内存 ≥75% 时整理阈值 300MB→150MB，静默常驻约 50MB

### 轻量化与发布
- 单文件压缩发布：约 57MB（含 4 个内置插件目录）
- 更新检查增加 assets 边界保护；新增 `--selftest` 插件自检

---

## v2.0.0（2026-10-25）

## 🔌 插件化架构（v2.0 核心）

### 插件系统
- **插件契约层**：新增 `IMemoryManagerPlugin`（生命周期 + 状态 + 配置）与 `IPluginHost`（宿主注入接口），所有功能模块从此按插件契约开发
- **进程内 Pub/Sub**：`MemoryDataBus` 实现强类型消息总线，Monitor → GameMode/DevMode/UI/LogAnalysis 解耦协作，单个插件异常不影响其他插件
- **生命周期编排**：`PluginManager` 负责 Register → Init → StartAll → StopAll，统一异常隔离
- **4 个内置插件**：MonitorPlugin（系统采样）、GameModePlugin（游戏检测）、DevModePlugin（开发进程跟踪）、LogAnalysisPlugin（CSV 持久化）

### 界面：单页 → 四 Tab
- **TabControl 玻璃导航栏**：内存概览 / 游戏模式 / 开发模式 / 日志分析
- **每个 Tab 独立滚动**，内容自适应无重叠

### Tab UI 完整化（2026-10-25 补完）
- **游戏模式 Tab**：实时显示检测到的游戏进程名、游戏时长、状态色（绿色/灰色）；**游戏进程关键字可编辑**（逗号/换行分隔），保存到 config.json → Plugins → mode.game.builtin → Keywords
- **开发模式 Tab**：实时显示峰值内存%、峰值进程名、活动开发状态；**峰值告警历史（最近 20 条）** 带时间线 + 重置按钮；**开发工具关键字可编辑**
- **日志分析 Tab**：CSV 实时状态卡（样本数/文件大小）；**历史统计查询**（1h/6h/24h/7d/30d 时间范围选择 + 异步 QueryStats）；Top 5 高峰时段列表；峰值/均值/样本数三卡

### Win11 原生透明效果（2026-10-25 新增）
- **DWMWA_SYSTEMBACKDROP = ACRYLIC**：Win11 22526+ 系统级 Acrylic 毛玻璃（GPU 合成，零 CPU 开销），比 v1.4.0 手写液态玻璃快 100×
- **半透明渐变背景配合**：Window.Background=Transparent + 外层 Border 渐变带 80% 不透明度，让 Acrylic 从窗口边缘自然透出
- **Win10 自动降级**：OS Build < 22526 时跳过系统调用，不影响 Win10 外观

### 托盘气泡通知（2026-10-25 新增）
- **IPluginHost.ShowNotification** + **NotificationBridge**：解耦插件体系和 UI 层 NativeTrayIcon
- **游戏模式触发**：检测到游戏启动/退出时弹 Windows 托盘气泡
- **开发模式告警**：内存超阈值时弹托盘气泡（30s 防抖 + 10s 通知防抖）

### 热加载外部 DLL 插件（2026-10-25 新增）
- **ExternalPluginLoader**：独立 AssemblyLoadContext 扫描 `plugins/` 目录下的 DLL
- **共享程序集解析**：插件 DLL 引用主程序 MemoryManager.dll 时自动从默认 ALC 解析
- **异常隔离**：单个插件加载失败不影响其他插件和主程序
- **可卸载**：UnloadAll() 释放所有 ALC
- **插件契约**：外部插件只需引用 MemoryManager.dll，实现 IMemoryManagerPlugin 即可放入 plugins/ 目录自动加载

## 🐛 性能修复（v1.40 卡顿根因）

### 渲染层
- **移除 `AllowsTransparency="True"`**：强制 WPF GPU 硬件渲染（液态玻璃强制 CPU 软件渲染是卡顿主因）
- **移除 8 处 DropShadowEffect**：窗口边框 + 卡片的 Blur=40/30/20/12/8 高斯模糊全部改为 GPU 合成方案
- **DWM 系统阴影**：通过 `DwmExtendFrameIntoClientArea` 让 Win32 DWM 提供原生窗口阴影 + 圆角（GPU 合成，零 CPU 开销）
- **WPF 渲染模式**：`RenderOptions.ProcessRenderMode = Default`，强制硬件加速，禁止降级到软件渲染
- **BitmapScalingMode=LowQuality**：降低缩放采样开销，对监控 UI 视觉影响可忽略

### 数据层
- **进程枚举异步化**：`GetProcessMemoryList()` 移到 `Task.Run` + 线程池，UI 线程不再被 CreateToolhelp32Snapshot + OpenProcess 阻塞
- **ObservableCollection 整体替换**：`Clear + foreach Add`（触发 100+ CollectionChanged）→ 一次性 `new ObservableCollection<T>`（触发 1 条 PropertyChanged），性能量级提升
- **DataGrid 虚拟化**：启用 `EnableRowVirtualization` + `EnableColumnVirtualization`，只渲染可见行

## 🧩 其他改进
- **全局异常捕获**：`DispatcherUnhandledException` + `AppDomain.CurrentDomain.UnhandledException` 防止静默退出
- **移除 UpdateAnnouncementWindow 启动弹窗**：避免模态 Dialog 阻塞主窗口显示
- **Window 尺寸加宽**：Width 920 → 960，Height 700 → 720，加 MinWidth/MinHeight 防止内容重叠
- **配置持久化**：三个模式插件的 Enabled 状态写入 `config.json → Plugins` 节点

## 🔧 开发
- **新增文件**：Plugins/ 目录 8 个文件 + MainViewModel 重写 + MainWindow.xaml 重写
- **.gitignore**：新增，排除 bin/obj/publish/config.json

---

# MemoryManager v1.4.0 更新日志

**发布日期**: 2026-10-17
**平台**: Windows 10/11 x64
**运行时**: .NET 9.0 自包含（无需安装运行时）

---

## 新功能

### 液态玻璃 UI（Liquid Glass）
- **全新视觉设计语言**：采用液态玻璃（Liquid Glass）风格，深色渐变背景上叠加半透明玻璃卡片，营造高级感与层次感
- **无边框透明窗口**：窗口使用 `WindowStyle="None"` + `AllowsTransparency="True"`，圆角边框（16px），自定义标题栏，可拖动
- **玻璃质感卡片**：所有面板使用半透明白色叠加背景 + 高光边框 + 柔和投影，呈现毛玻璃质感
- **渐变强调色**：主色调从蓝紫渐变（#6C7BFF → #9B6CFF → #C06CCF），按钮、进度条、文字标题统一应用
- **自定义控件全套玻璃化**：按钮（主按钮发光投影 + 悬停动效、次级按钮半透明）、CheckBox（渐变填充 + 勾选动画）、Slider（渐变轨道 + 发光滑块）、ComboBox、DataGrid（玻璃表头 + 悬停高亮行）
- **自定义标题栏**：应用图标 + 窗口标题 + 最小化/关闭按钮，鼠标悬停关闭按钮变红
- **更新公告窗口同步改版**：液态玻璃风格统一，无边框圆角设计
- **右键托盘菜单改版**：深色玻璃质感菜单，圆角设计

### 日志改为 TXT 文件
- **去除 NLog 依赖**：不再依赖第三方日志库 NLog，改用纯 C# 实现
- **日志文件格式变更**：从 `MemoryManager.log` 改为 `MemoryManager.txt`，方便用户随时用记事本打开编辑
- **自动归档**：超过 1MB 自动归档为 `MemoryManager.1.txt`、`MemoryManager.2.txt` 等，最多保留 5 个归档文件
- **异步写入**：日志通过线程池异步写入，不阻塞主线程
- **日志格式不变**：`yyyy-MM-dd HH:mm:ss.ffff [LEVEL] message`

---

## 修复

- 无

---

## 版本对比

| 版本 | 日期 | 主要变化 |
|------|------|----------|
| v1.0.0 | 2026-09-27 | 初始发布：监控、清理、托盘、开机自启 |
| v1.2.5 | 2026-09-30 | 工程化：配置分离、日志系统、多语言框架、更新公告 |
| v1.3.0 | 2026-10-09 | 深色 UI、内存曲线图、语言切换完善、安装包、修复降级问题 |
| v1.4.0 | 2026-10-17 | 液态玻璃 UI、无边框透明窗口、日志改 TXT、去除 NLog 依赖 |

---

## 已知限制

- 高级清理功能（系统缓存、备用列表）需以管理员身份运行
- 程序调用 `NtSetSystemInformation` 等敏感 API，部分杀毒软件可能误报
- 自包含单文件约 128 MB（.NET 运行时内置）
- 无边框窗口模式下系统动画效果（如窗口捕捉/贴靠）不可用

---

## 安装与使用

### 安装（推荐）
1. 双击 `install.bat`
2. 等待安装完成
3. 双击桌面或开始菜单的 **MemoryManager** 图标启动

### 便携运行
直接双击 `MemoryManager.exe` 即可运行，无需安装。

### 卸载
1. 删除安装目录 `%USERPROFILE%\MemoryManager\`
2. 或在设置中取消"开机自启"，退出程序后删除程序文件夹即可

---

## 反馈

如有问题或建议，欢迎通过 GitHub Issues 反馈：
https://github.com/Steve20130802/MemoryManager

---

*免责声明：内存清理不必然提升性能，本工具仅释放可回收的内存页和临时文件，风险自负。*
