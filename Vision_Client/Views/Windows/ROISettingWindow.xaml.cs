using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;
using Vision_Client.ViewModels;
using Vision_Client.Models;
using System.Collections.Specialized;

namespace Vision_Client.Views
{
    public partial class ROISettingWindow : Window
    {
        private ROISettingViewModel? _viewModel;
        private bool _isDrawing = false;
        private System.Windows.Point _startPoint;

        public ROISettingWindow()
        {
            InitializeComponent();
        }

        public ROISettingWindow(ROISettingViewModel viewModel) : this()
        {
            _viewModel = viewModel;
            DataContext = _viewModel;
            
            // ROI 목록 변경 시 UI 업데이트
            if (_viewModel != null)
            {
                _viewModel.PatternROIs.CollectionChanged += ROIs_CollectionChanged;
                _viewModel.BrightnessROIs.CollectionChanged += ROIs_CollectionChanged;
            }
            
            // 이미지 로드 완료 후 ROI 표시
            this.Loaded += (s, e) => 
            {
                if (TemplateImageControl.Source != null)
                {
                    TemplateImageControl.LayoutUpdated += (s2, e2) => UpdateROIDisplay();
                    UpdateROIDisplay();
                }
            };
        }

        private void ROIs_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateROIDisplay();
        }

        private void UpdateROIDisplay()
        {
            if (_viewModel == null) return;

            ROICanvas.Children.Clear();

            // 이미지가 로드되지 않았으면 리턴
            var source = TemplateImageControl.Source as System.Windows.Media.Imaging.BitmapImage;
            if (source == null) return;

            // 패턴 ROI 그리기 (밝은 녹색)
            foreach (var roi in _viewModel.PatternROIs)
            {
                var rect = CreateROIRectangle(roi, "#00E676", "Pattern");
                if (rect != null && rect.Width > 0 && rect.Height > 0)
                {
                    ROICanvas.Children.Add(rect);
                }
            }

            // 명암 ROI 그리기 (밝은 주황색)
            foreach (var roi in _viewModel.BrightnessROIs)
            {
                var rect = CreateROIRectangle(roi, "#FFAB00", "Brightness");
                if (rect != null && rect.Width > 0 && rect.Height > 0)
                {
                    ROICanvas.Children.Add(rect);
                }
            }
        }

        private Rectangle CreateROIRectangle(ROISetting roi, string color, string inspectionType)
        {
            if (_viewModel == null) return new Rectangle();

            // 이미지의 실제 표시 크기 가져오기 (EX 파일 방식)
            var source = TemplateImageControl.Source as System.Windows.Media.Imaging.BitmapImage;
            if (source == null) return new Rectangle();

            // 원본 이미지 크기
            int originalWidth = source.PixelWidth;
            int originalHeight = source.PixelHeight;
            
            // 실제 렌더링 크기
            double displayWidth = TemplateImageControl.ActualWidth > 0 
                ? TemplateImageControl.ActualWidth 
                : originalWidth;
            double displayHeight = TemplateImageControl.ActualHeight > 0 
                ? TemplateImageControl.ActualHeight 
                : originalHeight;

            // EX 파일의 original_to_image 방식: sx = dw / ow, sy = dh / oh
            double scaleX = displayWidth / (double)originalWidth;
            double scaleY = displayHeight / (double)originalHeight;

            double xCanvas = roi.X * scaleX;
            double yCanvas = roi.Y * scaleY;
            double widthCanvas = roi.Width * scaleX;
            double heightCanvas = roi.Height * scaleY;

            // 검사 타입에 따라 색상 및 스타일 구분
            var strokeColor = (Color)ColorConverter.ConvertFromString(color);
            var fillColor = (Color)ColorConverter.ConvertFromString(color);
            
            // 패턴: 밝은 녹색, 명암: 밝은 주황색
            // 선 두께를 더 두껍게 하여 가시성 향상
            double strokeThickness = 3.0;
            double fillOpacity = inspectionType == "Pattern" ? 0.15 : 0.2;

            var rect = new Rectangle
            {
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = strokeThickness,
                Fill = new SolidColorBrush(fillColor) { Opacity = fillOpacity },
                Width = widthCanvas,
                Height = heightCanvas
            };

            Canvas.SetLeft(rect, xCanvas);
            Canvas.SetTop(rect, yCanvas);

            rect.ToolTip = $"{roi.Name} ({inspectionType})\n위치: {roi.X}, {roi.Y}\n크기: {roi.Width} x {roi.Height}";

            return rect;
        }

