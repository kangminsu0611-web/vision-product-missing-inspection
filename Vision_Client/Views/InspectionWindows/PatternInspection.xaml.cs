using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vision_Client.ViewModels.InspectionSettings;
using Vision_Client.Models.Inspection.Pattern;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using System.Windows.Shapes;
using Vision_Client.Helpers.ROI;
using Vision_Client.Helpers.Testing;

namespace Vision_Client.Views.InspectionWindows
{
    public partial class PatternInspection : Window
    {
        private RoiInteractionHelper.DragState _dragState = new();
        private RoiInteractionHelper.MoveState _moveState = new();
        private RoiInteractionHelper.MoveState _templateMoveState = new();

        private PatternInspectionViewModel _viewModel;

        // 색상 정의
        private static readonly SolidColorBrush BlueBrush = new SolidColorBrush(Color.FromRgb(0, 122, 204)); // #007ACC
        private static readonly SolidColorBrush RedBrush = new SolidColorBrush(Color.FromRgb(218, 54, 51));  // #DA3633
        private static readonly SolidColorBrush GreenBrush = new SolidColorBrush(Color.FromRgb(46, 160, 67)); // #2EA043

        public PatternInspection()
        {
            InitializeComponent();

            // 1. ViewModel 연결
            this.DataContextChanged += (s, e) =>
            {
                if (this.DataContext is PatternInspectionViewModel vm)
                    _viewModel = vm;
            };

            // 2. 창 닫기 메시지 수신 (ViewModel -> View)
            WeakReferenceMessenger.Default.Register<CloseWindowMessage>(this, (r, m) =>
            {
                if (m.Value.HasValue)
                {
                    try { this.DialogResult = m.Value.Value; }
                    catch (InvalidOperationException) { this.Close(); }
                }
                else
                {
                    this.Close();
                }
            });
            
            this.Loaded += PatternInspection_Loaded;
        }

        private void PatternInspection_Loaded(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is PatternInspectionViewModel vm)
            {
                _viewModel = vm;
                if (vm.DisplayImage == null) CreateTestImage(vm);

                // CurrentRoiMode 변경 시 ROI의 HitTest 업데이트
                vm.PropertyChanged += (s, args) =>
                {
                    if (args.PropertyName == nameof(PatternInspectionViewModel.CurrentRoiMode))
                    {
                        UpdateRoiHitTest();
                    }
                };
            }

            Dispatcher.InvokeAsync(() =>
            {
                RoiInteractionHelper.RefreshRois<PatternInspectionViewModel, PatternItem>(_viewModel);
                UpdateRoiHitTest();
            }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        }

