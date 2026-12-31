using System;
using System.IO;
using Microsoft.Win32;

namespace MemoryManager.Services
{
    /// <summary>
    /// 开机自启服务：通过注册表 HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run 管理
    /// </summary>
    public class StartupService
    {
        private const string RegistryKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "MemoryManager";

        /// <summary>
        /// 检查是否已设置开机自启
        /// </summary>
        public bool IsAutoStartEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, false);
                return key?.GetValue(AppName) != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 设置开机自启（带 --silent 参数，静默启动不弹窗口）
        /// </summary>
        public bool EnableAutoStart()
        {
            try
            {
                var exePath = GetExePath();
                if (string.IsNullOrEmpty(exePath)) return false;

                using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, true);
                key?.SetValue(AppName, $"\"{exePath}\" --silent");
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 取消开机自启
        /// </summary>
        public bool DisableAutoStart()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, true);
                key?.DeleteValue(AppName, false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private string GetExePath()
        {
            return Environment.ProcessPath ?? AppContext.BaseDirectory + "MemoryManager.exe";
        }
    }
}
