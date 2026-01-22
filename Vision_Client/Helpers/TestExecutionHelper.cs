using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Common;
using Vision_Client.Services;

namespace Vision_Client.Helpers
{
    /// <summary>
    /// 테스트 실행 관련 공통 기능을 제공하는 Helper 클래스
    /// </summary>
    public partial class TestExecutionHelper : ObservableObject
    {
        private readonly ImageUploadService _imageUploadService = new ImageUploadService();

        // 뷰 모드: Settings(설정) 또는 Results(결과)
        [ObservableProperty]
        private bool _isResultViewMode = false;

        // 이미지 리스트 (폴더 열기 또는 카메라 취득으로 추가된 이미지들)
        [ObservableProperty]
        private ObservableCollection<ImageItem> _imageList = new();

        [ObservableProperty]
        private ImageItem? _selectedImageItem;

        // 결과 뷰에 표시할 현재 이미지
        [ObservableProperty]
        private BitmapSource? _currentDisplayImage;

        // 검사 실행 중 상태
        [ObservableProperty]
        private bool _isInspectionRunning = false;

        // 검사 결과 이미지 목록
        [ObservableProperty]
        private ObservableCollection<BitmapSource> _resultImages = new();

        // 현재 표시 중인 결과 이미지 인덱스
        [ObservableProperty]
        private int _currentResultImageIndex = -1;