        private void ImageCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel == null) return;

            var canvas = sender as System.Windows.Controls.Canvas;
            if (canvas == null) return;

            _startPoint = e.GetPosition(canvas);
            _isDrawing = true;
            _viewModel.StartDrawingROI(_startPoint);

            // 현재 검사 타입에 따라 드래그 사각형 색상 설정
            string drawingColor = _viewModel.CurrentInspectionType == "Pattern" ? "#00E676" : "#FFAB00";
            DrawingRectangle.Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(drawingColor));
            DrawingRectangle.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(drawingColor)) { Opacity = 0.1 };

            // 드래그 사각형 표시
            DrawingRectangle.Visibility = Visibility.Visible;
            Canvas.SetLeft(DrawingRectangle, _startPoint.X);
            Canvas.SetTop(DrawingRectangle, _startPoint.Y);
            DrawingRectangle.Width = 0;
            DrawingRectangle.Height = 0;

            canvas.CaptureMouse();
        }

        private void ImageCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDrawing || _viewModel == null) return;

            var canvas = sender as System.Windows.Controls.Canvas;
            if (canvas == null) return;

            var currentPoint = e.GetPosition(canvas);
            _viewModel.UpdateDrawingROI(currentPoint);

            // 드래그 사각형 업데이트
            double left = Math.Min(_startPoint.X, currentPoint.X);
            double top = Math.Min(_startPoint.Y, currentPoint.Y);
            double width = Math.Abs(currentPoint.X - _startPoint.X);
            double height = Math.Abs(currentPoint.Y - _startPoint.Y);

            Canvas.SetLeft(DrawingRectangle, left);
            Canvas.SetTop(DrawingRectangle, top);
            DrawingRectangle.Width = width;
            DrawingRectangle.Height = height;
        }

        private void ImageCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDrawing || _viewModel == null) return;

            var canvas = sender as System.Windows.Controls.Canvas;
            if (canvas == null) return;

            var endPoint = e.GetPosition(canvas);
            
            // Canvas 좌표 계산
            double canvasX = Math.Min(_startPoint.X, endPoint.X);
            double canvasY = Math.Min(_startPoint.Y, endPoint.Y);
            double canvasWidth = Math.Abs(endPoint.X - _startPoint.X);
            double canvasHeight = Math.Abs(endPoint.Y - _startPoint.Y);

            if (canvasWidth > 10 && canvasHeight > 10)
            {
                // 이미지의 실제 표시 크기 가져오기 (CreateROIRectangle과 동일한 로직 사용)
                var source = TemplateImageControl.Source as System.Windows.Media.Imaging.BitmapImage;
                if (source != null)
                {
                    // 원본 이미지 크기
                    int originalWidth = source.PixelWidth;
                    int originalHeight = source.PixelHeight;
                    
                    // 실제 렌더링 크기 (CreateROIRectangle과 동일)
                    double displayWidth = TemplateImageControl.ActualWidth > 0 
                        ? TemplateImageControl.ActualWidth 
                        : originalWidth;
                    double displayHeight = TemplateImageControl.ActualHeight > 0 
                        ? TemplateImageControl.ActualHeight 
                        : originalHeight;

                    // Canvas 좌표를 원본 이미지 좌표로 변환
                    var (xOriginal, yOriginal, widthOriginal, heightOriginal) = 
                        _viewModel.ConvertCanvasToOriginal(canvasX, canvasY, canvasWidth, canvasHeight, 
                                                          displayWidth, displayHeight);

                    // 원본 이미지 좌표로 ROI 추가
                    _viewModel.AddROI(xOriginal, yOriginal, widthOriginal, heightOriginal);
                }
            }

            // 드래그 사각형 숨기기
            DrawingRectangle.Visibility = Visibility.Collapsed;
            _isDrawing = false;
            canvas.ReleaseMouseCapture();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
