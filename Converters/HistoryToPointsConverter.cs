using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace MemoryManager.Converters
{
    public class HistoryToPointsConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not ObservableCollection<Models.MemoryHistoryPoint> history || history.Count < 2)
                return new PointCollection();

            var points = new PointCollection();
            double width = 300;
            if (parameter is double w) width = w;
            double height = 60;
            double max = history.Max(p => (double)p.Value);
            if (max < 10) max = 100;

            for (int i = 0; i < history.Count; i++)
            {
                double x = i * width / (history.Count - 1);
                double y = height - (history[i].Value / max * height) + 5;
                points.Add(new Point(x, Math.Max(0, y)));
            }
            return points;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}