using System;
using System.Linq;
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
using Vision_Client.Helpers; // [중요] 헬퍼 추가
using Microsoft.Win32;
//using Vision_Client.Views.Windows.InspectionWindows;
using Vision_Client.Views.InspectionWindows;
using System.Windows.Shapes;

namespace Vision_Client.Views.InspectionWindows
{
    public partial class PatternInspection : Window
    {
        // [상태 변수]
        private bool _isDrawingNew = false; // 새 영역 그리는 중
        private Point _drawStartPoint;      // 그리기 시작점 (화면좌표)

        private bool _isMovingRoi = false;  // 기존 영역 이동 중
        private Point _moveStartMousePoint; // 이동 시작 마우스 위치 (화면좌표)
        private Point _moveStartRoiPos;     // 이동 시작 시 ROI 원래 위치 (이미지좌표)

        private bool _isMovingTemplateRoi = false;  // 템플릿 ROI 이동 중
        private Point _moveStartTemplateMousePoint; // 템플릿 ROI 이동 시작 마우스 위치 (화면좌표)
        private Point _moveStartTemplateRoiPos;     // 템플릿 ROI 이동 시작 시 상대 좌표 (이미지좌표)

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
            // 로드 시 뷰모델 확보
            if (this.DataContext is PatternInspectionViewModel vm)
            {
                _viewModel = vm;
                // (옵션) 이미지가 없으면 테스트용 이미지를 만들어서 넣어줌 (개발 편의용)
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
                RefreshRois();
                UpdateRoiHitTest();
            }, System.Windows.Threading.DispatcherPriority.ContextIdle);

        }

        private void UpdateRoiHitTest()
        {
            if (_viewModel == null) return;

            // ItemsControl에서 모든 ROI Rectangle 찾아서 HitTest 설정
            var itemsControl = FindVisualChild<ItemsControl>(RoiCanvas);
            if (itemsControl == null) return;

            bool isTemplateMode = _viewModel.CurrentRoiMode == RoiMode.TemplateRoi;

            // ItemsControl의 모든 자식 요소를 순회
            for (int i = 0; i < itemsControl.Items.Count; i++)
            {
                var container = itemsControl.ItemContainerGenerator.ContainerFromIndex(i) as ContentPresenter;
                if (container == null) continue;

                // Grid 내부의 Rectangle 찾기
                var grid = FindVisualChild<Grid>(container);
                if (grid == null) continue;

                // Grid의 자식 요소 중 Rectangle 찾기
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

            // 현재 모드에 따라 드래그 박스 색상 변경
            if (_viewModel != null)
            {
                if (_viewModel.CurrentRoiMode == RoiMode.SearchRoi)
                {
                    DragRect.Stroke = BlueBrush; // 파란색
                    DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0x7A, 0xCC));
                }
                else if (_viewModel.CurrentRoiMode == RoiMode.TemplateRoi)
                {
                    DragRect.Stroke = RedBrush; // 빨간색
                    DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xDA, 0x36, 0x33));
                }
                else
                {
                    DragRect.Stroke = GreenBrush; // 기본 초록색
                    DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0x2E, 0xA0, 0x43));
                }
            }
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
            // 템플릿 ROI 모드일 때는 ROI 이동 기능 비활성화 (드래그로 템플릿 ROI를 그릴 수 있도록)
            if (_viewModel != null && _viewModel.CurrentRoiMode == RoiMode.TemplateRoi)
            {
                // 이벤트를 처리하지 않고 캔버스로 전달
                e.Handled = false;
                return;
            }

            var element = sender as FrameworkElement;
            
            // 클릭된 요소가 PatternItem 데이터를 가지고 있는지 확인
            if (element?.DataContext is PatternItem item && _viewModel != null)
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
            var item = element?.DataContext as PatternItem;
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
        // [4] 템플릿 ROI 이벤트: "템플릿 ROI 이동" (Moving Template ROI)
        // =============================================================
        private void TemplateRoi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border?.DataContext is not PatternItem item || _viewModel == null) return;
            if (item.TemplateRoi == null || item.SearchRoi == null) return;

            _viewModel.SelectedRoi = item;

            _isMovingTemplateRoi = true;
            _moveStartTemplateMousePoint = e.GetPosition(MainImage);
            _moveStartTemplateRoiPos = new Point(item.TemplateRoi.X, item.TemplateRoi.Y);

            border.CaptureMouse();
            e.Handled = true;
        }

        private void TemplateRoi_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMovingTemplateRoi) return;

            var border = sender as Border;
            if (border?.DataContext is not PatternItem item) return;
            if (item.TemplateRoi == null || item.SearchRoi == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 1. 마우스 이동 거리 계산 (현재 - 시작)
            Point current = e.GetPosition(MainImage);
            double diffScreenX = current.X - _moveStartTemplateMousePoint.X;
            double diffScreenY = current.Y - _moveStartTemplateMousePoint.Y;

            // 2. 화면 이동량을 이미지 이동량으로 변환
            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            // 3. 새 절대 좌표 계산 (템플릿 ROI의 원래 상대 좌표 + 검색 ROI의 절대 좌표 + 이동량)
            int newAbsX = (int)_moveStartTemplateRoiPos.X + item.SearchRoi.X + diffRealX;
            int newAbsY = (int)_moveStartTemplateRoiPos.Y + item.SearchRoi.Y + diffRealY;

            // 4. 검색 ROI 경계 내로 제한
            int searchRight = item.SearchRoi.X + item.SearchRoi.W;
            int searchBottom = item.SearchRoi.Y + item.SearchRoi.H;
            
            if (newAbsX < item.SearchRoi.X) newAbsX = item.SearchRoi.X;
            if (newAbsY < item.SearchRoi.Y) newAbsY = item.SearchRoi.Y;
            if (newAbsX + item.TemplateRoi.W > searchRight) newAbsX = searchRight - item.TemplateRoi.W;
            if (newAbsY + item.TemplateRoi.H > searchBottom) newAbsY = searchBottom - item.TemplateRoi.H;

            // 5. 상대 좌표로 변환하여 저장
            item.TemplateRoi.X = newAbsX - item.SearchRoi.X;
            item.TemplateRoi.Y = newAbsY - item.SearchRoi.Y;
        }

        private void TemplateRoi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMovingTemplateRoi)
            {
                _isMovingTemplateRoi = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
                
                // UI 업데이트 강제 (템플릿 ROI 변경사항 반영)
                var border = sender as Border;
                if (border?.DataContext is PatternItem item && _viewModel != null)
                {
                    var currentSelected = _viewModel.SelectedRoi;
                    _viewModel.SelectedRoi = null;
                    _viewModel.SelectedRoi = currentSelected;
                }
            }
        }

        // =============================================================
        // [5] 템플릿 ROI 리사이즈 핸들 이벤트: "템플릿 ROI 크기 조절" (Resizing Template ROI)
        // =============================================================
        private void TemplateRoiResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            if (thumb?.DataContext is not PatternItem item) return;
            if (item.TemplateRoi == null || item.SearchRoi == null) return;

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 1. 드래그 델타를 이미지 스케일로 변환
            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            // 2. 현재 템플릿 ROI의 절대 좌표 계산
            int absX = item.SearchRoi.X + item.TemplateRoi.X;
            int absY = item.SearchRoi.Y + item.TemplateRoi.Y;
            double w = item.TemplateRoi.W;
            double h = item.TemplateRoi.H;

            // 3. 핸들 태그에 따라 동작 분기
            string tag = thumb.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;

            if (tag.Contains("L")) { double right = absX + w; absX += (int)dx; w -= dx; if (w < 10) { absX = (int)(right - 10); w = 10; } }
            if (tag.Contains("R")) { w += dx; if (w < 10) w = 10; }
            if (tag.Contains("T")) { double bottom = absY + h; absY += (int)dy; h -= dy; if (h < 10) { absY = (int)(bottom - 10); h = 10; } }
            if (tag.Contains("B")) { h += dy; if (h < 10) h = 10; }

            // 4. 검색 ROI 경계 내로 제한
            int searchRight = item.SearchRoi.X + item.SearchRoi.W;
            int searchBottom = item.SearchRoi.Y + item.SearchRoi.H;

            if (absX < item.SearchRoi.X) { w += (absX - item.SearchRoi.X); absX = item.SearchRoi.X; }
            if (absY < item.SearchRoi.Y) { h += (absY - item.SearchRoi.Y); absY = item.SearchRoi.Y; }
            if (absX + w > searchRight) w = searchRight - absX;
            if (absY + h > searchBottom) h = searchBottom - absY;

            // 5. 최소 크기 보장
            if (w < 10) w = 10;
            if (h < 10) h = 10;

            // 6. 상대 좌표로 변환하여 저장
            item.TemplateRoi.X = absX - item.SearchRoi.X;
            item.TemplateRoi.Y = absY - item.SearchRoi.Y;
            item.TemplateRoi.W = (int)w;
            item.TemplateRoi.H = (int)h;
            
            // UI 업데이트 강제 (템플릿 ROI 리사이즈 변경사항 반영)
            if (_viewModel != null)
            {
                var currentSelected = _viewModel.SelectedRoi;
                _viewModel.SelectedRoi = null;
                _viewModel.SelectedRoi = currentSelected;
            }
        }

        // =============================================================
        // [3] 리사이즈 핸들 이벤트: "크기 조절" (Resizing)
        // =============================================================
        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            var item = thumb?.DataContext as PatternItem;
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

        // 1. Window_SizeChanged 이벤트 핸들러 추가
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            //// 창 크기가 변할 때, 강제로 바인딩을 갱신시켜 ROI 위치를 재계산하게 함
            //if (_viewModel != null)
            //{
            //    // 꼼수: ItemsSource를 잠시 null로 했다가 복구하면 강제로 다시 그림
            //    // (가장 확실하고 단순한 방법)
            //    var temp = _viewModel.Rois;
            //    _viewModel.Rois = null;
            //    _viewModel.Rois = temp;
            //}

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

            // ROI HitTest 상태 업데이트
            Dispatcher.InvokeAsync(() =>
            {
                UpdateRoiHitTest();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }

        // 결과 뷰 모드에서 사용할 버튼 이벤트 핸들러 (공통 헬퍼 클래스 사용)
        private async void CaptureCameraButton_Click(object sender, RoutedEventArgs e)
        {
            await TestExecutionViewHelper.HandleCaptureCameraAsync(_viewModel);
        }

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleOpenFolder(_viewModel);
        }

        // 검사 실행 버튼 이벤트 핸들러
        private async void RunInspectionButton_Click(object sender, RoutedEventArgs e)
        {
            await TestExecutionViewHelper.HandleRunInspection(_viewModel);
        }

        // 이미지 네비게이션 버튼 이벤트 핸들러 (결과 뷰 모드일 때는 결과 이미지, 아니면 원본 이미지)
        private void PreviousImageButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandlePreviousImage(_viewModel);
        }

        private void NextImageButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleNextImage(_viewModel);
        }

        // 이미지 삭제 버튼 이벤트 핸들러
        private void DeleteSelectedImageButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleDeleteSelectedImage(_viewModel);
        }

        private void DeleteAllImagesButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleDeleteAllImages(_viewModel);
        }

    }
}