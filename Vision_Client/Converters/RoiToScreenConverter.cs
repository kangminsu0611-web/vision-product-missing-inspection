using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Vision_Client.Helpers.ROI;
using Vision_Client.Models;
using Vision_Client.Models.Inspection.Common;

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
            
            // PolygonPoint 객체인 경우
            if (values[0] is PolygonPoint point)
            {
                return TransformRoiHelper.ToScreenX(point.X, info);
            }
            
            // MS.Internal.NamedObject 같은 경우 처리 (XAML 바인딩 실패 시)
            if (values[0].GetType().FullName?.StartsWith("MS.Internal") == true)
            {
                return 0.0;
            }
            
            // 숫자로 변환 가능한지 확인
            if (values[0] is IConvertible convertible)
            {
                try
                {
                    double val = convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture);
                    return TransformRoiHelper.ToScreenX(val, info);
                }
                catch
                {
                    return 0.0;
                }
            }
            
            // 직접 변환 시도
            try
            {
                return TransformRoiHelper.ToScreenX(System.Convert.ToDouble(values[0]), info);
            }
            catch
            {
                return 0.0;
            }
        }
    }

    public class RoiToScreenYConverter : RoiToScreenBaseConverter
    {
        public override object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var info = GetRenderInfo(values);
            if (!info.IsValid || values[0] == null) return 0.0;
            
            // PolygonPoint 객체인 경우
            if (values[0] is PolygonPoint point)
            {
                return TransformRoiHelper.ToScreenY(point.Y, info);
            }
            
            // MS.Internal.NamedObject 같은 경우 처리 (XAML 바인딩 실패 시)
            if (values[0].GetType().FullName?.StartsWith("MS.Internal") == true)
            {
                return 0.0;
            }
            
            // 숫자로 변환 가능한지 확인
            if (values[0] is IConvertible convertible)
            {
                try
                {
                    double val = convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture);
                    return TransformRoiHelper.ToScreenY(val, info);
                }
                catch
                {
                    return 0.0;
                }
            }
            
            // 직접 변환 시도
            try
            {
                return TransformRoiHelper.ToScreenY(System.Convert.ToDouble(values[0]), info);
            }
            catch
            {
                return 0.0;
            }
        }
    }

    public class RoiToScreenSizeConverter : RoiToScreenBaseConverter
    {
        public override object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var info = GetRenderInfo(values);
            if (!info.IsValid || values[0] == null) return 0.0;
            
            // MS.Internal.NamedObject 같은 경우 처리 (XAML 바인딩 실패 시)
            if (values[0].GetType().FullName?.StartsWith("MS.Internal") == true)
            {
                return 0.0;
            }
            
            // 숫자로 변환 가능한지 확인
            if (values[0] is IConvertible convertible)
            {
                try
                {
                    double val = convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture);
                    return TransformRoiHelper.ToScreenSize(val, info);
                }
                catch
                {
                    return 0.0;
                }
            }
            
            // 직접 변환 시도
            try
            {
                return TransformRoiHelper.ToScreenSize(System.Convert.ToDouble(values[0]), info);
            }
            catch
            {
                return 0.0;
            }
        }
    }

    // 템플릿 ROI의 Margin 계산 (검색 ROI 내부 상대 좌표를 화면 좌표로 변환)
    public class TemplateRoiMarginConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            // values[0]: SearchRoi (RoiData)
            // values[1]: TemplateRoi (RoiData)
            // values[2]: MainImage (Image)
            // values[3]: ImageContainer.ActualWidth (double)
            // values[4]: ImageContainer.ActualHeight (double)

            if (values == null || values.Length < 5 ||
                values[1] is not RoiData templateRoi ||
                values[2] is not Image img ||
                values[3] is not double w ||
                values[4] is not double h ||
                templateRoi == null)
            {
                return new Thickness(0);
            }

            var info = TransformRoiHelper.GetRenderInfo(img, w, h);
            if (!info.IsValid) return new Thickness(0);

            // 템플릿 ROI의 상대 좌표를 화면 스케일로 변환 (Grid 내부에서 Margin으로 사용)
            // Grid는 이미 검색 ROI의 절대 위치로 배치되어 있으므로, 상대 좌표만 변환하면 됨
            double left = TransformRoiHelper.ToScreenSize(templateRoi.X, info);
            double top = TransformRoiHelper.ToScreenSize(templateRoi.Y, info);

            return new Thickness(left, top, 0, 0);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    // 폴리곤 포인트를 화면 좌표 PointCollection으로 변환
    public class PolygonPointsConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            // values[0]: PatternPolygonPoints (ObservableCollection<PolygonPoint>)
            // values[1]: MainImage (Image)
            // values[2]: ImageContainer.ActualWidth (double)
            // values[3]: ImageContainer.ActualHeight (double)
            // values[4]: Roi (SlidingRoiData) - 검색 ROI 정보를 위해 추가

            if (values == null || values.Length < 4 ||
                values[0] is not ObservableCollection<PolygonPoint> points ||
                points == null ||
                values[1] is not Image img ||
                values[2] is not double w ||
                values[3] is not double h)
            {
                return new PointCollection();
            }
            
            // values[4]는 선택적 (검색 ROI 정보)
            
            // 점이 2개 미만이면 빈 컬렉션 반환 (폴리곤을 그릴 수 없음)
            if (points.Count < 2)
            {
                return new PointCollection();
            }

            var info = TransformRoiHelper.GetRenderInfo(img, w, h);
            if (!info.IsValid) return new PointCollection();

            // 검색 ROI 정보 가져오기 (values[4]가 있으면 사용, 없으면 0으로 처리)
            int searchX = 0;
            int searchY = 0;
            if (values.Length >= 5 && values[4] is SlidingRoiData roi)
            {
                searchX = roi.SearchX;
                searchY = roi.SearchY;
            }

            var pointCollection = new PointCollection();
            foreach (var point in points)
            {
                // 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
                // 이미지 절대 좌표로 변환: 검색 ROI 시작점 + 상대 좌표
                int absoluteX = searchX + point.X;
                int absoluteY = searchY + point.Y;
                
                double screenX = TransformRoiHelper.ToScreenX(absoluteX, info);
                double screenY = TransformRoiHelper.ToScreenY(absoluteY, info);
                pointCollection.Add(new Point(screenX, screenY));
            }

            return pointCollection;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
