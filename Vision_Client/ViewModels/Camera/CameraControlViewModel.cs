using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Helpers.Media;
using Vision_Client.Services.Cameras;
using Vision_Client.Services;
using VisionSystem.Models.Frame;

namespace Vision_Client.ViewModels.Camera
{
    /// <summary>
    /// 카메라 제어 및 이미지 관리를 담당하는 ViewModel
    /// MainInspectionViewModel에서 분리됨
    /// </summary>
    public partial class CameraControlViewModel : ObservableObject, ICameraController
    {
        private readonly ICameraService _cameraService;

        private BitmapSource? _liveImageSource;
        public BitmapSource? LiveImageSource
        {
            get => _liveImageSource;
            private set
            {
                if (SetProperty(ref _liveImageSource, value))
                {
                    OnPropertyChanged(nameof(ShowLive));
                    OnPropertyChanged(nameof(ShowNoSignal));
                }
            }
        }

        private BitmapSource? _snapShotImage;
        public BitmapSource? SnapShotImage
        {
            get => _snapShotImage;
            private set
            {
                if (SetProperty(ref _snapShotImage, value))
                {
                    OnPropertyChanged(nameof(ShowSnapshot));
                    OnPropertyChanged(nameof(ShowNoSignal));
                }
            }
        }

        private BitmapImage? _testImageDisplay;
        public BitmapImage? TestImageDisplay
        {
            get => _testImageDisplay;
            private set
            {
                if (SetProperty(ref _testImageDisplay, value))
                {
                    OnPropertyChanged(nameof(ShowTestImage));
                    OnPropertyChanged(nameof(ShowNoSignal));
                }
            }
        }

        private string _testImagePath = "";
        public string TestImagePath
        {
            get => _testImagePath;
            private set => SetProperty(ref _testImagePath, value);
        }

        private bool _isStreaming = false;
        public bool IsStreaming
        {
            get => _isStreaming;
            private set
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

        // UI Visibility Properties
        public bool ShowLive => IsStreaming && LiveImageSource != null;
        public bool ShowSnapshot => !IsStreaming && SnapShotImage != null;
        public bool ShowTestImage => TestImageDisplay != null;
        public bool ShowNoSignal => !ShowLive && !ShowSnapshot && !ShowTestImage;

        public bool IsConnected => _cameraService?.IsConnected ?? false;

        public CameraControlViewModel(ICameraService cameraService)
        {
            _cameraService = cameraService ?? throw new ArgumentNullException(nameof(cameraService));

            // 카메라 연결 시도
            InitializeCameraAsync();
        }

        private async void InitializeCameraAsync()
        {
            try
            {
                LogService.Instance.Info("카메라 연결 시도 중...");

                if (_cameraService.Connect(""))
                {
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
            }
        }

        /// <summary>
        /// 카메라 프레임 수신 이벤트 핸들러
        /// </summary>
        private void OnCameraFrameReceived(object? sender, VisionFrame frame)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (_isCaptureRequested)
                {
                    try
                    {
                        SnapShotImage = frame.DisplayImage;
                        IsStreaming = false;
                        LogService.Instance.Success("스냅샷 캡처 완료");
                    }
                    finally
                    {
                        _isCaptureRequested = false;
                    }
                    return;
                }

                if (IsStreaming)
                {
                    LiveImageSource = frame.DisplayImage;
                }
            });
        }

        /// <summary>
        /// 사진 촬영 (카메라 또는 파일 선택)
        /// </summary>
        public async Task CapturePhotoAsync()
        {
            LogService.Instance.Info("사진 촬영 시작...");

            // 이전 캡처 이미지 초기화
            ClearCapturedImages();

            // 카메라가 연결되어 있으면 카메라로 촬영
            if (IsConnected)
            {
                await CaptureFromCameraAsync();
            }
            else
            {
                // 카메라 미연결 시 파일 선택
                await LoadImageFromFileAsync();
            }
        }

