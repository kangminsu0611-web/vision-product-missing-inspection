using System;
using System.Globalization;
using System.Windows.Data;

namespace Vision_Client.Converters
{
    /// <summary>
    /// null 값을 boolean으로 변환하는 컨버터
    /// null이면 true, 값이 있으면 false 반환
    /// </summary>
    public class NullToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value == null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