        private void UpdateRoiHitTest()
        {
            if (_viewModel == null) return;

            var itemsControl = FindVisualChild<ItemsControl>(RoiCanvas);
            if (itemsControl == null) return;

            bool isTemplateMode = _viewModel.CurrentRoiMode == RoiMode.TemplateRoi;

            for (int i = 0; i < itemsControl.Items.Count; i++)
            {
                var container = itemsControl.ItemContainerGenerator.ContainerFromIndex(i) as ContentPresenter;
                if (container == null) continue;

                var grid = FindVisualChild<Grid>(container);
                if (grid == null) continue;

                for (int j = 0; j < VisualTreeHelper.GetChildrenCount(grid); j++)
                {
                    var child = VisualTreeHelper.GetChild(grid, j);
                    if (child is Rectangle rectangle && rectangle.Name == "RoiRectangle")
                    {
                        rectangle.IsHitTestVisible = !isTemplateMode;
                        break;
                    }
                }
            }
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T result)
                    return result;
                var childOfChild = FindVisualChild<T>(child);
                if (childOfChild != null)
                    return childOfChild;
            }
            return null;
        }

        // =============================================================
        // [1] 배경 캔버스 이벤트: "새 영역 그리기" (Rubber-band) - 색상 지원
        // =============================================================
        private void RoiCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.Source != RoiCanvas) return;

            _dragState.IsDrawing = true;
            _dragState.StartPoint = e.GetPosition(RoiCanvas);
            RoiCanvas.CaptureMouse();

            Canvas.SetLeft(DragRect, _dragState.StartPoint.X);
            Canvas.SetTop(DragRect, _dragState.StartPoint.Y);
            DragRect.Width = 0;
            DragRect.Height = 0;
            DragRect.Visibility = Visibility.Visible;

            // 현재 모드에 따라 드래그 박스 색상 변경
            if (_viewModel != null)
            {
                if (_viewModel.CurrentRoiMode == RoiMode.SearchRoi)
                {
                    DragRect.Stroke = BlueBrush;
                    DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0x7A, 0xCC));
                }
                else if (_viewModel.CurrentRoiMode == RoiMode.TemplateRoi)
                {
                    DragRect.Stroke = RedBrush;
                    DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xDA, 0x36, 0x33));
                }
                else
                {
                    DragRect.Stroke = GreenBrush;
                    DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0x2E, 0xA0, 0x43));
                }
            }
        }

        private void RoiCanvas_MouseMove(object sender, MouseEventArgs e)
            => RoiInteractionHelper.HandleCanvasMouseMove(DragRect, _dragState, e, RoiCanvas);

        private void RoiCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
            => RoiInteractionHelper.HandleCanvasMouseUp<PatternInspectionViewModel>(
                RoiCanvas, DragRect, MainImage, ImageContainer, _dragState, _viewModel, e);

        // =============================================================
        // [2] ROI 아이템 이벤트: "기존 영역 이동" (Moving) - 템플릿 모드 체크
        // =============================================================
        private void Roi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 템플릿 ROI 모드일 때는 ROI 이동 기능 비활성화
            if (_viewModel != null && _viewModel.CurrentRoiMode == RoiMode.TemplateRoi)
            {
                e.Handled = false;
                return;
            }

            RoiInteractionHelper.HandleRoiMouseDown<PatternItem>(
                sender as FrameworkElement, MainImage, _moveState, e,
                item => _viewModel.SelectedRoi = item);
        }

        private void Roi_MouseMove(object sender, MouseEventArgs e)
        {
            var item = (sender as FrameworkElement)?.DataContext as PatternItem;
            RoiInteractionHelper.HandleRoiMouseMove<PatternItem>(
                MainImage, ImageContainer, _moveState, e, item);
        }

        private void Roi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
            => RoiInteractionHelper.HandleRoiMouseUp(sender as FrameworkElement, _moveState);

        // =============================================================
        // [3] 리사이즈 핸들 이벤트: "크기 조절" (Resizing)
        // =============================================================
        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
            => RoiInteractionHelper.HandleResizeThumbDrag<PatternItem>(
                MainImage, ImageContainer, sender as Thumb, e,
                (sender as Thumb)?.DataContext as PatternItem);

        // =============================================================
        // [4] 템플릿 ROI 이벤트: "템플릿 ROI 이동" (Moving Template ROI)
        // =============================================================
        private void TemplateRoi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border?.DataContext is not PatternItem item || _viewModel == null) return;
            if (item.TemplateRoi == null || item.SearchRoi == null) return;

            _viewModel.SelectedRoi = item;

            _templateMoveState.IsMoving = true;
            _templateMoveState.MouseStart = e.GetPosition(MainImage);
            _templateMoveState.RoiStart = new Point(item.TemplateRoi.X, item.TemplateRoi.Y);

            border.CaptureMouse();
            e.Handled = true;
        }

        private void TemplateRoi_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_templateMoveState.IsMoving) return;

            var border = sender as Border;
            if (border?.DataContext is not PatternItem item) return;
            if (item.TemplateRoi == null || item.SearchRoi == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            Point current = e.GetPosition(MainImage);
            double diffScreenX = current.X - _templateMoveState.MouseStart.X;
            double diffScreenY = current.Y - _templateMoveState.MouseStart.Y;

            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            int newAbsX = (int)_templateMoveState.RoiStart.X + item.SearchRoi.X + diffRealX;
            int newAbsY = (int)_templateMoveState.RoiStart.Y + item.SearchRoi.Y + diffRealY;

            int searchRight = item.SearchRoi.X + item.SearchRoi.W;
            int searchBottom = item.SearchRoi.Y + item.SearchRoi.H;
            
            if (newAbsX < item.SearchRoi.X) newAbsX = item.SearchRoi.X;
            if (newAbsY < item.SearchRoi.Y) newAbsY = item.SearchRoi.Y;
            if (newAbsX + item.TemplateRoi.W > searchRight) newAbsX = searchRight - item.TemplateRoi.W;
            if (newAbsY + item.TemplateRoi.H > searchBottom) newAbsY = searchBottom - item.TemplateRoi.H;

            item.TemplateRoi.X = newAbsX - item.SearchRoi.X;
            item.TemplateRoi.Y = newAbsY - item.SearchRoi.Y;
        }

        private void TemplateRoi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_templateMoveState.IsMoving)
            {
                _templateMoveState.IsMoving = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
                
                if ((sender as Border)?.DataContext is PatternItem item && _viewModel != null)
                {
                    var currentSelected = _viewModel.SelectedRoi;
                    _viewModel.SelectedRoi = null;
                    _viewModel.SelectedRoi = currentSelected;
                }
            }
        }

        // =============================================================
        // [5] 템플릿 ROI 리사이즈 핸들 이벤트: "템플릿 ROI 크기 조절"
        // =============================================================
        private void TemplateRoiResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            if (thumb?.DataContext is not PatternItem item) return;
            if (item.TemplateRoi == null || item.SearchRoi == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            int absX = item.SearchRoi.X + item.TemplateRoi.X;
            int absY = item.SearchRoi.Y + item.TemplateRoi.Y;
            double w = item.TemplateRoi.W;
            double h = item.TemplateRoi.H;

            string tag = thumb.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;

            if (tag.Contains("L")) { double right = absX + w; absX += (int)dx; w -= dx; if (w < 10) { absX = (int)(right - 10); w = 10; } }
            if (tag.Contains("R")) { w += dx; if (w < 10) w = 10; }
            if (tag.Contains("T")) { double bottom = absY + h; absY += (int)dy; h -= dy; if (h < 10) { absY = (int)(bottom - 10); h = 10; } }
            if (tag.Contains("B")) { h += dy; if (h < 10) h = 10; }

            int searchRight = item.SearchRoi.X + item.SearchRoi.W;
            int searchBottom = item.SearchRoi.Y + item.SearchRoi.H;

            if (absX < item.SearchRoi.X) { w += (absX - item.SearchRoi.X); absX = item.SearchRoi.X; }
            if (absY < item.SearchRoi.Y) { h += (absY - item.SearchRoi.Y); absY = item.SearchRoi.Y; }
            if (absX + w > searchRight) w = searchRight - absX;
            if (absY + h > searchBottom) h = searchBottom - absY;

            if (w < 10) w = 10;
            if (h < 10) h = 10;

            item.TemplateRoi.X = absX - item.SearchRoi.X;
            item.TemplateRoi.Y = absY - item.SearchRoi.Y;
            item.TemplateRoi.W = (int)w;
            item.TemplateRoi.H = (int)h;
            
            if (_viewModel != null)
            {
                var currentSelected = _viewModel.SelectedRoi;
                _viewModel.SelectedRoi = null;
                _viewModel.SelectedRoi = currentSelected;
            }
        }

        // =============================================================
        // [6] 창 크기 변경 이벤트
        // =============================================================
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RoiInteractionHelper.RefreshRois<PatternInspectionViewModel, PatternItem>(_viewModel);
            
            Dispatcher.InvokeAsync(() =>
            {
                UpdateRoiHitTest();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }

        // =============================================================
        // [7] 결과 뷰 모드 버튼 이벤트 핸들러
        // =============================================================
        private async void CaptureCameraButton_Click(object sender, RoutedEventArgs e)
            => await TestExecutionViewHelper.HandleCaptureCameraAsync(_viewModel);

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
            => TestExecutionViewHelper.HandleOpenFolder(_viewModel);

        private async void RunInspectionButton_Click(object sender, RoutedEventArgs e)
            => await TestExecutionViewHelper.HandleRunInspection(_viewModel);

        private void PreviousImageButton_Click(object sender, RoutedEventArgs e)
            => TestExecutionViewHelper.HandlePreviousImage(_viewModel);

        private void NextImageButton_Click(object sender, RoutedEventArgs e)
            => TestExecutionViewHelper.HandleNextImage(_viewModel);

        private void DeleteSelectedImageButton_Click(object sender, RoutedEventArgs e)
            => TestExecutionViewHelper.HandleDeleteSelectedImage(_viewModel);

        private void DeleteAllImagesButton_Click(object sender, RoutedEventArgs e)
            => TestExecutionViewHelper.HandleDeleteAllImages(_viewModel);

        // =============================================================
        // [8] 유틸리티 메서드
        // =============================================================
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { WeakReferenceMessenger.Default.Unregister<CloseWindowMessage>(this); } catch { }
        }

        private void CreateTestImage(PatternInspectionViewModel vm)
        {
            int w = 800, h = 600;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.DarkSlateGray, null, new Rect(0, 0, w, h));
                var tg = new FormattedText("No Image Loaded",
                    System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 48, Brushes.LightGray,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(tg, new Point(20, 20));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            vm.DisplayImage = rtb;
        }
    }
}