        /// <summary>
        /// 카메라로 사진 촬영
        /// </summary>
        private async Task CaptureFromCameraAsync()
        {
            try
            {
                // 스트리밍 중이면 중지
                if (IsStreaming)
                {
                    _cameraService.StopLive();
                    IsStreaming = false;
                }

                _isCaptureRequested = true;
                LogService.Instance.Info("카메라 촬영 중...");

                await _cameraService.TriggerOnceAsync();

                LogService.Instance.Success("사진 촬영 완료");
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"사진 촬영 오류: {ex.Message}");
                _isCaptureRequested = false;
            }
        }

        /// <summary>
        /// 파일에서 이미지 로드
        /// </summary>
        private async Task LoadImageFromFileAsync()
        {
            LogService.Instance.Info("카메라 미연결 - 파일 선택 모드");

            var dialog = new OpenFileDialog
            {
                Title = "테스트 이미지 선택",
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.tiff|모든 파일|*.*",
                FilterIndex = 1
            };

            if (dialog.ShowDialog() == true)
            {
                TestImagePath = dialog.FileName;
                LogService.Instance.Info($"이미지 파일 선택: {Path.GetFileName(TestImagePath)}");

                TestImageDisplay = ImageConversionHelper.LoadFromFile(TestImagePath);

                if (TestImageDisplay != null)
                {
                    LogService.Instance.Success("이미지 로드 완료");
                }
                else
                {
                    LogService.Instance.Error("이미지 로드 실패");
                    MessageBox.Show("이미지를 로드할 수 없습니다", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }

            await Task.CompletedTask;
        }

        /// <summary>
        /// 카메라 스트리밍 토글
        /// </summary>
        public async Task ToggleStreamingAsync()
        {
            if (!IsConnected)
            {
                LogService.Instance.Warning("카메라가 연결되어 있지 않습니다.");
                MessageBox.Show("카메라가 연결되어 있지 않습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 이전 캡처 이미지 초기화
            ClearCapturedImages();

            if (!IsStreaming)
            {
                await StartStreamingAsync();
            }
            else
            {
                await StopStreamingAsync();
            }
        }

        /// <summary>
        /// 스트리밍 시작
        /// </summary>
        private async Task StartStreamingAsync()
        {
            try
            {
                LogService.Instance.Info("카메라 스트리밍 시작 중...");
                _cameraService.StartLive();
                IsStreaming = true;
                LogService.Instance.Success("카메라 스트리밍 시작 완료");
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"스트리밍 시작 오류: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        /// <summary>
        /// 스트리밍 중지
        /// </summary>
        private async Task StopStreamingAsync()
        {
            try
            {
                LogService.Instance.Info("카메라 스트리밍 중지 중...");
                _cameraService.StopLive();
                IsStreaming = false;

                // 마지막 프레임을 스냅샷으로 저장
                if (LiveImageSource != null)
                {
                    SnapShotImage = LiveImageSource;
                    LogService.Instance.Info("마지막 프레임을 스냅샷으로 저장");
                }

                LogService.Instance.Success("카메라 스트리밍 중지 완료");
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"스트리밍 중지 오류: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        /// <summary>
        /// 현재 이미지 경로 가져오기 (검사 실행용)
        /// </summary>
        public string? GetCurrentImagePath()
        {
            // 1. 스냅샷이 있으면 임시 파일로 저장하여 반환
            if (SnapShotImage != null)
            {
                try
                {
                    string tempPath = ImageConversionHelper.SaveToTempFile(SnapShotImage);
                    return tempPath;
                }
                catch (Exception ex)
                {
                    LogService.Instance.Error($"이미지 임시 저장 오류: {ex.Message}");
                    return null;
                }
            }

            // 2. 파일에서 로드한 이미지 경로 반환
            if (!string.IsNullOrEmpty(TestImagePath))
            {
                return TestImagePath;
            }

            return null;
        }

        /// <summary>
        /// 현재 이미지의 BitmapSource 가져오기
        /// </summary>
        public BitmapSource? GetCurrentImageSource()
        {
            if (SnapShotImage != null)
                return SnapShotImage;

            if (TestImageDisplay != null)
                return TestImageDisplay;

            if (LiveImageSource != null)
                return LiveImageSource;

            return null;
        }

        /// <summary>
        /// 모든 이미지 초기화
        /// </summary>
        public void ClearImages()
        {
            LiveImageSource = null;
            SnapShotImage = null;
            TestImageDisplay = null;
            TestImagePath = "";
        }

        /// <summary>
        /// 캡처된 이미지만 초기화 (스트리밍 이미지는 유지)
        /// </summary>
        public void ClearCapturedImages()
        {
            SnapShotImage = null;
            TestImageDisplay = null;
            TestImagePath = "";
        }
    }
}
