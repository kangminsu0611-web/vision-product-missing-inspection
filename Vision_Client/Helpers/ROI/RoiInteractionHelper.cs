using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Vision_Client.Models.Inspection.Common;

namespace Vision_Client.Helpers.ROI
{
    internal class RoiInteractionHelper
    {
        // 드래그 상태 저장
        public class DragState
        {
            public bool IsDrawing { get; set; }
            public Point StartPoint { get; set; }
        }

        // 이동 상태 저장
        public class MoveState
        {
            public bool IsMoving { get; set; }
            public Point MouseStart { get; set; }
            public Point RoiStart { get; set; }
        }

        // 마우스 다운 (드래그 시작)
        public static void HandleCanvasMouseDown(
            Canvas canvas,
            Rectangle dragRect,
            DragState state,
            MouseButtonEventArgs e)
        {
            if (e.Source != canvas) return;

            state.IsDrawing = true;
            state.StartPoint = e.GetPosition(canvas);
            canvas.CaptureMouse();

            Canvas.SetLeft(dragRect, state.StartPoint.X);
            Canvas.SetTop(dragRect, state.StartPoint.Y);
            dragRect.Width = 0;
            dragRect.Height = 0;
            dragRect.Visibility = Visibility.Visible;
        }

        // 마우스 무브 (드래그 중)
        public static void HandleCanvasMouseMove(
            Rectangle dragRect,
            DragState state,
            MouseEventArgs e,
            Canvas canvas)
        {
            if (!state.IsDrawing) return;

            var currentPoint = e.GetPosition(canvas);
            var x = Math.Min(state.StartPoint.X, currentPoint.X);
            var y = Math.Min(state.StartPoint.Y, currentPoint.Y);
            var w = Math.Abs(state.StartPoint.X - currentPoint.X);
            var h = Math.Abs(state.StartPoint.Y - currentPoint.Y);

            Canvas.SetLeft(dragRect, x);
            Canvas.SetTop(dragRect, y);
            dragRect.Width = w;
            dragRect.Height = h;
        }

        // 마우스 업 (드래그 종료)
        public static void HandleCanvasMouseUp<TViewModel>(
            Canvas canvas,
            Rectangle dragRect,
            Image mainImage,
            FrameworkElement container,
            DragState state,
            TViewModel viewModel,
            MouseButtonEventArgs e)
            where TViewModel : class, IRoiDraggable  // ← 인터페이스 제약
        {
            if (!state.IsDrawing) return;

            state.IsDrawing = false;
            canvas.ReleaseMouseCapture();
            dragRect.Visibility = Visibility.Collapsed;

            if (dragRect.Width < 15 || dragRect.Height < 15) return;
            if (viewModel == null) return;

            // 1. 렌더링 정보 가져오기
            var info = TransformRoiHelper.GetRenderInfo(mainImage, container.ActualWidth, container.ActualHeight);
            if (!info.IsValid) return;

            // 2. 화면 좌표 가져오기
            double screenX = Canvas.GetLeft(dragRect);
            double screenY = Canvas.GetTop(dragRect);

            // 3. 변환 (Screen -> Image)
            int realX = TransformRoiHelper.ToImageX(screenX, info);
            int realY = TransformRoiHelper.ToImageY(screenY, info);
            int realW = TransformRoiHelper.ToImageSize(dragRect.Width, info);
            int realH = TransformRoiHelper.ToImageSize(dragRect.Height, info);

            // 4. 이미지 범위 체크
            var bmp = mainImage.Source as BitmapSource;
            if (bmp != null)
            {
                if (realX < 0) realX = 0;
                if (realY < 0) realY = 0;
                if (realX + realW > bmp.PixelWidth) realW = bmp.PixelWidth - realX;
                if (realY + realH > bmp.PixelHeight) realH = bmp.PixelHeight - realY;
            }

            // 5. ViewModel에 추가 요청 (인터페이스 덕분에 안전하게 호출 가능!)
            if (realW > 0 && realH > 0)
            {
                viewModel.AddNewRoiFromDrag(realX, realY, realW, realH);
            }
        }

        // ========== ROI 이동 로직 ==========

