using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;

namespace MemoryManager.Converters
{
    public class LanguageDisplayConverter : IValueConverter
    {
        private static readonly Dictionary<string, string> _names = new()
        {
            { "zh-CN", "中文" },
            { "en-US", "English" }
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string code && _names.TryGetValue(code, out var name))
                return name;
            return value?.ToString() ?? "";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}