using System;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Vision_Client.Helpers
{
    public static class TransformRoiHelper
    {
        public struct RenderInfo
        {
            public double Scale;    // 배율
            public double OffsetX;  // X 여백
            public double OffsetY;  // Y 여백
            public bool IsValid;    // 그릴 수 있는지 여부
        }

        // [핵심 변경] 컨트롤 자체를 믿지 말고, 바인딩으로 넘어온 width/height 수치를 믿어라!
        public static RenderInfo GetRenderInfo(Image img, double ctrlW, double ctrlH)
        {
            if (img == null || img.Source is not BitmapSource bitmap)
                return new RenderInfo { IsValid = false, Scale = 1.0 };

            // 이미지 또는 컨트롤 크기가 0인 경우 처리
            if (bitmap.PixelWidth == 0 || bitmap.PixelHeight == 0 || ctrlW == 0 || ctrlH == 0)
                return new RenderInfo { IsValid = false, Scale = 1.0 };

            // [1] 배율 계산
            double scaleX = ctrlW / bitmap.PixelWidth;
            double scaleY = ctrlH / bitmap.PixelHeight;
            double scale = Math.Min(scaleX, scaleY);

            // [2] 렌더링 된 이미지 크기
            double renderedW = bitmap.PixelWidth * scale;
            double renderedH = bitmap.PixelHeight * scale;

            // [3] 여백(Offset) 계산 (중앙 정렬 기준)
            double offsetX = (ctrlW - renderedW) / 2.0;
            double offsetY = (ctrlH - renderedH) / 2.0;

            return new RenderInfo // 해당 값 반환
            {
                Scale = scale,
                OffsetX = offsetX,
                OffsetY = offsetY,
                IsValid = true
            };
        }

        // 좌표 변환 공식은 그대로 (Offset 필수!)
        public static double ToScreenX(double realX, RenderInfo info) => (realX * info.Scale) + info.OffsetX;
        public static double ToScreenY(double realY, RenderInfo info) => (realY * info.Scale) + info.OffsetY;
        public static double ToScreenSize(double realSize, RenderInfo info) => realSize * info.Scale;

        // 역변환 (Screen -> Image)
        public static int ToImageX(double screenX, RenderInfo info) => (int)((screenX - info.OffsetX) / info.Scale);
        public static int ToImageY(double screenY, RenderInfo info) => (int)((screenY - info.OffsetY) / info.Scale);
        public static int ToImageSize(double screenSize, RenderInfo info) => (int)(screenSize / info.Scale);
    }
}