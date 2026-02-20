using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vision_Client.ViewModels.InspectionSettings;
using Vision_Client.Models.Inspection.Brightness;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Helpers.ROI;
using Vision_Client.Helpers.Testing;

namespace Vision_Client.Views.InspectionWindows
{
    public partial class BrightnessInspection : Window
    {
        private RoiInteractionHelper.DragState _dragState = new();
        private RoiInteractionHelper.MoveState _moveState = new();

        private BrightnessInspectionViewModel _viewModel;

        public BrightnessInspection()
        {
            InitializeComponent();

            // 1. ViewModel 연결
            this.DataContextChanged += (s, e) =>
            {
                if (this.DataContext is BrightnessInspectionViewModel vm)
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
            
            this.Loaded += BrightnessInspection_Loaded;
        }

        private void BrightnessInspection_Loaded(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is BrightnessInspectionViewModel vm)
            {
                _viewModel = vm;
                if (vm.DisplayImage == null) CreateTestImage(vm);
            }

            Dispatcher.InvokeAsync(() =>
            {
                RoiInteractionHelper.RefreshRois<BrightnessInspectionViewModel, BrightnessItem>(_viewModel);
            }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        }

        // =============================================================
        // [1] 배경 캔버스 이벤트: "새 영역 그리기" (Rubber-band)
        // =============================================================
        private void RoiCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => RoiInteractionHelper.HandleCanvasMouseDown(RoiCanvas, DragRect, _dragState, e);

        private void RoiCanvas_MouseMove(object sender, MouseEventArgs e)
            => RoiInteractionHelper.HandleCanvasMouseMove(DragRect, _dragState, e, RoiCanvas);

        private void RoiCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
            => RoiInteractionHelper.HandleCanvasMouseUp<BrightnessInspectionViewModel>(
                RoiCanvas, DragRect, MainImage, ImageContainer, _dragState, _viewModel, e);

        // =============================================================
        // [2] ROI 아이템 이벤트: "기존 영역 이동" (Moving)
        // =============================================================
        private void Roi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => RoiInteractionHelper.HandleRoiMouseDown<BrightnessItem>(
                sender as FrameworkElement, MainImage, _moveState, e,
                item => _viewModel.SelectedRoi = item);

        private void Roi_MouseMove(object sender, MouseEventArgs e)
        {
            var item = (sender as FrameworkElement)?.DataContext as BrightnessItem;
            RoiInteractionHelper.HandleRoiMouseMove<BrightnessItem>(
                MainImage, ImageContainer, _moveState, e, item);
        }

        private void Roi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
            => RoiInteractionHelper.HandleRoiMouseUp(sender as FrameworkElement, _moveState);

        // =============================================================
        // [3] 리사이즈 핸들 이벤트: "크기 조절" (Resizing)
        // =============================================================
        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
            => RoiInteractionHelper.HandleResizeThumbDrag<BrightnessItem>(
                MainImage, ImageContainer, sender as Thumb, e,
                (sender as Thumb)?.DataContext as BrightnessItem);

        // =============================================================
        // [4] 창 크기 변경 이벤트
        // =============================================================
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
            => RoiInteractionHelper.RefreshRois<BrightnessInspectionViewModel, BrightnessItem>(_viewModel);

        // =============================================================
        // [5] 결과 뷰 모드 버튼 이벤트 핸들러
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
        // [6] 유틸리티 메서드
        // =============================================================
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { WeakReferenceMessenger.Default.Unregister<CloseWindowMessage>(this); } catch { }
        }

        private void CreateTestImage(BrightnessInspectionViewModel vm)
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

