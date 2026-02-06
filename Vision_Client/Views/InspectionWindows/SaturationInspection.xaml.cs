using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Vision_Client.Common.Messages;
using Vision_Client.Helpers;
using Vision_Client.Models;
using Vision_Client.ViewModels.InspectionSettings;

namespace Vision_Client.Views.InspectionWindows
{
    /// <summary>
    /// SaturationInspection.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class SaturationInspection : Window
    {
        // [상태 변수]
        private bool _isDrawingNew = false; // 새 영역 그리는 중
        private Point _drawStartPoint;      // 그리기 시작점 (화면좌표)

        private bool _isMovingRoi = false;  // 기존 영역 이동 중
        private Point _moveStartMousePoint; // 이동 시작 마우스 위치 (화면좌표)
        private Point _moveStartRoiPos;     // 이동 시작 시 ROI 원래 위치 (이미지좌표)

        private SaturationInspectionViewModel _viewModel;

        public SaturationInspection()
        {
            InitializeComponent();

            // 1. ViewModel 연결
            this.DataContextChanged += (s, e) =>
            {
                if (this.DataContext is SaturationInspectionViewModel vm)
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

            this.Loaded += SaturationInspection_Loaded;
        }

        private void SaturationInspection_Loaded(object sender, RoutedEventArgs e)
        {
            // 로드 시 뷰모델 확보
            if (this.DataContext is SaturationInspectionViewModel vm)
            {
                _viewModel = vm;
                // (옵션) 이미지가 없으면 테스트용 이미지를 만들어서 넣어줌 (개발 편의용)
                if (vm.DisplayImage == null) CreateTestImage(vm);
            }

            Dispatcher.InvokeAsync(() =>
            {
                RefreshRois();
            }, System.Windows.Threading.DispatcherPriority.ContextIdle);

        }

        // =============================================================
        // [1] 배경 캔버스 이벤트: "새 영역 그리기" (Rubber-band)
        // =============================================================
        private void RoiCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 이미 그려진 ROI나 핸들을 클릭했다면, 캔버스 이벤트는 무시
            if (e.Source != RoiCanvas) return;

            _isDrawingNew = true;
            _drawStartPoint = e.GetPosition(RoiCanvas);

            RoiCanvas.CaptureMouse(); // 마우스가 캔버스 밖으로 나가도 이벤트를 받기 위함

            // 드래그 박스 초기화 및 표시
            Canvas.SetLeft(DragRect, _drawStartPoint.X);
            Canvas.SetTop(DragRect, _drawStartPoint.Y);
            DragRect.Width = 0;
            DragRect.Height = 0;
            DragRect.Visibility = Visibility.Visible;
        }

        private void RoiCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDrawingNew) return;

            var currentPoint = e.GetPosition(RoiCanvas);

            // 역방향 드래그(오른쪽->왼쪽)도 계산 가능하도록 Min/Abs 사용
            var x = Math.Min(_drawStartPoint.X, currentPoint.X);
            var y = Math.Min(_drawStartPoint.Y, currentPoint.Y);
            var w = Math.Abs(_drawStartPoint.X - currentPoint.X);
            var h = Math.Abs(_drawStartPoint.Y - currentPoint.Y);

