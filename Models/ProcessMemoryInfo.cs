using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MemoryManager.Models
{
    public class ProcessMemoryInfo : INotifyPropertyChanged
    {
        private uint _processId;
        public uint ProcessId { get => _processId; set { _processId = value; OnPropertyChanged(); } }
        private string _processName = string.Empty;
        public string ProcessName { get => _processName; set { _processName = value; OnPropertyChanged(); } }
        private long _workingSetSize;
        public long WorkingSetSize { get => _workingSetSize; set { _workingSetSize = value; OnPropertyChanged(); OnPropertyChanged(nameof(WorkingSetFormatted)); } }
        private long _privateMemorySize;
        public long PrivateMemorySize { get => _privateMemorySize; set { _privateMemorySize = value; OnPropertyChanged(); OnPropertyChanged(nameof(PrivateMemoryFormatted)); } }
        public long PeakWorkingSetSize { get; set; }   // 峰值工作集
        public uint PageFaultCount { get; set; }       // 页错误次数

        /// <summary>
        /// 用于 UI 显示的格式化内存大小
        /// </summary>
        public string WorkingSetFormatted => FormatBytes(WorkingSetSize);
        public string PrivateMemoryFormatted => FormatBytes(PrivateMemorySize);

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024L * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