        /// <summary>
        /// 테스트 실행 모드 진입
        /// </summary>
        public void EnterTestMode()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsResultViewMode = true;
            });
        }

        /// <summary>
        /// 설정 모드로 복귀 (데이터 초기화)
        /// </summary>
        [RelayCommand]
        public void BackToSettings()
        {
            ResultImages.Clear();
            CurrentResultImageIndex = -1;
            CurrentDisplayImage = null;
            ImageList.Clear();
            SelectedImageItem = null;
            IsResultViewMode = false;
        }

        /// <summary>
        /// 결과 이미지 이전 버튼
        /// </summary>
        [RelayCommand]
        public void PreviousResultImage()
        {
            if (ResultImages == null || ResultImages.Count == 0) return;

            if (CurrentResultImageIndex > 0)
            {
                CurrentResultImageIndex--;
                CurrentDisplayImage = ResultImages[CurrentResultImageIndex];
            }
        }

        /// <summary>
        /// 결과 이미지 다음 버튼
        /// </summary>
        [RelayCommand]
        public void NextResultImage()
        {
            if (ResultImages == null || ResultImages.Count == 0) return;

            if (CurrentResultImageIndex < ResultImages.Count - 1)
            {
                CurrentResultImageIndex++;
                CurrentDisplayImage = ResultImages[CurrentResultImageIndex];
            }
        }

        /// <summary>
        /// 선택된 이미지 변경 시 처리
        /// </summary>
        partial void OnSelectedImageItemChanged(ImageItem? value)
        {
            // 결과 모드이고 결과 이미지가 있으면 원본 이미지로 전환하지 않음
            if (IsResultViewMode && ResultImages != null && ResultImages.Count > 0)
            {
                return;
            }

            if (value != null && !string.IsNullOrEmpty(value.FilePath) && value.FilePath != "Camera_Capture")
            {
                try
                {
                    if (System.IO.File.Exists(value.FilePath))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.UriSource = new Uri(value.FilePath, UriKind.Absolute);
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.EndInit();
                        bitmap.Freeze();
                        CurrentDisplayImage = bitmap;
                    }
                    else
                    {
                        CurrentDisplayImage = null;
                    }
                }
                catch
                {
                    CurrentDisplayImage = null;
                }
            }
            else
            {
                CurrentDisplayImage = null;
            }
        }

        /// <summary>
        /// 로컬 이미지 경로를 서버 경로로 변환 (업로드 포함)
        /// </summary>
        public async Task<string?> ConvertToServerPathAsync(string? localPath, string? fileName)
        {
            if (string.IsNullOrEmpty(localPath) ||
                localPath.StartsWith("http://") ||
                localPath.StartsWith("https://") ||
                localPath.StartsWith("/app/images/") ||
                localPath == "Camera_Capture")
            {
                return localPath;
            }

            if (!System.IO.File.Exists(localPath))
            {
                return null;
            }

            try
            {
                var uploadResult = await _imageUploadService.UploadImageAsync(localPath);
                if (uploadResult != null && !string.IsNullOrEmpty(uploadResult.FilePath))
                {
                    // 서버 경로로 변환 (/app/images/... 형식)
                    if (uploadResult.FilePath.StartsWith("http://") || uploadResult.FilePath.StartsWith("https://"))
                    {
                        var uri = new Uri(uploadResult.FilePath);
                        var serverPath = uri.AbsolutePath;
                        if (serverPath.StartsWith("/images/"))
                        {
                            serverPath = "/app" + serverPath;
                        }
                        return serverPath;
                    }
                    else if (!uploadResult.FilePath.StartsWith("/app/images/"))
                    {
                        var fileNameOnly = System.IO.Path.GetFileName(uploadResult.FilePath);
                        return $"/app/images/{fileNameOnly}";
                    }
                    else
                    {
                        return uploadResult.FilePath;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"이미지 업로드 실패 ({fileName}): {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// 결과 이미지 경로에서 BitmapSource 로드
        /// </summary>
        public async Task<BitmapSource?> LoadResultImageAsync(string resultImagePath)
        {
            if (string.IsNullOrEmpty(resultImagePath))
            {
                return null;
            }

            try
            {
                BitmapImage? bitmap = null;

                // 서버 경로인 경우 HTTP로 다운로드
                if (resultImagePath.StartsWith("http://") || resultImagePath.StartsWith("https://"))
                {
                    using (var client = new HttpClient())
                    {
                        var imageBytes = await client.GetByteArrayAsync(resultImagePath);
                        using (var ms = new MemoryStream(imageBytes))
                        {
                            bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.StreamSource = ms;
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.EndInit();
                            bitmap.Freeze();
                        }
                    }
                }
                else if (resultImagePath.StartsWith("/app/images/"))
                {
                    // Docker 컨테이너 내부 경로인 경우 HTTP로 다운로드
                    var fileName = System.IO.Path.GetFileName(resultImagePath);
                    var imageUrl = $"{Constants.ApiBaseUrl}/images/{fileName}";
                    using (var client = new HttpClient())
                    {
                        var imageBytes = await client.GetByteArrayAsync(imageUrl);
                        using (var ms = new MemoryStream(imageBytes))
                        {
                            bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.StreamSource = ms;
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.EndInit();
                            bitmap.Freeze();
                        }
                    }
                }
                else
                {
                    // 로컬 파일 경로인 경우
                    if (System.IO.File.Exists(resultImagePath))
                    {
                        bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.UriSource = new Uri(resultImagePath, UriKind.Absolute);
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.EndInit();
                        bitmap.Freeze();
                    }
                }

                return bitmap;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"결과 이미지 로드 실패: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 유효한 이미지 목록 필터링
        /// </summary>
        public System.Collections.Generic.List<ImageItem> GetValidImages()
        {
            return ImageList.Where(img =>
                img != null &&
                !string.IsNullOrEmpty(img.FilePath) &&
                img.FilePath != "Camera_Capture" &&
                System.IO.File.Exists(img.FilePath)
            ).ToList();
        }

        /// <summary>
        /// 검사 완료 후 첫 번째 결과 이미지 표시
        /// </summary>
        public void ShowFirstResultImage()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (ResultImages.Count > 0)
                {
                    CurrentResultImageIndex = 0;
                    CurrentDisplayImage = ResultImages[0];
                }
            });
        }

        /// <summary>
        /// 결과 이미지 목록 초기화
        /// </summary>
        public void ClearResultImages()
        {
            ResultImages.Clear();
            CurrentResultImageIndex = -1;
        }

        /// <summary>
        /// 이미지 아이템 클래스
        /// </summary>
        public class ImageItem : ObservableObject
        {
            private string? _filePath;
            private string? _fileName;
            private BitmapSource? _thumbnail;
            private DateTime _addedTime;

            public string? FilePath
            {
                get => _filePath;
                set => SetProperty(ref _filePath, value);
            }

            public string? FileName
            {
                get => _fileName;
                set => SetProperty(ref _fileName, value);
            }

            public BitmapSource? Thumbnail
            {
                get => _thumbnail;
                set => SetProperty(ref _thumbnail, value);
            }

            public DateTime AddedTime
            {
                get => _addedTime;
                set => SetProperty(ref _addedTime, value);
            }
        }
    }
}
