namespace MemoryManager.Models
{
    public class SystemMemoryInfo
    {
        /// <summary>内存使用百分比</summary>
        public uint MemoryLoad { get; set; }

        /// <summary>总物理内存（字节）</summary>
        public ulong TotalPhysical { get; set; }

        /// <summary>可用物理内存（字节）</summary>
        public ulong AvailablePhysical { get; set; }

        /// <summary>已使用物理内存（字节）</summary>
        public ulong UsedPhysical => TotalPhysical - AvailablePhysical;

        /// <summary>总页面文件（字节）</summary>
        public ulong TotalPageFile { get; set; }

        /// <summary>可用页面文件（字节）</summary>
        public ulong AvailablePageFile { get; set; }

        /// <summary>总虚拟内存（字节）</summary>
        public ulong TotalVirtual { get; set; }

        /// <summary>可用虚拟内存（字节）</summary>
        public ulong AvailableVirtual { get; set; }

        public string TotalPhysicalFormatted => FormatGB(TotalPhysical);
        public string AvailablePhysicalFormatted => FormatGB(AvailablePhysical);
        public string UsedPhysicalFormatted => FormatGB(UsedPhysical);

        private static string FormatGB(ulong bytes)
        {
            if (bytes < 1024UL * 1024 * 1024)
                return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }
}
