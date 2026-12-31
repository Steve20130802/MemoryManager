using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MemoryManager.Converters
{
    /// <summary>
    /// 布尔值转颜色转换器：true = 绿色（管理员），false = 灰色（普通模式）
    /// </summary>
    public class BoolToColorConverter : IValueConverter
    {
        public object Convert(object value, System.Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isAdmin && isAdmin)
                return new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32)); // 绿色
            return new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99)); // 灰色
        }

        public object ConvertBack(object value, System.Type targetType, object parameter, CultureInfo culture)
        {
            throw new System.NotImplementedException();
        }
    }
}
