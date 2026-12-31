using System;
using System.Globalization;
using System.Windows.Data;

namespace MemoryManager.Converters
{
    /// <summary>
    /// 布尔值转文本：ConverterParameter 为 "true文本;false文本"，按分号拆分。
    /// 用于把 bool 状态渲染成"已启用/已关闭"这类可读文本（Run.Text 是 string，不能绑 Brush）。
    /// </summary>
    public class BoolToTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var parts = (parameter as string)?.Split(';');
            if (value is bool b && parts != null && parts.Length == 2)
                return b ? parts[0] : parts[1];
            return value?.ToString() ?? "";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
