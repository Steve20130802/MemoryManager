using System;
using System.Globalization;
using System.Windows.Data;

namespace MemoryManager.Converters
{
    public class PercentToWidthConverter : IMultiValueConverter
    {
        public static readonly PercentToWidthConverter Instance = new();

       public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
       {
            // values[0] 来自 uint MemoryUsagePercent、values[1] 来自 double ActualWidth，
            // 类型不统一，统一走 Convert.ToDouble 避免 is double 匹配失败导致进度条恒为 0
            if (values.Length == 2 && values[0] != null && values[1] != null)
            {
                double percent = System.Convert.ToDouble(values[0], CultureInfo.InvariantCulture);
                double totalWidth = System.Convert.ToDouble(values[1], CultureInfo.InvariantCulture);
                return totalWidth * percent / 100.0;
            }
            return 0.0;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
