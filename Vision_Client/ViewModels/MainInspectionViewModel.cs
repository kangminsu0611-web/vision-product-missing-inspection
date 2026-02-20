using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vision_Client.Common.Messages;
using Vision_Client.Models;
using Vision_Client.Models.Domain;
using Vision_Client.Models.UI;
using Vision_Client.Services;
using Vision_Client.Services.Inspection;
using Vision_Client.ViewModels.Camera;
using Vision_Client.ViewModels.Statistics;
using Vision_Client.ViewModels.Domain;
using Vision_Client.Views;
using Vision_Client.Views.Windows;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
        // ========== 의존성 (직접 노출) ==========
        public ICameraController Camera { get; }
        public IStatisticsManager Statistics { get; }
        private readonly InspectionExecutor _inspectionExecutor;

        // ========== UI 상태 프로퍼티 ==========
        [ObservableProperty] private ProductModel? _currentModel;
        [ObservableProperty] private Recipe? _currentRecipe;

        // ========== 모드 프로퍼티 ==========
        [ObservableProperty] private bool _isAutoMode = false;
        [ObservableProperty] private bool _isManualMode = true;

        // ========== 검사 결과 프로퍼티 ==========
        [ObservableProperty] private BitmapImage? _resultImage;
        [ObservableProperty] private int _processTime = 0;
        [ObservableProperty] private string _finalInspectionResult = "OK";

        // ========== 시스템 프로퍼티 ==========
        public string Title { get; } = "VISION INSPECTION SYSTEM";
        [ObservableProperty] private string _currentDateTime = "";

        // ========== Visibility 헬퍼 (ResultImage 조건 추가) ==========
        public bool ShowSnapshot => Camera.ShowSnapshot && ResultImage == null;
        public bool ShowTestImage => Camera.ShowTestImage && ResultImage == null;
        public bool ShowResultImage => ResultImage != null;
        public bool ShowNoSignal => ResultImage == null && !Camera.ShowLive && !Camera.ShowSnapshot && !Camera.ShowTestImage;

        // ========== 로그 ==========
        public ObservableCollection<LogEntry> Logs => LogService.Instance.Logs;

        private DispatcherTimer? _timer;

        // ========== 생성자 ==========
        public MainInspectionViewModel(
            ICameraController? cameraController = null,
            IStatisticsManager? statisticsManager = null,
            InspectionExecutor? inspectionExecutor = null)
        {
            Camera = cameraController ?? MainViewModel.SharedCameraController;
            Statistics = statisticsManager ?? MainViewModel.SharedStatisticsManager;
            _inspectionExecutor = inspectionExecutor ?? new InspectionExecutor();

            // Camera PropertyChanged 구독 (Visibility 업데이트용)
            if (Camera is INotifyPropertyChanged notify)
            {
                notify.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(ICameraController.ShowLive) ||
                        e.PropertyName == nameof(ICameraController.ShowSnapshot) ||
                        e.PropertyName == nameof(ICameraController.ShowTestImage))
                    {
                        OnPropertyChanged(nameof(ShowSnapshot));
                        OnPropertyChanged(nameof(ShowTestImage));
                        OnPropertyChanged(nameof(ShowNoSignal));
                    }
                };
            }

            InitializeTimer();
            SubscribeToMessages();

            LogService.Instance.Info("시스템 초기화 완료");
        }

        private void InitializeTimer()
        {
            UpdateDateTime();
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _timer.Tick += (s, e) => UpdateDateTime();
            _timer.Start();
        }

        private void SubscribeToMessages()
        {
            WeakReferenceMessenger.Default.Register<MainInspectionViewModel, RecipeSelectedMessage>(this, (r, m) =>
            {
                if (m.Value != null)
                {
                    r.CurrentRecipe = m.Value;

                    if (m.Model != null)
                    {
                        r.CurrentModel = m.Model;
                        r.Statistics.ModelId = m.Model.Id;
                    }
                    else if (m.Value.ModelId > 0)
                    {
                        r.Statistics.ModelId = m.Value.ModelId;
                    }

                    _ = r.Statistics.LoadRoiListAsync(m.Value);
                }
            });
        }

        private void UpdateDateTime()
        {
            CurrentDateTime = DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        }

        public void Cleanup()
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer.Tick -= (s, e) => UpdateDateTime();
                _timer = null;
            }
        }

        // ========== 모드 전환 핸들러 ==========
        partial void OnIsAutoModeChanged(bool value)
        {
            if (value) IsManualMode = false;
        }

        partial void OnIsManualModeChanged(bool value)
        {
            if (value) IsAutoMode = false;
        }

        partial void OnResultImageChanged(BitmapImage? value)
        {
            OnPropertyChanged(nameof(ShowResultImage));
            OnPropertyChanged(nameof(ShowSnapshot));
            OnPropertyChanged(nameof(ShowTestImage));
            OnPropertyChanged(nameof(ShowNoSignal));
        }

        // ========== 명령 (Commands) ==========
        [RelayCommand]
        private async Task OpenWorkChangeWindow()
        {
            try
            {
                var workChangeVM = new WorkChangeViewModel();
                await workChangeVM.ProductVM.LoadDataAsync();

                var workChangeWindow = new WorkChangeView
                {
                    DataContext = workChangeVM
                };
                workChangeWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"모델 변경 창을 여는 중 오류가 발생했습니다: {ex.Message}");
            }
        }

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

                var workEditWindow = new WorkEditView
                {
                    DataContext = workEditVM
                };
                workEditWindow.Show();
            }
            catch
            {
                MessageBox.Show("모델 수정 창을 여는 중 오류가 발생했습니다.");
            }
        }

        [RelayCommand]
        private async Task CapturePhoto()
        {
            if (!IsManualMode)
            {
                MessageBox.Show("수동 모드에서만 사용할 수 있습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ResultImage = null;
            await Camera.CapturePhotoAsync();
        }

        [RelayCommand]
        private async Task StreamCamera()
        {
            if (!IsManualMode)
            {
                LogService.Instance.Warning("수동 모드에서만 사용할 수 있습니다.");
                MessageBox.Show("수동 모드에서만 사용할 수 있습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ResultImage = null;
            await Camera.ToggleStreamingAsync();
        }

        [RelayCommand]
        private async Task ExecuteInspection()
        {
            LogService.Instance.Info("검사 실행을 시작합니다...");

            try
            {
                if (CurrentRecipe == null || CurrentModel == null)
                {
                    LogService.Instance.Warning("모델 또는 레시피가 선택되지 않았습니다.");
                    MessageBox.Show("먼저 [모델 변경] 메뉴에서 모델과 레시피를 선택하여 적용해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string? testImagePath = GetTestImagePath();
                if (testImagePath == null) return;

                var result = await _inspectionExecutor.ExecuteAsync(CurrentRecipe, CurrentModel, testImagePath);

                if (!result.IsSuccess)
                {
                    MessageBox.Show($"검사 실행 중 오류가 발생했습니다: {result.ErrorMessage}", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                FinalInspectionResult = result.Result;
                ResultImage = result.ResultImage;
                ProcessTime = result.ProcessTimeMs;

                // ✅ UI 스레드에서 통계 업데이트 및 바인딩 갱신
                await Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    LogService.Instance.Info("통계 데이터 갱신 중...");
                    await Statistics.LoadStatisticsAsync();
                    
                    // ✅ Statistics의 하위 프로퍼티 변경 알림 (명시적)
                    OnPropertyChanged(nameof(Statistics));
                    
                    LogService.Instance.Info($"통계 업데이트 완료: OK={Statistics.OkCount}, NG={Statistics.NgCount}, TOTAL={Statistics.TotalCount}");
                });
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"검사 실행 중 예외 발생: {ex.Message}");
                MessageBox.Show($"검사 실행 중 오류가 발생했습니다: {ex.Message}", "오류",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string? GetTestImagePath()
        {
            if (IsManualMode)
            {
                LogService.Instance.Info("수동 모드: 테스트 이미지 준비 중...");
                var path = Camera.GetCurrentImagePath();

                if (string.IsNullOrEmpty(path))
                {
                    LogService.Instance.Warning("테스트 이미지가 없습니다.");
                    MessageBox.Show("먼저 [사진 촬영] 버튼으로 이미지를 촬영하거나 선택해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }

                LogService.Instance.Success($"이미지 준비 완료: {Path.GetFileName(path)}");
                return path;
            }
            else if (IsAutoMode)
            {
                MessageBox.Show("자동 모드는 아직 구현되지 않았습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return null;
            }
            else
            {
                MessageBox.Show("자동 모드 또는 수동 모드를 선택해주세요.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
        }
    }
}
