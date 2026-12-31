using System.Runtime.Versioning;

// 本工程 GenerateAssemblyInfo=false（避免 WPF 临时工程重复生成 TargetFrameworkAttribute），
// 因此需手动声明目标平台；否则平台兼容性分析（CA1416）会把注册表、WPF 等
// Windows 独占 API 误判为跨平台调用并批量报警告。
[assembly: SupportedOSPlatform("windows7.0")]
