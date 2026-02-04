using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;       // BitmapSource 사용
using System.Windows.Threading;
using Vision_Client.Common.Messages;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.ViewModels;
using Vision_Client.Views;
using Vision_Client.Views.Windows;
using VisionSystem.Models.Frame;
using VisionSystem.Services.Interfaces;
using System.Collections.ObjectModel;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
        // 로그 헬퍼 메서드 (콘솔 + Output 창 둘 다 출력)
        private static void Log(string message)
        {
            Console.WriteLine(message);
            System.Diagnostics.Debug.WriteLine(message);
        }

        /// <summary>
        /// BitmapSource를 JPEG 바이트 배열로 변환
        /// </summary>
        /// <param name="bitmapSource">변환할 BitmapSource</param>
        /// <param name="quality">JPEG 품질 (1~100, 기본값 95)</param>
        /// <returns>JPEG 바이트 배열</returns>
        private static byte[] ConvertBitmapSourceToJpegBytes(BitmapSource bitmapSource, int quality = 95)
        {
            if (bitmapSource == null)
                throw new ArgumentNullException(nameof(bitmapSource));

            using (var memoryStream = new MemoryStream())
            {
                // JpegBitmapEncoder로 인코딩
                var encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = quality; // 품질 설정 (1~100)
                encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                encoder.Save(memoryStream);

                return memoryStream.ToArray();
            }
        }

        /// <summary>
        /// BitmapSource를 임시 파일로 저장하고 경로 반환
        /// </summary>
        /// <param name="bitmapSource">저장할 BitmapSource</param>
        /// <returns>임시 파일 경로</returns>
        private static string SaveBitmapSourceToTempFile(BitmapSource bitmapSource)
        {
            if (bitmapSource == null)
                throw new ArgumentNullException(nameof(bitmapSource));

            // 임시 파일 경로 생성
            string tempPath = Path.Combine(
                Path.GetTempPath(),
                $"inspection_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.jpg"
            );

            // JPEG로 저장
            using (var fileStream = new FileStream(tempPath, FileMode.Create))
            {
                var encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = 95;
                encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                encoder.Save(fileStream);
            }

            return tempPath;
        }
        [ObservableProperty]
        private ProductModel _currentModel; // 현재 선택된 모델 정보
        [ObservableProperty]
        private Recipe _currentRecipe; // 현재 선택된 레시피 정보

        [ObservableProperty]
        private string _title = "VISION INSPECTION SYSTEM";

        [ObservableProperty]
        private string _modelName = "";
        [ObservableProperty]
        private string _recipeName = "";

        [ObservableProperty]
        private string _currentDateTime = "";

        [ObservableProperty]
        private bool _isAutoMode = false;
        [ObservableProperty]
        private bool _isManualMode = true; // 기본값은 수동 모드

        [ObservableProperty]
        private string _templateImagePath = ""; // 템플릿 이미지 경로
        [ObservableProperty]
        private string _testImagePath = ""; // 테스트 이미지 경로
        [ObservableProperty]
        private System.Windows.Media.Imaging.BitmapImage? _testImageDisplay; // 테스트 이미지 표시용 (카메라 영역)
        [ObservableProperty]
        private System.Windows.Media.Imaging.BitmapImage? _resultImage; // 검사 결과 이미지

        [ObservableProperty]
        private int _processTime = 0; // 처리 시간 (ms)

        // 카메라 서비스 객체
        private ICameraService _cameraService;
        [ObservableProperty]
        private BitmapSource? _liveImageSource;     // 스트리밍용 이미지
        [ObservableProperty]
        private BitmapSource? _snapShotImage;       // 캡처용 이미지
        private bool _isStreaming = false;          // 스트리밍 표시 여부
        public bool IsStreaming
        {
            get => _isStreaming;
            set
            {
                if (SetProperty(ref _isStreaming, value))
                {
                    OnPropertyChanged(nameof(StreamButtonText));
                    OnPropertyChanged(nameof(ShowLive));
                    OnPropertyChanged(nameof(ShowSnapshot));
                    OnPropertyChanged(nameof(ShowNoSignal));
                }
            }
        }
        public string StreamButtonText => IsStreaming ? "송출 중지" : "영상 송출";
        private bool _isCaptureRequested = false;


        // UI visibility helpers
        public bool ShowLive => IsStreaming && LiveImageSource != null;
        public bool ShowSnapshot => !IsStreaming && SnapShotImage != null && ResultImage == null;
        public bool ShowTestImage => TestImageDisplay != null && ResultImage == null;
        public bool ShowResultImage => ResultImage != null;
        public bool ShowNoSignal => !ShowLive && !ShowSnapshot && !ShowTestImage && !ShowResultImage;


        [ObservableProperty]
        private string _finalInspectionResult = "OK"; // 최종 검사 결과 (OK/NG)

        [ObservableProperty]
        private bool _isTodayMode = true; // 오늘 모드 (기본값: true)
        [ObservableProperty]
        private bool _isTotalMode = false; // 전체 모드

        [ObservableProperty]
        private int _modelId = 0; // 모델 ID (사용자가 나중에 설정)

        [ObservableProperty]
        private int _okCount = 0; // OK 카운트
        [ObservableProperty]
        private int _ngCount = 0; // NG 카운트
        [ObservableProperty]
        private int _totalCount = 0; // TOTAL 카운트 (OK + NG)

        /// <summary>ROI별 설정/통계 표시용 (ROI명, 검사방식, OK 구간, NG 카운트)</summary>
        public ObservableCollection<RoiStatsItem> RoiStatsItems { get; } = new ObservableCollection<RoiStatsItem>();

        // 로그 컬렉션
        public ObservableCollection<LogEntry> Logs => LogService.Instance.Logs;



        private DispatcherTimer? _timer;

        public MainInspectionViewModel(ICameraService? cameraService = null)
        {
            // 카메라 서비스 주입 (없으면 기본 구현 사용)
            _cameraService = cameraService ?? new VisionSystem.Services.Implementations.BaslerCameraService();

            // 초기 시간 설정
            UpdateDateTime();
            
            // 실시간 시간 업데이트 타이머 시작
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (s, e) => UpdateDateTime();
            _timer.Start();

            // 로그 서비스 초기화 및 시작 로그
            LogService.Instance.Info("시스템 초기화 중...");
            LogService.Instance.Success("시스템이 성공적으로 시작되었습니다.");

            // 카메라 초기화 및 연결
            try
            {
                LogService.Instance.Info("카메라 연결 시도 중...");
                // 연결 시도 (빈 문자열이면 첫 번째 카메라 연결)
                if (_cameraService.Connect(""))
                {
                    // 카메라가 사진을 보낼 때 실행될 함수 연결
                    _cameraService.FrameCaptured += OnCameraFrameReceived;
                    LogService.Instance.Success("카메라 연결 성공");
                }
                else
                {
                    LogService.Instance.Warning("카메라 연결 실패: 카메라를 찾을 수 없습니다.");
                }
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"카메라 연결 실패: {ex.Message}");
                Log($"카메라 연결 실패: {ex.Message}");
            }

            // 레시피 선택 메시지 수신 등록
            WeakReferenceMessenger.Default.Register<MainInspectionViewModel, RecipeSelectedMessage>(this, (r, m) =>
            {
                if (m.Value != null)
                {
                    r.CurrentRecipe = m.Value;
                    r.RecipeName = m.Value.Name;

                    // 모델명 설정
                    if (m.Model != null)
                    {
                        r.CurrentModel = m.Model;
                        r.ModelName = m.Model.Name;
                        r.ModelId = m.Model.Id; // ModelId 설정 (통계 조회용)
                    }
                    else if (m.Value.ModelId > 0)
                    {
                        // Model 객체가 없어도 Recipe에 ModelId가 있으면 사용
                        r.ModelId = m.Value.ModelId;
                    }

                    _ = r.LoadRoiListAsync();
                }
            });
        }

        private void UpdateDateTime()
        {
            CurrentDateTime = DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        }

        // 자동 모드가 변경될 때 수동 모드를 해제
        partial void OnIsAutoModeChanged(bool value)
        {
            if (value)
            {
                IsManualMode = false;
            }
        }

        // 수동 모드가 변경될 때 자동 모드를 해제
        partial void OnIsManualModeChanged(bool value)
        {
            if (value)
            {
                IsAutoMode = false;
            }
        }

        // 오늘 모드가 변경될 때 전체 모드를 해제 및 통계 재조회
        partial void OnIsTodayModeChanged(bool value)
        {
            if (value)
            {
                IsTotalMode = false;
            }
            // 모드 변경 시 통계 재조회
            if (ModelId > 0)
            {
                _ = LoadStatisticsAsync();
            }
        }

        // 전체 모드가 변경될 때 오늘 모드를 해제
        partial void OnIsTotalModeChanged(bool value)
        {
            if (value)
            {
                IsTodayMode = false;
            }
            // 모드 변경 시 통계 재조회
            if (ModelId > 0)
            {
                _ = LoadStatisticsAsync();
            }
        }

        // ModelId 변경 감지 시 통계 로드
        partial void OnModelIdChanged(int value)
        {
            if (value > 0)
            {
                _ = LoadStatisticsAsync();
            }
            else
            {
                // 모델이 선택되지 않았을 때 카운트 초기화 및 ROI 목록 비우기
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
                RoiStatsItems.Clear();
            }
        }

        // 카메라로부터 이미지가 들어오면 실행되는 함수
        private void OnCameraFrameReceived(object? sender, VisionFrame frame)
        {
            Log($"\n>>> [OnCameraFrameReceived] 이벤트 수신: IsStreaming={IsStreaming}, _isCaptureRequested={_isCaptureRequested}");

            // UI 스레드에서 이미지 갱신 (이게 없으면 에러 남)
            Application.Current.Dispatcher.Invoke(() =>
            {
                Log("[OnCameraFrameReceived] Dispatcher 진입 (UI 스레드)");

                // 캡처 요청이 있으면 스냅샷으로 저장하고 스트리밍을 숨김
                if (_isCaptureRequested)
                {
                    Log("[OnCameraFrameReceived] ★ 캡처 모드: SnapShotImage에 할당");
                    try
                    {
                        SnapShotImage = frame.DisplayImage;
                        Log($"[OnCameraFrameReceived] SnapShotImage 설정됨 (ShowSnapshot={ShowSnapshot})");
                        
                        // 캡처 후에는 스트리밍을 숨기고 스냅샷만 보이도록 설정
                        IsStreaming = false;
                        Log($"[OnCameraFrameReceived] IsStreaming = false (ShowLive={ShowLive}, ShowSnapshot={ShowSnapshot})");
                    }
                    finally
                    {
                        _isCaptureRequested = false;
                        Log("[OnCameraFrameReceived] _isCaptureRequested 플래그 해제\n");
                    }

                    return;
                }

                // 스트리밍 모드일 때만 LiveImageSource 업데이트
                if (IsStreaming)
                {
                    Log("[OnCameraFrameReceived] ★ 스트리밍 모드: LiveImageSource에 할당");
                    LiveImageSource = frame.DisplayImage;
                    Log($"[OnCameraFrameReceived] LiveImageSource 갱신됨 (ShowLive={ShowLive})\n");
                }
                else
                {
                    Log("[OnCameraFrameReceived] 스트리밍 모드 아님 - 프레임 무시\n");
                }
            });
        }

        // [API 테스트 버튼 명령]
        [RelayCommand]
        private void OpenApiTestWindow()
        {
            // 새 창 생성
            var testWindow = new APITEST();

            testWindow.Show();
        }

        // [모델 변경 버튼 명령]
        [RelayCommand]
        private async Task OpenWorkChangeWindow()
        {
            try
            {
                var workChangeVM = new WorkChangeViewModel();

                await workChangeVM.ProductVM.LoadDataAsync();

                // 모델 변경 창 생성
                var workChangeWindow = new WorkChangeView();
                workChangeWindow.DataContext = workChangeVM; // 뷰모델 주입

                workChangeWindow.Show();
            }
            catch (Exception ex)
            {
                // 예외 처리
                MessageBox.Show($"모델 변경 창을 여는 중 오류가 발생했습니다: {ex.Message}");
            }

        }

        // [모델 수정 버튼 명령]
        [RelayCommand]
        private async Task OpenWorkEditWindow()
        {
            if (CurrentRecipe == null || CurrentModel == null)
            {
                MessageBox.Show("먼저 [모델 변경] 메뉴에서 모델과 레시피를 선택하여 적용해주세요.", "알림");
                return;
            }

            try
            {
                var workEditVM = new WorkEditViewModel();

                await workEditVM.LoadDataAsync(CurrentModel, CurrentRecipe);

                // 모델 수정 창 생성
                var workEditWindow = new WorkEditView();
                workEditWindow.DataContext = workEditVM; // 뷰모델 주입

                workEditWindow.Show();
            }
            catch
            {
                // 예외 처리
                MessageBox.Show("모델 수정 창을 여는 중 오류가 발생했습니다.");
            }
        }

        // [사진 촬영 버튼 명령 - 수동 모드에서 테스트 이미지 선택]
        [RelayCommand]
        private async Task CapturePhoto()
        {
            Log("\n========================================");
            Log("=== [CapturePhoto] 사진 촬영 버튼 클릭 ===");
            Log("========================================");
            
            if (!IsManualMode)
            {
                Log("[CapturePhoto] 수동 모드 아님 - 취소");
                MessageBox.Show("수동 모드에서만 사용할 수 있습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 이전 결과 이미지 초기화 (새로운 촬영이므로)
            ResultImage = null;
            TestImageDisplay = null;
            Log("[CapturePhoto] 이전 결과 이미지 초기화");

            // A. 카메라가 연결되어 있으면 카메라로 촬영
            if (_cameraService != null && _cameraService.IsConnected)
            {
                Log("[CapturePhoto] 카메라 연결 확인됨");
                
                try
                {
                    // 라이브 상태라면 우선 중지하여 단일 캡처 모드로 전환
                    if (IsStreaming)
                    {
                        Log("[CapturePhoto] 현재 스트리밍 중 - StopLive 호출");
                        _cameraService.StopLive();
                        IsStreaming = false;
                        Log("[CapturePhoto] IsStreaming = false 설정 완료");
                    }
                    else
                    {
                        Log("[CapturePhoto] 스트리밍 중지 상태");
                    }

                    _isCaptureRequested = true;
                    Log("[CapturePhoto] _isCaptureRequested = true 설정");
                    LogService.Instance.Info("카메라 촬영 중...");
                    Log("[CapturePhoto] TriggerOnceAsync 호출 중...");
                    
                    await _cameraService.TriggerOnceAsync();
                    
                    LogService.Instance.Success("사진 촬영 완료");
                    Log("[CapturePhoto] TriggerOnceAsync 완료");
                    Log("========================================");
                    Log("=== [CapturePhoto] 사진 촬영 완료 ===");
                    Log("========================================\n");
                }
                catch (Exception ex)
                {
                    LogService.Instance.Error($"사진 촬영 오류: {ex.Message}");
                    Log($"[CapturePhoto] 오류: {ex.Message}");
                }

                // 참고: TriggerOnceAsync를 호출하면 잠시 후 OnCameraFrameReceived가 실행되어 화면이 갱신됩니다.
                return;
            }

            LogService.Instance.Info("카메라 미연결 - 파일 선택 모드");
            Log("[CapturePhoto] 카메라 미연결 - 파일 다이얼로그 표시");
            
            // 파일 다이얼로그로 테스트 이미지 선택
            var testDialog = new OpenFileDialog
            {
                Title = "테스트 이미지 선택",
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.tiff|모든 파일|*.*",
                FilterIndex = 1
            };

            if (testDialog.ShowDialog() == true)
            {
                TestImagePath = testDialog.FileName;
                LogService.Instance.Info($"이미지 파일 선택: {System.IO.Path.GetFileName(TestImagePath)}");
                Log($"[CapturePhoto] 파일 선택됨: {TestImagePath}");
                
                // 선택한 이미지를 카메라 영역에 표시
                try
                {
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(TestImagePath);
                    bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    TestImageDisplay = bitmap;
                    LogService.Instance.Success("이미지 로드 완료");
                    Log("[CapturePhoto] TestImageDisplay 설정됨");
                }
                catch (Exception ex)
                {
                    LogService.Instance.Error($"이미지 로드 오류: {ex.Message}");
                    Log($"[CapturePhoto] 이미지 로드 오류: {ex.Message}");
                    MessageBox.Show($"이미지를 로드할 수 없습니다: {ex.Message}", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // [영상 송출 버튼 명령]
        [RelayCommand]
        private async Task StreamCamera()
        {
            Log("\n========================================");
            Log("=== [StreamCamera] 영상 송출 버튼 클릭 ===");
            Log("========================================");
            
            if (!IsManualMode)
            {
                LogService.Instance.Warning("수동 모드에서만 사용할 수 있습니다.");
                Log("[StreamCamera] 수동 모드 아님 - 취소");
                MessageBox.Show("수동 모드에서만 사용할 수 있습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_cameraService != null && _cameraService.IsConnected)
            {
                Log($"[StreamCamera] 현재 IsStreaming={IsStreaming}");

                // 이전 결과 이미지 초기화 (새로운 촬영이므로)
                ResultImage = null;
                TestImageDisplay = null;
                Log("[CapturePhoto] 이전 결과 이미지 초기화");

                // 토글: 스트리밍이 켜져있으면 끄고, 꺼져있으면 켬
                if (!IsStreaming)
                {
                    LogService.Instance.Info("카메라 스트리밍 시작 중...");
                    Log("[StreamCamera] ★ 스트리밍 시작 모드");
                    try
                    {
                        _cameraService.StartLive();
                        IsStreaming = true;
                        LogService.Instance.Success("카메라 스트리밍 시작 완료");
                        Log($"[StreamCamera] IsStreaming = true (ShowLive={ShowLive}, ShowSnapshot={ShowSnapshot})");
                        Log("========================================");
                        Log("=== [StreamCamera] 스트리밍 시작 완료 ===");
                        Log("========================================\n");
                    }
                    catch (Exception ex)
                    {
                        LogService.Instance.Error($"스트리밍 시작 오류: {ex.Message}");
                        Log($"[StreamCamera] StartLive 오류: {ex.Message}");
                    }
                }
                else
                {
                    LogService.Instance.Info("카메라 스트리밍 중지 중...");
                    Log("[StreamCamera] ★ 스트리밍 중지 모드");
                    try
                    {
                        _cameraService.StopLive();
                        IsStreaming = false;
                        LogService.Instance.Success("카메라 스트리밍 중지 완료");
                        Log($"[StreamCamera] IsStreaming = false");
                        
                        // 스트리밍을 중지하면 현재 LiveImageSource를 스냅샷으로 보관하여 메인에 표시
                        if (LiveImageSource != null)
                        {
                            SnapShotImage = LiveImageSource;
                            LogService.Instance.Info("마지막 프레임을 스냅샷으로 저장");
                            Log($"[StreamCamera] 마지막 프레임을 SnapShotImage로 복사 (ShowSnapshot={ShowSnapshot})");
                        }
                        else
                        {
                            Log("[StreamCamera] LiveImageSource가 null - 복사 안 함");
                        }
                        
                        Log("========================================");
                        Log("=== [StreamCamera] 스트리밍 중지 완료 ===");
                        Log("========================================\n");
                    }
                    catch (Exception ex)
                    {
                        LogService.Instance.Error($"스트리밍 중지 오류: {ex.Message}");
                        Log($"[StreamCamera] StopLive 오류: {ex.Message}");
                    }
                }

                return;
            }

            LogService.Instance.Warning("카메라가 연결되어 있지 않습니다.");
            Log("[StreamCamera] 카메라 미연결");
            MessageBox.Show("카메라가 연결되어 있지 않습니다.", "알림",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // [검사 실행 버튼 명령 - Recipe 기반 검사 실행]
        [RelayCommand]
        private async Task ExecuteInspection()
        {
            var sw = Stopwatch.StartNew();  // 시작
            LogService.Instance.Info("검사 실행을 시작합니다...");

            try
            {
                // 1. 모델/레시피 확인
                if (CurrentRecipe == null || CurrentModel == null)
                {
                    LogService.Instance.Warning("모델 또는 레시피가 선택되지 않았습니다.");
                    MessageBox.Show("먼저 [모델 변경] 메뉴에서 모델과 레시피를 선택하여 적용해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                LogService.Instance.Info($"검사 대상: 모델={CurrentModel.Name}, 레시피={CurrentRecipe.Name}");

                // 2. Recipe의 Info 목록 조회
                LogService.Instance.Info("레시피 검사 항목 조회 중...");
                var infoService = new InfoService();
                var recipeInfos = await infoService.GetInfosByRecipeIdAsync(CurrentRecipe.Id);
                
                if (recipeInfos == null || recipeInfos.Count == 0)
                {
                    LogService.Instance.Warning("레시피에 검사 항목이 없습니다.");
                    MessageBox.Show("선택한 레시피에 검사 항목이 없습니다.\n[모델 수정] 메뉴에서 검사 항목을 추가해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                LogService.Instance.Info($"검사 항목 {recipeInfos.Count}개 발견");

                // 기준 이미지 항목 확인
                var referenceImageInfo = recipeInfos.FirstOrDefault(i => i.InspectionType == "image");
                if (referenceImageInfo == null)
                {
                    LogService.Instance.Warning("레시피에 기준 이미지 항목이 없습니다.");
                    MessageBox.Show("레시피에 기준 이미지 항목이 없습니다.\n[모델 수정] 메뉴에서 기준 이미지를 설정해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                LogService.Instance.Success("기준 이미지 확인 완료");

                // Pattern/Brightness/Sliding 항목 확인
                var hasInspectionItem = recipeInfos.Any(i => 
                    i.InspectionType == "Pattern" || 
                    i.InspectionType == "Brightness" || 
                    i.InspectionType == "brightness" ||
                    i.InspectionType == "Sliding");
                
                if (!hasInspectionItem)
                {
                    LogService.Instance.Warning("레시피에 검사 항목(Pattern, Brightness, Sliding)이 없습니다.");
                    MessageBox.Show("레시피에 검사 항목(Pattern, Brightness, Sliding)이 없습니다.\n[모델 수정] 메뉴에서 검사 항목을 추가해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                LogService.Instance.Success("검사 항목 확인 완료");

                // 3. 테스트 이미지 설정 (수동/자동 모드에 따라)
                string testImageLocalPath = "";
                
                if (IsManualMode)
                {
                    LogService.Instance.Info("수동 모드: 테스트 이미지 준비 중...");
                    // 수동 모드: 카메라 촬영 이미지 우선 사용
                    if (SnapShotImage != null)
                    {
                        LogService.Instance.Info("카메라 촬영 이미지 사용");
                        Log("[ExecuteInspection] SnapShotImage 사용 (카메라 촬영 이미지)");
                        
                        // BitmapSource를 임시 파일로 저장
                        try
                        {
                            testImageLocalPath = SaveBitmapSourceToTempFile(SnapShotImage);
                            LogService.Instance.Success($"이미지 파일 생성 완료: {Path.GetFileName(testImageLocalPath)}");
                            Log($"[ExecuteInspection] 임시 파일 생성: {testImageLocalPath}");
                        }
                        catch (Exception ex)
                        {
                            LogService.Instance.Error($"이미지 저장 오류: {ex.Message}");
                            Log($"[ExecuteInspection] 임시 파일 생성 오류: {ex.Message}");
                            MessageBox.Show($"이미지 저장 오류: {ex.Message}", "오류",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }
                    }
                    else if (!string.IsNullOrEmpty(TestImagePath))
                    {
                        // SnapShotImage가 없으면 파일 경로 사용 (기존 방식)
                        LogService.Instance.Info($"파일 경로 사용: {Path.GetFileName(TestImagePath)}");
                        Log("[ExecuteInspection] TestImagePath 사용 (파일 경로)");
                        testImageLocalPath = TestImagePath;
                    }
                    else
                    {
                        LogService.Instance.Warning("테스트 이미지가 없습니다.");
                        MessageBox.Show("먼저 [사진 촬영] 버튼으로 이미지를 촬영하거나 선택해주세요.", "알림",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
                else if (IsAutoMode)
                {
                    // 자동 모드: 폴더 모니터링 (나중에 구현)
                    // TODO: 나중에 카메라에서 직접 사진을 받아오는 방식으로 변경 예정
                    // TODO: 현재는 임시로 파일 다이얼로그 사용
                    var testDialog = new OpenFileDialog
                    {
                        Title = "테스트 이미지 선택 (자동 모드 - 임시)",
                        Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.tiff|모든 파일|*.*",
                        FilterIndex = 1
                    };

                    if (testDialog.ShowDialog() == true)
                    {
                        testImageLocalPath = testDialog.FileName;
                        TestImagePath = testImageLocalPath;
                    }
                    else
                    {
                        return;
                    }
                }
                else
                {
                    MessageBox.Show("자동 모드 또는 수동 모드를 선택해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 4. 테스트 이미지 서버 업로드
                LogService.Instance.Info("테스트 이미지 서버 업로드 중...");
                var imageUploadService = new ImageUploadService();
                var testUploadResult = await imageUploadService.UploadImageAsync(testImageLocalPath);
                
                if (testUploadResult == null || !testUploadResult.Success)
                {
                    LogService.Instance.Error("테스트 이미지 업로드 실패");
                    MessageBox.Show("테스트 이미지 업로드에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string testServerPath = testUploadResult.FilePath;
                LogService.Instance.Success("이미지 업로드 완료");

                // 5. 검사 실행 (POST /runs API 호출 - DB에 저장됨)
                LogService.Instance.Info("검사 실행 중...");
                var runService = new RunService();
                var runResult = await runService.RunInspectionAsync(CurrentRecipe.Id, testServerPath);

                if (runResult == null)
                {
                    LogService.Instance.Error("검사 실행 실패");
                    MessageBox.Show("검사 실행에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 6. 최종 결과 업데이트 (UI 바인딩용)
                FinalInspectionResult = (runResult.OverallResult == true) ? "OK" : "NG";
                
                // ⭐ Stopwatch 중지 및 ProcessTime 업데이트
                sw.Stop();
                ProcessTime = (int)sw.ElapsedMilliseconds;
                
                if (runResult.OverallResult == true)
                {
                    LogService.Instance.Success($"검사 완료: OK ({ProcessTime}ms)");
                }
                else
                {
                    LogService.Instance.Error($"검사 완료: NG ({ProcessTime}ms)");
                }
                Log($"[ExecuteInspection] 검사 완료: {ProcessTime}ms");

                // 7. 결과 이미지 표시 (API 응답에서 받은 이미지 사용)
                if (!string.IsNullOrEmpty(runResult.ResultImageData))
                {
                    try
                    {
                        LogService.Instance.Info("결과 이미지 처리 중...");
                        // Base64 이미지 데이터를 바이트 배열로 변환
                        var imageBytes = Convert.FromBase64String(runResult.ResultImageData);
                        
                        // BitmapImage로 변환하여 UI에 표시
                        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                        using (var stream = new MemoryStream(imageBytes))
                        {
                            bitmap.BeginInit();
                            bitmap.StreamSource = stream;
                            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                            bitmap.EndInit();
                            bitmap.Freeze();
                        }
                        ResultImage = bitmap;
                        LogService.Instance.Success("결과 이미지 표시 완료");

                    }
                    catch (Exception ex)
                    {
                        LogService.Instance.Error($"결과 이미지 표시 오류: {ex.Message}");
                        Log($"결과 이미지 표시 오류: {ex.Message}");
                    }
                }

                // 8. 통계 데이터 갱신 (검사 실행 후 통계 업데이트)
                LogService.Instance.Info("통계 데이터 갱신 중...");
                await LoadStatisticsAsync();
                LogService.Instance.Info($"통계 업데이트 완료: OK={OkCount}, NG={NgCount}, TOTAL={TotalCount}");

                // 9. Save 항목이 있으면 결과 이미지를 클라이언트에 저장
                var resultImageSaveService = new ResultImageSaveService();
                await resultImageSaveService.SaveResultImageIfNeededAsync(
                    CurrentRecipe.Id,
                    CurrentModel?.Name ?? "UnknownModel",
                    CurrentRecipe?.Name ?? "UnknownRecipe",
                    runResult,
                    testImageLocalPath);

                // 10. 임시 파일 정리 (SnapShotImage에서 생성한 경우)
                if (testImageLocalPath.StartsWith(Path.GetTempPath()))
                {
                    try
                    {
                        File.Delete(testImageLocalPath);
                        Log($"[ExecuteInspection] 임시 파일 삭제: {testImageLocalPath}");
                    }
                    catch (Exception ex)
                    {
                        Log($"[ExecuteInspection] 임시 파일 삭제 오류: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"검사 실행 중 오류 발생: {ex.Message}");
                sw.Stop();
                ProcessTime = (int)sw.ElapsedMilliseconds;
                MessageBox.Show($"검사 실행 중 오류가 발생했습니다: {ex.Message}", "오류",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        /// <summary>
        /// 통계 데이터 로드 (오늘/전체 모드에 따라)
        /// </summary>
        private async Task LoadStatisticsAsync()
        {
            if (ModelId <= 0)
            {
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
                return;
            }

            try
            {
                var summaryService = new SummaryService();
                int okCount = 0;
                int ngCount = 0;

                if (IsTodayMode)
                {
                    // 오늘 모드: 오늘 날짜의 모든 시간대 데이터 합산
                    var today = DateTime.Now.Date;
                    var startHour = today; // 오늘 00:00:00
                    var endHour = today.AddDays(1); // 내일 00:00:00 (오늘 23:59:59까지 포함)

                    var summaries = await summaryService.GetHourlySummariesAsync(ModelId, startHour, endHour);
                    
                    foreach (var summary in summaries)
                    {
                        okCount += summary.OkCount;
                        ngCount += summary.NgCount;
                    }
                }
                else if (IsTotalMode)
                {
                    // 전체 모드: 해당 모델의 모든 데이터 합산
                    // 과거 10년 전부터 현재까지로 설정 (실제로는 모든 데이터)
                    var startHour = DateTime.Now.AddYears(-10);
                    var endHour = DateTime.Now.AddDays(1); // 내일까지 포함

                    var summaries = await summaryService.GetHourlySummariesAsync(ModelId, startHour, endHour);
                    
                    foreach (var summary in summaries)
                    {
                        okCount += summary.OkCount;
                        ngCount += summary.NgCount;
                    }
                }

                // UI 업데이트
                OkCount = okCount;
                NgCount = ngCount;
                TotalCount = okCount + ngCount;

                await LoadRoiNgCountsAsync();
            }
            catch (Exception ex)
            {
                Log($"통계 로드 오류: {ex.Message}");
                // 오류 발생 시 카운트 초기화
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
            }
        }

        /// <summary>
        /// 현재 레시피의 검사(Info)에서 ROI 목록을 수집하여 RoiStatsItems 구성 (패턴/명암/슬라이딩만)
        /// </summary>
        private async Task LoadRoiListAsync()
        {
            if (CurrentRecipe == null)
            {
                Application.Current.Dispatcher.Invoke(() => RoiStatsItems.Clear());
                return;
            }

            try
            {
                var infoService = new InfoService();
                var infos = await infoService.GetInfosByRecipeIdAsync(CurrentRecipe.Id);
                var list = new List<RoiStatsItem>();

                foreach (var info in infos ?? new List<Info>())
                {
                    var typeStr = info.InspectionType?.ToString() ?? "";
                    var typeLower = typeStr.ToLowerInvariant();
                    if (string.Equals(typeLower, "pattern", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = info.GetParams<PatternParams>();
                        foreach (var item in p?.RoiList ?? new List<PatternItem>())
                        {
                            var name = item.Roi?.Name ?? "";
                            if (string.IsNullOrEmpty(name)) continue;
                            list.Add(new RoiStatsItem
                            {
                                InspectionId = info.Id,
                                RoiName = name,
                                InspectionTypeDisplay = "패턴",
                                OkRangeText = $"{item.MinScore:F2} ~ {item.MaxScore:F2}",
                                NgCount = 0
                            });
                        }
                    }
                    else if (string.Equals(typeLower, "brightness", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = info.GetParams<BrightnessParams>();
                        foreach (var item in p?.RoiList ?? new List<BrightnessItem>())
                        {
                            var name = item.Roi?.Name ?? "";
                            if (string.IsNullOrEmpty(name)) continue;
                            list.Add(new RoiStatsItem
                            {
                                InspectionId = info.Id,
                                RoiName = name,
                                InspectionTypeDisplay = "명암",
                                OkRangeText = $"{item.RgbMin:F0} ~ {item.RgbMax:F0}",
                                NgCount = 0
                            });
                        }
                    }
                    else if (string.Equals(typeLower, "sliding", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = info.GetParams<SlidingParams>();
                        foreach (var item in p?.RoiList ?? new List<SlidingItem>())
                        {
                            var name = item.Roi?.Name ?? "";
                            if (string.IsNullOrEmpty(name)) continue;
                            list.Add(new RoiStatsItem
                            {
                                InspectionId = info.Id,
                                RoiName = name,
                                InspectionTypeDisplay = "슬라이딩",
                                OkRangeText = $"{item.MinScore:F2} ~ {item.MaxScore:F2}",
                                NgCount = 0
                            });
                        }
                    }
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    RoiStatsItems.Clear();
                    foreach (var item in list)
                        RoiStatsItems.Add(item);
                });

                if (ModelId > 0)
                    await LoadRoiNgCountsAsync();
            }
            catch (Exception ex)
            {
                Log($"ROI 목록 로드 오류: {ex.Message}");
                Application.Current.Dispatcher.Invoke(() => RoiStatsItems.Clear());
            }
        }

        /// <summary>
        /// 오늘/전체 모드에 맞는 기간으로 ROI별 NG 건수 API 호출 후 RoiStatsItems에 반영
        /// </summary>
        private async Task LoadRoiNgCountsAsync()
        {
            if (ModelId <= 0 || RoiStatsItems.Count == 0) return;

            DateTime startTime;
            DateTime endTime;
            if (IsTodayMode)
            {
                var today = DateTime.Now.Date;
                startTime = today;
                endTime = today.AddDays(1);
            }
            else if (IsTotalMode)
            {
                startTime = DateTime.Now.AddYears(-10);
                endTime = DateTime.Now.AddDays(1);
            }
            else
                return;

            try
            {
                var summaryService = new SummaryService();
                var counts = await summaryService.GetRoiNgCountsAsync(ModelId, startTime, endTime);
                var dict = (counts ?? new List<SummaryService.RoiNgCountDto>())
                    .ToDictionary(x => (x.InspectionId, x.RoiName), x => x.NgCount);

                Application.Current.Dispatcher.Invoke(() =>
                {
                    foreach (var item in RoiStatsItems)
                    {
                        var key = (item.InspectionId, item.RoiName);
                        item.NgCount = dict.TryGetValue(key, out var c) ? c : 0;
                    }
                });
            }
            catch (Exception ex)
            {
                Log($"ROI NG 집계 로드 오류: {ex.Message}");
            }
        }

        // Partial methods called by source-generated ObservableProperty setters
        partial void OnLiveImageSourceChanged(BitmapSource? value)
        {
            Log($"[Property] LiveImageSource 변경됨: {(value != null ? "이미지 있음" : "null")}");
            OnPropertyChanged(nameof(ShowLive));
            OnPropertyChanged(nameof(ShowNoSignal));
            Log($"[Property] ShowLive={ShowLive}, ShowNoSignal={ShowNoSignal}");
        }

        partial void OnSnapShotImageChanged(BitmapSource? value)
        {
            Log($"[Property] SnapShotImage 변경됨: {(value != null ? "이미지 있음" : "null")}");
            OnPropertyChanged(nameof(ShowSnapshot));
            OnPropertyChanged(nameof(ShowNoSignal));
            Log($"[Property] ShowSnapshot={ShowSnapshot}, ShowNoSignal={ShowNoSignal}");
        }

        partial void OnTestImageDisplayChanged(System.Windows.Media.Imaging.BitmapImage? value)
        {
            Log($"[Property] TestImageDisplay 변경됨: {(value != null ? "이미지 있음" : "null")}");
            OnPropertyChanged(nameof(ShowTestImage));
            OnPropertyChanged(nameof(ShowNoSignal));
            Log($"[Property] ShowTestImage={ShowTestImage}, ShowNoSignal={ShowNoSignal}");
        }

        partial void OnResultImageChanged(System.Windows.Media.Imaging.BitmapImage? value)
        {
            Log($"[Property] ResultImage 변경됨: {(value != null ? "이미지 있음" : "null")}");
            
            // ResultImage 변경 시 다른 이미지들의 Visibility도 영향받음
            OnPropertyChanged(nameof(ShowResultImage));
            OnPropertyChanged(nameof(ShowSnapshot));
            OnPropertyChanged(nameof(ShowTestImage));
            OnPropertyChanged(nameof(ShowNoSignal));
            
            Log($"[Property] ShowResultImage={ShowResultImage}, ShowSnapshot={ShowSnapshot}, ShowTestImage={ShowTestImage}, ShowNoSignal={ShowNoSignal}");
        }
    }
}
