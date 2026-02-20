using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vision_Client.ViewModels.InspectionSettings;
using Vision_Client.Models;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Helpers.ROI;

namespace Vision_Client.Views.InspectionWindows
{
    /// <summary>
    /// 위치보정 설정 창
    /// </summary>
    public partial class ImageAlignment2 : Window
    {
        // 새 영역 그리기
        private bool _isDragging;
        private Point _startPoint;

        // 템플릿 영역 이동
        private bool _isMovingTemplate = false;
        private Point _templateMoveStartMouse;
        private Point _templateMoveStartPos;

        // 검색 영역 이동
        private bool _isMovingSearch = false;
        private Point _searchMoveStartMouse;
        private Point _searchMoveStartPos;

        private readonly ImageAlignment2ViewModel _viewModel;

        public ImageAlignment2(ImageAlignment2ViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;

            // 창 닫기 메시지 수신
            WeakReferenceMessenger.Default.Register<CloseWindowMessage>(this, (r, m) =>
            {
                if (m.Value.HasValue)
                {
                    this.DialogResult = m.Value;
                    this.Close();
                }
            });
        }

        // =============================================================
        // [1] 캔버스 배경 이벤트: "새 영역 그리기"
        // =============================================================
        private void RoiCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.Source != RoiCanvas) return;

            _isDragging = true;
            _startPoint = e.GetPosition(RoiCanvas);

            DragRect.Visibility = Visibility.Visible;
            Canvas.SetLeft(DragRect, _startPoint.X);
            Canvas.SetTop(DragRect, _startPoint.Y);
            DragRect.Width = 0;
            DragRect.Height = 0;

