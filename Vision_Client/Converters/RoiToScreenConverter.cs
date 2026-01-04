using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using Vision_Client.Helpers;

namespace Vision_Client.Converters
{
    public abstract class RoiToScreenBaseConverter : IMultiValueConverter
    {
        protected TransformRoiHelper.RenderInfo GetRenderInfo(object[] values)
        {
            // [정석] 데이터 유효성 검사 강화
            // values[2], values[3]은 ActualWidth, ActualHeight입니다.
            if (values == null || values.Length < 4 ||
                values[1] is not Image img ||
                values[2] is not double w ||
                values[3] is not double h)
            {
                return new TransformRoiHelper.RenderInfo { IsValid = false };
            }

            // 헬퍼에게 "지금 이 크기(w, h) 기준으로 계산해!" 라고 명령
            return TransformRoiHelper.GetRenderInfo(img, w, h);
        }

        public abstract object Convert(object[] values, Type targetType, object parameter, CultureInfo culture);
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // X, Y, Size 구현부는 기존과 동일합니다. (부모의 GetRenderInfo가 바뀌었으니 알아서 적용됨)
    public class RoiToScreenXConverter : RoiToScreenBaseConverter
    {
        public override object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var info = GetRenderInfo(values);
            if (!info.IsValid || values[0] == null) return 0.0;
            return TransformRoiHelper.ToScreenX(System.Convert.ToDouble(values[0]), info);
        }
    }

    public class RoiToScreenYConverter : RoiToScreenBaseConverter
    {
        public override object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var info = GetRenderInfo(values);
            if (!info.IsValid || values[0] == null) return 0.0;
            return TransformRoiHelper.ToScreenY(System.Convert.ToDouble(values[0]), info);
        }
    }

    public class RoiToScreenSizeConverter : RoiToScreenBaseConverter
    {
        public override object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var info = GetRenderInfo(values);
            if (!info.IsValid || values[0] == null) return 0.0;
            return TransformRoiHelper.ToScreenSize(System.Convert.ToDouble(values[0]), info);
        }
    }
}