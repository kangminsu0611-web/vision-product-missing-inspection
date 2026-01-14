using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Vision_Client.Converters
{
    /// <summary>
    /// Boolean 값을 Visibility로 변환하는 컨버터 (반전 버전)
    /// 
    /// 일반적인 BooleanToVisibilityConverter와 반대로 동작합니다:
    /// - true → Visibility.Collapsed (숨김)
    /// - false → Visibility.Visible (표시)
    /// 
    /// 사용 예시:
    /// - 설정 모드일 때는 false이므로 Visible (표시)
    /// - 결과 모드일 때는 true이므로 Collapsed (숨김)
    /// 
    /// 이렇게 하면 IsResultViewMode가 false일 때 설정 뷰를 보여주고,
    /// IsResultViewMode가 true일 때는 설정 뷰를 숨기고 결과 뷰를 보여줄 수 있습니다.
    /// </summary>
    public class InvertedBooleanToVisibilityConverter : IValueConverter
    {
        /// <summary>
        /// Boolean 값을 Visibility로 변환합니다 (반전)
        /// </summary>
        /// <param name="value">변환할 Boolean 값 (true 또는 false)</param>
        /// <param name="targetType">변환 대상 타입 (Visibility)</param>
        /// <param name="parameter">추가 파라미터 (사용 안 함)</param>
        /// <param name="culture">문화권 정보 (사용 안 함)</param>
        /// <returns>
        /// - value가 true이면 → Visibility.Collapsed (숨김)
        /// - value가 false이면 → Visibility.Visible (표시)
        /// - value가 Boolean이 아니면 → Visibility.Visible (기본값, 표시)
        /// </returns>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // value가 Boolean 타입인지 확인
            if (value is bool boolValue)
            {
                // 반전 로직: true면 숨기고, false면 보여줌
                return boolValue ? Visibility.Collapsed : Visibility.Visible;
            }
            
            // Boolean이 아니면 기본적으로 Visible 반환 (에러 방지)
            return Visibility.Visible;
        }

        /// <summary>
        /// Visibility 값을 Boolean으로 역변환합니다 (반전)
        /// 
        /// 주의: 일반적으로 XAML에서 OneWay 바인딩을 사용하므로 이 메서드는 거의 사용되지 않습니다.
        /// 하지만 IValueConverter 인터페이스 구현을 위해 필요합니다.
        /// </summary>
        /// <param name="value">변환할 Visibility 값</param>
        /// <param name="targetType">변환 대상 타입 (Boolean)</param>
        /// <param name="parameter">추가 파라미터 (사용 안 함)</param>
        /// <param name="culture">문화권 정보 (사용 안 함)</param>
        /// <returns>
        /// - Visibility.Collapsed이면 → true
        /// - Visibility.Visible이면 → false
        /// - 그 외의 경우 → false (기본값)
        /// </returns>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // value가 Visibility 타입인지 확인
            if (value is Visibility visibility)
            {
                // 반전 로직: Collapsed면 true, Visible이면 false
                return visibility == Visibility.Collapsed;
            }
            
            // Visibility가 아니면 기본적으로 false 반환
            return false;
        }
    }
}