            // 편집 모드에 따라 색상 변경
            if (_viewModel.IsEditingTemplate)
            {
                DragRect.Stroke = new SolidColorBrush(Color.FromRgb(0x00, 0x7A, 0xCC));
                DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0x7A, 0xCC));
            }
            else
            {
                DragRect.Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0x98, 0x00));
                DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0x98, 0x00));
            }

            RoiCanvas.CaptureMouse();
            e.Handled = true;
        }

        private void RoiCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;

            var currentPoint = e.GetPosition(RoiCanvas);

            double x = Math.Min(_startPoint.X, currentPoint.X);
            double y = Math.Min(_startPoint.Y, currentPoint.Y);
            double width = Math.Abs(currentPoint.X - _startPoint.X);
            double height = Math.Abs(currentPoint.Y - _startPoint.Y);

            Canvas.SetLeft(DragRect, x);
            Canvas.SetTop(DragRect, y);
            DragRect.Width = width;
            DragRect.Height = height;
        }

        private void RoiCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;

            _isDragging = false;
            RoiCanvas.ReleaseMouseCapture();
            DragRect.Visibility = Visibility.Collapsed;

            double screenX = Canvas.GetLeft(DragRect);
            double screenY = Canvas.GetTop(DragRect);
            double screenW = DragRect.Width;
            double screenH = DragRect.Height;

            if (screenW < 10 || screenH < 10) return;

            // 화면 좌표 → 이미지 좌표 변환
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;

            int realX = TransformRoiHelper.ToImageX(screenX, info);
            int realY = TransformRoiHelper.ToImageY(screenY, info);
            int realW = TransformRoiHelper.ToImageSize(screenW, info);
            int realH = TransformRoiHelper.ToImageSize(screenH, info);

            // 이미지 범위 벗어남 방지
            var bmp = MainImage.Source as BitmapSource;
            if (bmp != null)
            {
                if (realX < 0) realX = 0;
                if (realY < 0) realY = 0;
                if (realX + realW > bmp.PixelWidth) realW = bmp.PixelWidth - realX;
                if (realY + realH > bmp.PixelHeight) realH = bmp.PixelHeight - realY;
            }

            if (realW > 0 && realH > 0)
            {
                _viewModel.AddOrUpdateMarkFromDrag(realX, realY, realW, realH);
            }
        }

        // =============================================================
        // [2] 템플릿 영역 이동
        // =============================================================
        private void TemplateRoi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var element = sender as FrameworkElement;
            if (element?.DataContext is AlignmentItem item && _viewModel != null)
            {
                _viewModel.SelectedMark = item;
                _isMovingTemplate = true;
                _templateMoveStartMouse = e.GetPosition(MainImage);
                _templateMoveStartPos = new Point(item.Mark.TemplateX, item.Mark.TemplateY);
                element.CaptureMouse();
                e.Handled = true;
            }
        }

        private void TemplateRoi_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMovingTemplate) return;

            var element = sender as FrameworkElement;
            var item = element?.DataContext as AlignmentItem;
            if (item == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            Point current = e.GetPosition(MainImage);
            double diffScreenX = current.X - _templateMoveStartMouse.X;
            double diffScreenY = current.Y - _templateMoveStartMouse.Y;

            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            int newX = (int)_templateMoveStartPos.X + diffRealX;
            int newY = (int)_templateMoveStartPos.Y + diffRealY;

            if (newX < 0) newX = 0;
            if (newY < 0) newY = 0;

            // 템플릿 영역만 이동 (검색 영역은 별도로 이동)
            item.Mark.TemplateX = newX;
            item.Mark.TemplateY = newY;
        }

        private void TemplateRoi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMovingTemplate)
            {
                _isMovingTemplate = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
            }
        }

        // =============================================================
        // [3] 검색 영역 이동
        // =============================================================
        private void SearchRoi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!_viewModel.IsEditingSearch) return;

            var element = sender as FrameworkElement;
            if (element?.DataContext is AlignmentItem item && _viewModel != null)
            {
                _viewModel.SelectedMark = item;
                _isMovingSearch = true;
                _searchMoveStartMouse = e.GetPosition(MainImage);
                _searchMoveStartPos = new Point(item.Mark.SearchX, item.Mark.SearchY);
                element.CaptureMouse();
                e.Handled = true;
            }
        }

        private void SearchRoi_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMovingSearch) return;

            var element = sender as FrameworkElement;
            var item = element?.DataContext as AlignmentItem;
            if (item == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            Point current = e.GetPosition(MainImage);
            double diffScreenX = current.X - _searchMoveStartMouse.X;
            double diffScreenY = current.Y - _searchMoveStartMouse.Y;

            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            int newX = (int)_searchMoveStartPos.X + diffRealX;
            int newY = (int)_searchMoveStartPos.Y + diffRealY;

            if (newX < 0) newX = 0;
            if (newY < 0) newY = 0;

            item.Mark.SearchX = newX;
            item.Mark.SearchY = newY;
        }

        private void SearchRoi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMovingSearch)
            {
                _isMovingSearch = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
            }
        }

        // =============================================================
        // [4] 검색 영역 리사이즈
        // =============================================================
        private void SearchResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            var item = thumb?.DataContext as AlignmentItem;
            if (item == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            double x = item.Mark.SearchX;
            double y = item.Mark.SearchY;
            double w = item.Mark.SearchW;
            double h = item.Mark.SearchH;

            string tag = (thumb.Tag as string) ?? "";

            if (tag.Contains("L")) { double right = x + w; x += dx; w -= dx; if (w < 20) { x = right - 20; w = 20; } }
            if (tag.Contains("R")) { w += dx; if (w < 20) w = 20; }
            if (tag.Contains("T")) { double bottom = y + h; y += dy; h -= dy; if (h < 20) { y = bottom - 20; h = 20; } }
            if (tag.Contains("B")) { h += dy; if (h < 20) h = 20; }

            item.Mark.SearchX = (int)x;
            item.Mark.SearchY = (int)y;
            item.Mark.SearchW = (int)w;
            item.Mark.SearchH = (int)h;
        }

        // =============================================================
        // [5] 템플릿 영역 리사이즈
        // =============================================================
        private void TemplateResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            var item = thumb?.DataContext as AlignmentItem;
            if (item == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            double x = item.Mark.TemplateX;
            double y = item.Mark.TemplateY;
            double w = item.Mark.TemplateW;
            double h = item.Mark.TemplateH;

            string tag = (thumb.Tag as string) ?? "";

            if (tag.Contains("L")) { double right = x + w; x += dx; w -= dx; if (w < 10) { x = right - 10; w = 10; } }
            if (tag.Contains("R")) { w += dx; if (w < 10) w = 10; }
            if (tag.Contains("T")) { double bottom = y + h; y += dy; h -= dy; if (h < 10) { y = bottom - 10; h = 10; } }
            if (tag.Contains("B")) { h += dy; if (h < 10) h = 10; }

            item.Mark.TemplateX = (int)x;
            item.Mark.TemplateY = (int)y;
            item.Mark.TemplateW = (int)w;
            item.Mark.TemplateH = (int)h;

            // 검색 영역 자동 업데이트 (템플릿 중심 기준 2배)
            int margin = Math.Max((int)w, (int)h);
            item.Mark.SearchX = Math.Max(0, (int)x - margin);
            item.Mark.SearchY = Math.Max(0, (int)y - margin);
            item.Mark.SearchW = (int)w + margin * 2;
            item.Mark.SearchH = (int)h + margin * 2;
        }

        // =============================================================
        // [6] 윈도우 이벤트
        // =============================================================
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RoiCanvas.InvalidateVisual();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { WeakReferenceMessenger.Default.Unregister<CloseWindowMessage>(this); } catch { }
        }
    }
}
