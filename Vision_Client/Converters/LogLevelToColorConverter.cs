using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Vision_Client.Models.UI;

namespace Vision_Client.Converters
{
    /// <summary>
    /// LogLevel을 색상으로 변환하는 컨버터
    /// </summary>
    public class LogLevelToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is LogLevel level)
            {
                return level switch
                {
                    LogLevel.Info => new SolidColorBrush(Color.FromRgb(200, 200, 200)),      // 회색
                    LogLevel.Warning => new SolidColorBrush(Color.FromRgb(255, 171, 0)),      // 주황색 (#FFAB00)
                    LogLevel.Error => new SolidColorBrush(Color.FromRgb(255, 82, 82)),        // 빨간색 (#FF5252)
                    LogLevel.Success => new SolidColorBrush(Color.FromRgb(0, 230, 118)),      // 초록색 (#00E676)
                    _ => new SolidColorBrush(Colors.Gray)
                };
            }
            return new SolidColorBrush(Colors.Gray);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