        // ROI 마우스 다운 (이동 시작)
        public static void HandleRoiMouseDown<TItem>(
            FrameworkElement element,
            Image mainImage,
            MoveState state,
            MouseButtonEventArgs e,
            Action<TItem> setSelectedRoi)
            where TItem : class
        {
            var item = element?.DataContext as TItem;
            if (item == null) return;

            // TItem의 Roi 속성 접근 (Reflection)
            var roiProp = item.GetType().GetProperty("Roi");
            var roi = roiProp?.GetValue(item) as RoiData;
            if (roi == null) return;

            setSelectedRoi(item);  // ViewModel.SelectedRoi = item

            state.IsMoving = true;
            state.MouseStart = e.GetPosition(mainImage);
            state.RoiStart = new Point(roi.X, roi.Y);

            element.CaptureMouse();
            e.Handled = true;
        }

        // ROI 마우스 이동 (이동 중)
        public static void HandleRoiMouseMove<TItem>(
            Image mainImage,
            FrameworkElement container,
            MoveState state,
            MouseEventArgs e,
            TItem item)
            where TItem : class
        {
            if (!state.IsMoving) return;
            if (item == null) return;

            // TItem의 Roi 속성 접근
            var roiProp = item.GetType().GetProperty("Roi");
            var roi = roiProp?.GetValue(item) as RoiData;
            if (roi == null) return;

            // 1. 렌더링 정보
            var info = TransformRoiHelper.GetRenderInfo(mainImage, container.ActualWidth, container.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 2. 마우스 이동 거리
            Point current = e.GetPosition(mainImage);
            double diffScreenX = current.X - state.MouseStart.X;
            double diffScreenY = current.Y - state.MouseStart.Y;

            // 3. 화면 → 이미지 변환
            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            // 4. 새 좌표
            int newX = (int)state.RoiStart.X + diffRealX;
            int newY = (int)state.RoiStart.Y + diffRealY;

            // 5. 경계 체크
            if (newX < 0) newX = 0;
            if (newY < 0) newY = 0;

            // 6. 업데이트
            roi.X = newX;
            roi.Y = newY;
        }

        // ROI 마우스 업 (이동 완료)
        public static void HandleRoiMouseUp(
            FrameworkElement element,
            MoveState state)
        {
            if (state.IsMoving)
            {
                state.IsMoving = false;
                element?.ReleaseMouseCapture();
            }
        }


        // ========== 리사이즈 로직 ==========

        // 리사이즈 핸들 드래그
        public static void HandleResizeThumbDrag<TItem>(
            Image mainImage,
            FrameworkElement container,
            Thumb thumb,
            DragDeltaEventArgs e,
            TItem item)
            where TItem : class
        {
            if (item == null) return;

            // TItem의 Roi 속성 접근
            var roiProp = item.GetType().GetProperty("Roi");
            var roi = roiProp?.GetValue(item) as RoiData;
            if (roi == null) return;

            var info = TransformRoiHelper.GetRenderInfo(mainImage, container.ActualWidth, container.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 1. 델타 변환
            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            double x = roi.X;
            double y = roi.Y;
            double w = roi.W;
            double h = roi.H;

            // 2. 태그에 따라 분기
            string tag = thumb.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;

            if (tag.Contains("L")) { double right = x + w; x += dx; w -= dx; if (w < 10) { x = right - 10; w = 10; } }
            if (tag.Contains("R")) { w += dx; if (w < 10) w = 10; }
            if (tag.Contains("T")) { double bottom = y + h; y += dy; h -= dy; if (h < 10) { y = bottom - 10; h = 10; } }
            if (tag.Contains("B")) { h += dy; if (h < 10) h = 10; }

            // 3. 적용
            roi.X = (int)x;
            roi.Y = (int)y;
            roi.W = (int)w;
            roi.H = (int)h;
        }

        // ========== 기타 헬퍼 ==========

        // ROI 바인딩 강제 갱신 (창 크기 변경 시 사용)
        public static void RefreshRois<TViewModel, TItem>(TViewModel viewModel)
            where TViewModel : class
        {
            if (viewModel == null) return;

            // Reflection으로 Rois, SelectedRoi 속성 접근
            var roisProp = viewModel.GetType().GetProperty("Rois");
            var selectedRoiProp = viewModel.GetType().GetProperty("SelectedRoi");

            if (roisProp == null) return;

            var rois = roisProp.GetValue(viewModel);

            // 바인딩 강제 갱신
            roisProp.SetValue(viewModel, null);
            roisProp.SetValue(viewModel, rois);

            // 선택 상태 복원
            if (selectedRoiProp != null)
            {
                var selected = selectedRoiProp.GetValue(viewModel);
                if (selected != null)
                {
                    selectedRoiProp.SetValue(viewModel, null);
                    selectedRoiProp.SetValue(viewModel, selected);
                }
            }
        }


    }
}
