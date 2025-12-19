using System;
using System.Globalization;
using System.Windows.Data;

namespace MuzykaApp.Converters
{
    public class SecondsToTimeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null) return "00:00";
            if (double.TryParse(value.ToString(), out double seconds))
            {
                var ts = TimeSpan.FromSeconds(seconds);
                return ts.ToString(@"mm\:ss");
            }
            return "00:00";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}