            // 화면에 초록색 박스 업데이트
            Canvas.SetLeft(DragRect, x);
            Canvas.SetTop(DragRect, y);
            DragRect.Width = w;
            DragRect.Height = h;
        }

        private void RoiCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDrawingNew) return;

            _isDrawingNew = false;
            RoiCanvas.ReleaseMouseCapture();
            DragRect.Visibility = Visibility.Collapsed; // 박스 숨김

            // 너무 작은 박스(실수)는 무시 (15x15 미만) -> 이거는 해보면서 수정하기 적절한 크기로
            if (DragRect.Width < 15 || DragRect.Height < 15) return;
            if (_viewModel == null) return;

            // [핵심] 헬퍼를 통해 화면 좌표 -> 이미지 좌표로 변환하여 저장
            // 1. 현재 렌더링 정보(배율, 여백) 가져오기
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;

            // 2. 화면 좌표 가져오기
            double screenX = Canvas.GetLeft(DragRect);
            double screenY = Canvas.GetTop(DragRect);

            // 3. 변환 (Screen -> Image)
            int realX = TransformRoiHelper.ToImageX(screenX, info);
            int realY = TransformRoiHelper.ToImageY(screenY, info);
            int realW = TransformRoiHelper.ToImageSize(DragRect.Width, info);
            int realH = TransformRoiHelper.ToImageSize(DragRect.Height, info);

            // 4. 이미지 범위 벗어남 방지 (Clamping)
            var bmp = MainImage.Source as BitmapSource;
            if (realX < 0) realX = 0;
            if (realY < 0) realY = 0;
            if (realX + realW > bmp.PixelWidth) realW = bmp.PixelWidth - realX;
            if (realY + realH > bmp.PixelHeight) realH = bmp.PixelHeight - realY;

            // 5. ViewModel에 추가 요청 (ViewModel이 Observable Collection에 추가 -> UI 자동 갱신)
            if (realW > 0 && realH > 0)
            {
                _viewModel.AddNewRoiFromDrag(realX, realY, realW, realH);
            }
        }

        // =============================================================
        // [2] ROI 아이템 이벤트: "기존 영역 이동" (Moving)
        // =============================================================
        private void Roi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var element = sender as FrameworkElement;

            // 클릭된 요소가 BrightnessItem 데이터를 가지고 있는지 확인
            if (element?.DataContext is SaturationItem item && _viewModel != null)
            {
                _viewModel.SelectedRoi = item; // 선택된 아이템 갱신

                _isMovingRoi = true;
                _moveStartMousePoint = e.GetPosition(MainImage); // 기준점: Image 컨트롤
                _moveStartRoiPos = new Point(item.Roi.X, item.Roi.Y); // 이동 전 원래 좌표 저장

                element.CaptureMouse();
                e.Handled = true; // 캔버스가 이벤트를 뺏어가지 못하게 함
            }
        }

        private void Roi_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMovingRoi) return;

            var element = sender as FrameworkElement;
            var item = element?.DataContext as SaturationItem;
            if (item == null) return;

            // 1. 렌더링 정보 가져오기
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 2. 마우스 이동 거리 계산 (현재 - 시작)
            Point current = e.GetPosition(MainImage);
            double diffScreenX = current.X - _moveStartMousePoint.X;
            double diffScreenY = current.Y - _moveStartMousePoint.Y;

            // 3. 화면 이동량을 이미지 이동량으로 변환 ( / Scale )
            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            // 4. 새 좌표 적용
            int newX = (int)_moveStartRoiPos.X + diffRealX;
            int newY = (int)_moveStartRoiPos.Y + diffRealY;

            // 5. 경계 체크 (음수 방지)
            if (newX < 0) newX = 0;
            if (newY < 0) newY = 0;
            // (필요 시 최대값 체크도 추가 가능)

            // 6. 데이터 업데이트 -> Observable이므로 즉시 UI(컨버터)를 통해 반영됨
            item.Roi.X = newX;
            item.Roi.Y = newY;
        }

        private void Roi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMovingRoi)
            {
                _isMovingRoi = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
            }
        }

        // =============================================================
        // [3] 리사이즈 핸들 이벤트: "크기 조절" (Resizing)
        // =============================================================
        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            var item = thumb?.DataContext as SaturationItem;
            if (item == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 1. 드래그 델타(변화량)를 이미지 스케일로 변환
            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            double x = item.Roi.X;
            double y = item.Roi.Y;
            double w = item.Roi.W;
            double h = item.Roi.H;

            // 2. 핸들 태그(TL, BR 등)에 따라 동작 분기
            string tag = thumb.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;

            if (tag.Contains("L")) { double right = x + w; x += dx; w -= dx; if (w < 10) { x = right - 10; w = 10; } }
            if (tag.Contains("R")) { w += dx; if (w < 10) w = 10; }
            if (tag.Contains("T")) { double bottom = y + h; y += dy; h -= dy; if (h < 10) { y = bottom - 10; h = 10; } }
            if (tag.Contains("B")) { h += dy; if (h < 10) h = 10; }

            // 3. 값 적용 (정수형 변환)
            item.Roi.X = (int)x;
            item.Roi.Y = (int)y;
            item.Roi.W = (int)w;
            item.Roi.H = (int)h;
        }

        // 메시지 해제 (메모리 누수 방지)
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { WeakReferenceMessenger.Default.Unregister<CloseWindowMessage>(this); } catch { }
        }

        // [테스트용] 이미지가 없을 때 회색 박스 그려주는 함수
        private void CreateTestImage(SaturationInspectionViewModel vm)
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

        // 1. Window_SizeChanged 이벤트 핸들러 추가
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RefreshRois();
        }

        // 강제로 ROI 리스트 바인딩을 흔들어서 다시 그리게 하는 함수
        private void RefreshRois()
        {
            if (_viewModel == null) return;

            // 리스트를 잠시 뺐다가 다시 껴서 바인딩 엔진을 강제 구동
            var temp = _viewModel.Rois;
            _viewModel.Rois = null;
            _viewModel.Rois = temp;

            // (선택사항) 만약 선택된 ROI가 있었다면 다시 선택해줌 (Focus 유지)
            if (_viewModel.SelectedRoi != null)
            {
                var selected = _viewModel.SelectedRoi;
                _viewModel.SelectedRoi = null;
                _viewModel.SelectedRoi = selected;
            }
        }

        // 결과 뷰 모드에서 사용할 버튼 이벤트 핸들러 (제네릭 헬퍼 사용)
        private async void CaptureCameraButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                await TestExecutionViewHelper.HandleCaptureCameraAsync(_viewModel);
        }

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                TestExecutionViewHelper.HandleOpenFolder(_viewModel);
        }

        // 검사 실행 버튼 이벤트 핸들러
        private async void RunInspectionButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                await TestExecutionViewHelper.HandleRunInspection(_viewModel);
        }

        // 이미지 네비게이션 버튼 이벤트 핸들러 (결과 뷰 모드일 때는 결과 이미지, 아니면 원본 이미지)
        private void PreviousImageButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                TestExecutionViewHelper.HandlePreviousImage(_viewModel);
        }

        private void NextImageButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                TestExecutionViewHelper.HandleNextImage(_viewModel);
        }

        // 이미지 삭제 버튼 이벤트 핸들러
        private void DeleteSelectedImageButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                TestExecutionViewHelper.HandleDeleteSelectedImage(_viewModel);
        }

        private void DeleteAllImagesButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                TestExecutionViewHelper.HandleDeleteAllImages(_viewModel);
        }
    }
}
