using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Vision_Client.ViewModels;
using Vision_Client.ViewModels.InspectionSettings;
using VisionSystem.Models.Frame;
using VisionSystem.Services.Interfaces;

namespace Vision_Client.Helpers
{
    /// <summary>
    /// 테스트 실행 뷰 관련 공통 이벤트 핸들러 헬퍼 클래스
    /// </summary>
    public static class TestExecutionViewHelper
    {
        /// <summary>
        /// 공유 카메라 서비스 가져오기 (MainViewModel.SharedCameraService 사용)
        /// </summary>
        private static ICameraService GetCameraService()
        {
            return MainViewModel.SharedCameraService;
        }

        /// <summary>
        /// 카메라 취득 버튼 클릭 처리 (비동기)
        /// </summary>
        public static async Task HandleCaptureCameraAsync(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            var (filePath, thumbnail) = await CaptureImageFromCameraAsync();
            
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                var imageItem = new TestExecutionHelper.ImageItem
                {
                    FilePath = filePath,
                    FileName = $"카메라_취득_{DateTime.Now:yyyyMMdd_HHmmss}.jpg",
                    Thumbnail = thumbnail,
                    AddedTime = DateTime.Now
                };

                viewModel.ImageList.Add(imageItem);
                viewModel.SelectedImageItem = imageItem;
            }
        }

        public static async Task HandleCaptureCameraAsync(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            var (filePath, thumbnail) = await CaptureImageFromCameraAsync();
            
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                var imageItem = new TestExecutionHelper.ImageItem
                {
                    FilePath = filePath,
                    FileName = $"카메라_취득_{DateTime.Now:yyyyMMdd_HHmmss}.jpg",
                    Thumbnail = thumbnail,
                    AddedTime = DateTime.Now
                };

                viewModel.ImageList.Add(imageItem);
                viewModel.SelectedImageItem = imageItem;
            }
        }

        /// <summary>
        /// 동기 메서드 (하위 호환성 유지)
        /// </summary>
        public static void HandleCaptureCamera(PatternInspectionViewModel viewModel)
        {
            _ = HandleCaptureCameraAsync(viewModel);
        }

        public static void HandleCaptureCamera(BrightnessInspectionViewModel viewModel)
        {
            _ = HandleCaptureCameraAsync(viewModel);
        }

        /// <summary>
        /// 카메라에서 이미지 촬영
        /// </summary>
        private static async Task<(string? filePath, BitmapSource? thumbnail)> CaptureImageFromCameraAsync()
        {
            var cameraService = GetCameraService();

            // 카메라 연결 확인
            if (!cameraService.IsConnected)
            {
                // 카메라 연결 시도
                var cameras = cameraService.EnumerateCameras();
                if (cameras == null || cameras.Count == 0)
                {
                    MessageBox.Show("연결된 카메라가 없습니다.\n카메라를 연결한 후 다시 시도해주세요.", 
                        "카메라 연결 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return (null, null);
                }

                // 첫 번째 카메라에 연결
                if (!cameraService.Connect(cameras[0]))
                {
                    MessageBox.Show("카메라 연결에 실패했습니다.\n카메라 상태를 확인해주세요.", 
                        "카메라 연결 오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    return (null, null);
                }
            }

            try
            {
                // 임시 파일 경로 생성
                string tempFolder = Path.Combine(Path.GetTempPath(), "VisionInspection", "TestImages");
                Directory.CreateDirectory(tempFolder);
                string tempFilePath = Path.Combine(tempFolder, $"capture_{DateTime.Now:yyyyMMdd_HHmmss_fff}.jpg");

                // 카메라 이벤트 구독 (한 번만)
                BitmapSource? capturedImage = null;
                var tcs = new TaskCompletionSource<BitmapSource?>();
                EventHandler<VisionFrame>? handler = null;

                handler = (sender, frame) =>
                {
                    try
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            capturedImage = frame.DisplayImage;
                            tcs.TrySetResult(capturedImage);
                        });
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                    finally
                    {
                        if (handler != null)
                        {
                            cameraService.FrameCaptured -= handler;
                        }
                    }
                };

                cameraService.FrameCaptured += handler;

                // 단일 촬영 요청
                await cameraService.TriggerOnceAsync();

                // 프레임 수신 대기 (최대 10초)
                var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(10000));

                if (completedTask != tcs.Task)
                {
                    cameraService.FrameCaptured -= handler;
                    MessageBox.Show("사진 촬영 타임아웃이 발생했습니다.\n카메라 상태를 확인해주세요.", 
                        "촬영 오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    return (null, null);
                }

                capturedImage = await tcs.Task;

                if (capturedImage == null)
                {
                    MessageBox.Show("이미지 촬영에 실패했습니다.", "촬영 오류", 
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return (null, null);
                }

                // BitmapSource를 JPEG 파일로 저장
                SaveBitmapSourceToFile(capturedImage, tempFilePath);

                // 썸네일 생성
                var thumbnail = CreateThumbnail(capturedImage, 120);

                return (tempFilePath, thumbnail);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"사진 촬영 중 오류가 발생했습니다:\n{ex.Message}", 
                    "촬영 오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return (null, null);
            }
        }

        /// <summary>
        /// BitmapSource를 JPEG 파일로 저장
        /// </summary>
        private static void SaveBitmapSourceToFile(BitmapSource source, string filePath)
        {
            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                var encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = 95;
                encoder.Frames.Add(BitmapFrame.Create(source));
                encoder.Save(fileStream);
            }
        }

        /// <summary>
        /// 썸네일 생성
        /// </summary>
        private static BitmapSource? CreateThumbnail(BitmapSource source, int maxSize)
        {
            try
            {
                double scale = Math.Min((double)maxSize / source.PixelWidth, (double)maxSize / source.PixelHeight);
                var thumbnail = new TransformedBitmap(source, new System.Windows.Media.ScaleTransform(scale, scale));
                thumbnail.Freeze();
                return thumbnail;
            }
            catch
            {
                return null;
            }
        }

        public static void HandleCaptureCamera(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // TODO: 카메라 취득 기능 구현
            // 임시로 테스트 이미지 추가
            var testImage = new TestExecutionHelper.ImageItem
            {
                FilePath = "Camera_Capture",
                FileName = $"카메라_취득_{DateTime.Now:yyyyMMdd_HHmmss}.jpg",
                AddedTime = DateTime.Now
            };

            // TODO: 실제 카메라 이미지로 교체
            viewModel.ImageList.Add(testImage);
        }

        /// <summary>
        /// 폴더 열기 버튼 클릭 처리
        /// </summary>
        public static void HandleOpenFolder(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null)
            {
                MessageBox.Show("ViewModel이 연결되지 않았습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var openFileDialog = new OpenFileDialog
            {
                Title = "이미지 파일 선택 (다중 선택 가능)",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|All Files|*.*",
                Multiselect = true // 여러 파일 선택 가능
            };

            if (openFileDialog.ShowDialog() == true)
            {
                int successCount = 0;
                int skipCount = 0;
                int errorCount = 0;

                foreach (var filePath in openFileDialog.FileNames)
                {
                    try
                    {
                        // 파일 존재 확인
                        if (!System.IO.File.Exists(filePath))
                        {
                            errorCount++;
                            continue;
                        }

                        // 중복 체크 (같은 경로의 파일이 이미 리스트에 있는지 확인)
                        if (viewModel.ImageList.Any(item => item.FilePath == filePath))
                        {
                            skipCount++;
                            continue;
                        }

                        var fileName = System.IO.Path.GetFileName(filePath);
                        var thumbnail = LoadThumbnail(filePath);

                        var imageItem = new TestExecutionHelper.ImageItem
                        {
                            FilePath = filePath,
                            FileName = fileName,
                            Thumbnail = thumbnail,
                            AddedTime = DateTime.Now
                        };

                        viewModel.ImageList.Add(imageItem);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        errorCount++;
                        var fileName = System.IO.Path.GetFileName(filePath);
                        MessageBox.Show($"이미지 로드 실패: {fileName}\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }

                // 결과 요약 메시지 (선택적)
                if (openFileDialog.FileNames.Length > 1)
                {
                    string message = $"추가 완료: {successCount}개";
                    if (skipCount > 0) message += $", 중복 건너뜀: {skipCount}개";
                    if (errorCount > 0) message += $", 실패: {errorCount}개";

                    if (skipCount > 0 || errorCount > 0)
                    {
                        MessageBox.Show(message, "파일 추가 결과", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
        }

        public static void HandleOpenFolder(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null)
            {
                MessageBox.Show("ViewModel이 연결되지 않았습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var openFileDialog = new OpenFileDialog
            {
                Title = "이미지 파일 선택 (다중 선택 가능)",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|All Files|*.*",
                Multiselect = true // 여러 파일 선택 가능
            };

            if (openFileDialog.ShowDialog() == true)
            {
                int successCount = 0;
                int skipCount = 0;
                int errorCount = 0;

                foreach (var filePath in openFileDialog.FileNames)
                {
                    try
                    {
                        // 파일 존재 확인
                        if (!System.IO.File.Exists(filePath))
                        {
                            errorCount++;
                            continue;
                        }

                        // 중복 체크 (같은 경로의 파일이 이미 리스트에 있는지 확인)
                        if (viewModel.ImageList.Any(item => item.FilePath == filePath))
                        {
                            skipCount++;
                            continue;
                        }

                        var fileName = System.IO.Path.GetFileName(filePath);
                        var thumbnail = LoadThumbnail(filePath);

                        var imageItem = new TestExecutionHelper.ImageItem
                        {
                            FilePath = filePath,
                            FileName = fileName,
                            Thumbnail = thumbnail,
                            AddedTime = DateTime.Now
                        };

                        viewModel.ImageList.Add(imageItem);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        errorCount++;
                        var fileName = System.IO.Path.GetFileName(filePath);
                        MessageBox.Show($"이미지 로드 실패: {fileName}\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }

                // 결과 요약 메시지 (선택적)
                if (openFileDialog.FileNames.Length > 1)
                {
                    string message = $"추가 완료: {successCount}개";
                    if (skipCount > 0) message += $", 중복 건너뜀: {skipCount}개";
                    if (errorCount > 0) message += $", 실패: {errorCount}개";

                    if (skipCount > 0 || errorCount > 0)
                    {
                        MessageBox.Show(message, "파일 추가 결과", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
        }

        public static void HandleOpenFolder(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null)
            {
                MessageBox.Show("ViewModel이 연결되지 않았습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var openFileDialog = new OpenFileDialog
            {
                Title = "이미지 파일 선택 (다중 선택 가능)",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|All Files|*.*",
                Multiselect = true // 여러 파일 선택 가능
            };

            if (openFileDialog.ShowDialog() == true)
            {
                int successCount = 0;
                int skipCount = 0;
                int errorCount = 0;

                foreach (var filePath in openFileDialog.FileNames)
                {
                    try
                    {
                        // 파일 존재 확인
                        if (!System.IO.File.Exists(filePath))
                        {
                            errorCount++;
                            continue;
                        }

                        // 중복 체크 (같은 경로의 파일이 이미 리스트에 있는지 확인)
                        if (viewModel.ImageList.Any(item => item.FilePath == filePath))
                        {
                            skipCount++;
                            continue;
                        }

                        var fileName = System.IO.Path.GetFileName(filePath);
                        var thumbnail = LoadThumbnail(filePath);

                        var imageItem = new TestExecutionHelper.ImageItem
                        {
                            FilePath = filePath,
                            FileName = fileName,
                            Thumbnail = thumbnail,
                            AddedTime = DateTime.Now
                        };

                        viewModel.ImageList.Add(imageItem);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        errorCount++;
                        var fileName = System.IO.Path.GetFileName(filePath);
                        MessageBox.Show($"이미지 로드 실패: {fileName}\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }

                // 결과 요약 메시지 (선택적)
                if (openFileDialog.FileNames.Length > 1)
                {
                    string message = $"추가 완료: {successCount}개";
                    if (skipCount > 0) message += $", 중복 건너뜀: {skipCount}개";
                    if (errorCount > 0) message += $", 실패: {errorCount}개";

                    if (skipCount > 0 || errorCount > 0)
                    {
                        MessageBox.Show(message, "파일 추가 결과", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
        }

        /// <summary>
        /// 썸네일 이미지 로드
        /// </summary>
        public static BitmapSource? LoadThumbnail(string filePath)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
                bitmap.DecodePixelWidth = 120; // 썸네일 크기
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 검사 실행 버튼 클릭 처리
        /// </summary>
        public static async System.Threading.Tasks.Task HandleRunInspection(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // ViewModel의 검사 실행 명령 실행
            if (viewModel.RunInspectionCommand.CanExecute(null))
            {
                await viewModel.RunInspectionCommand.ExecuteAsync(null);
            }
        }

        public static async System.Threading.Tasks.Task HandleRunInspection(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // ViewModel의 검사 실행 명령 실행
            if (viewModel.RunInspectionCommand.CanExecute(null))
            {
                await viewModel.RunInspectionCommand.ExecuteAsync(null);
            }
        }

        public static async System.Threading.Tasks.Task HandleRunInspection(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // ViewModel의 검사 실행 명령 실행
            if (viewModel.RunInspectionCommand.CanExecute(null))
            {
                await viewModel.RunInspectionCommand.ExecuteAsync(null);
            }
        }

        /// <summary>
        /// 이전 이미지 버튼 클릭 처리
        /// </summary>
        public static void HandlePreviousImage(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // 결과 뷰 모드이고 결과 이미지가 있으면 결과 이미지 네비게이션
            if (viewModel.IsResultViewMode && viewModel.ResultImages != null && viewModel.ResultImages.Count > 0)
            {
                if (viewModel.PreviousResultImageCommand.CanExecute(null))
                {
                    viewModel.PreviousResultImageCommand.Execute(null);
                }
            }
            else
            {
                // 원본 이미지 목록 네비게이션
                if (viewModel.ImageList == null || viewModel.ImageList.Count == 0) return;

                var selectedItem = viewModel.SelectedImageItem;
                if (selectedItem == null)
                {
                    if (viewModel.ImageList.Count > 0)
                    {
                        viewModel.SelectedImageItem = viewModel.ImageList[0];
                    }
                    return;
                }

                int currentIndex = viewModel.ImageList.IndexOf(selectedItem);
                if (currentIndex > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[currentIndex - 1];
                }
                else if (currentIndex == -1 && viewModel.ImageList.Count > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[0];
                }
            }
        }

        public static void HandlePreviousImage(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // 결과 뷰 모드이고 결과 이미지가 있으면 결과 이미지 네비게이션
            if (viewModel.IsResultViewMode && viewModel.ResultImages != null && viewModel.ResultImages.Count > 0)
            {
                if (viewModel.PreviousResultImageCommand.CanExecute(null))
                {
                    viewModel.PreviousResultImageCommand.Execute(null);
                }
            }
            else
            {
                // 원본 이미지 목록 네비게이션
                if (viewModel.ImageList == null || viewModel.ImageList.Count == 0) return;

                var selectedItem = viewModel.SelectedImageItem;
                if (selectedItem == null)
                {
                    if (viewModel.ImageList.Count > 0)
                    {
                        viewModel.SelectedImageItem = viewModel.ImageList[0];
                    }
                    return;
                }

                int currentIndex = viewModel.ImageList.IndexOf(selectedItem);
                if (currentIndex > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[currentIndex - 1];
                }
                else if (currentIndex == -1 && viewModel.ImageList.Count > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[0];
                }
            }
        }

        public static void HandlePreviousImage(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // 결과 뷰 모드이고 결과 이미지가 있으면 결과 이미지 네비게이션
            if (viewModel.IsResultViewMode && viewModel.ResultImages != null && viewModel.ResultImages.Count > 0)
            {
                if (viewModel.PreviousResultImageCommand.CanExecute(null))
                {
                    viewModel.PreviousResultImageCommand.Execute(null);
                }
            }
            else
            {
                // 원본 이미지 목록 네비게이션
                if (viewModel.ImageList == null || viewModel.ImageList.Count == 0) return;

                var selectedItem = viewModel.SelectedImageItem;
                if (selectedItem == null)
                {
                    if (viewModel.ImageList.Count > 0)
                    {
                        viewModel.SelectedImageItem = viewModel.ImageList[0];
                    }
                    return;
                }

                int currentIndex = viewModel.ImageList.IndexOf(selectedItem);
                if (currentIndex > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[currentIndex - 1];
                }
                else if (currentIndex == -1 && viewModel.ImageList.Count > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[0];
                }
            }
        }

        /// <summary>
        /// 다음 이미지 버튼 클릭 처리
        /// </summary>
        public static void HandleNextImage(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // 결과 뷰 모드이고 결과 이미지가 있으면 결과 이미지 네비게이션
            if (viewModel.IsResultViewMode && viewModel.ResultImages != null && viewModel.ResultImages.Count > 0)
            {
                if (viewModel.NextResultImageCommand.CanExecute(null))
                {
                    viewModel.NextResultImageCommand.Execute(null);
                }
            }
            else
            {
                // 원본 이미지 목록 네비게이션
                if (viewModel.ImageList == null || viewModel.ImageList.Count == 0) return;

                var selectedItem = viewModel.SelectedImageItem;
                if (selectedItem == null)
                {
                    if (viewModel.ImageList.Count > 0)
                    {
                        viewModel.SelectedImageItem = viewModel.ImageList[0];
                    }
                    return;
                }

                int currentIndex = viewModel.ImageList.IndexOf(selectedItem);
                if (currentIndex >= 0 && currentIndex < viewModel.ImageList.Count - 1)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[currentIndex + 1];
                }
                else if (currentIndex == -1 && viewModel.ImageList.Count > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[0];
                }
            }
        }

        public static void HandleNextImage(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // 결과 뷰 모드이고 결과 이미지가 있으면 결과 이미지 네비게이션
            if (viewModel.IsResultViewMode && viewModel.ResultImages != null && viewModel.ResultImages.Count > 0)
            {
                if (viewModel.NextResultImageCommand.CanExecute(null))
                {
                    viewModel.NextResultImageCommand.Execute(null);
                }
            }
            else
            {
                // 원본 이미지 목록 네비게이션
                if (viewModel.ImageList == null || viewModel.ImageList.Count == 0) return;

                var selectedItem = viewModel.SelectedImageItem;
                if (selectedItem == null)
                {
                    if (viewModel.ImageList.Count > 0)
                    {
                        viewModel.SelectedImageItem = viewModel.ImageList[0];
                    }
                    return;
                }

                int currentIndex = viewModel.ImageList.IndexOf(selectedItem);
                if (currentIndex >= 0 && currentIndex < viewModel.ImageList.Count - 1)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[currentIndex + 1];
                }
                else if (currentIndex == -1 && viewModel.ImageList.Count > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[0];
                }
            }
        }

        public static void HandleNextImage(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null) return;

            // 결과 뷰 모드이고 결과 이미지가 있으면 결과 이미지 네비게이션
            if (viewModel.IsResultViewMode && viewModel.ResultImages != null && viewModel.ResultImages.Count > 0)
            {
                if (viewModel.NextResultImageCommand.CanExecute(null))
                {
                    viewModel.NextResultImageCommand.Execute(null);
                }
            }
            else
            {
                // 원본 이미지 목록 네비게이션
                if (viewModel.ImageList == null || viewModel.ImageList.Count == 0) return;

                var selectedItem = viewModel.SelectedImageItem;
                if (selectedItem == null)
                {
                    if (viewModel.ImageList.Count > 0)
                    {
                        viewModel.SelectedImageItem = viewModel.ImageList[0];
                    }
                    return;
                }

                int currentIndex = viewModel.ImageList.IndexOf(selectedItem);
                if (currentIndex >= 0 && currentIndex < viewModel.ImageList.Count - 1)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[currentIndex + 1];
                }
                else if (currentIndex == -1 && viewModel.ImageList.Count > 0)
                {
                    viewModel.SelectedImageItem = viewModel.ImageList[0];
                }
            }
        }

        /// <summary>
        /// 선택된 이미지 삭제 버튼 클릭 처리
        /// </summary>
        public static void HandleDeleteSelectedImage(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null || viewModel.ImageList == null || viewModel.ImageList.Count == 0)
            {
                MessageBox.Show("삭제할 이미지가 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (viewModel.SelectedImageItem == null)
            {
                MessageBox.Show("삭제할 이미지를 선택해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"선택한 이미지 '{viewModel.SelectedImageItem.FileName}'을(를) 삭제하시겠습니까?",
                "이미지 삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                var itemToDelete = viewModel.SelectedImageItem;
                if (itemToDelete == null) return; // 컴파일러를 위한 null 체크

                int currentIndex = viewModel.ImageList.IndexOf(itemToDelete);

                // 선택된 항목 삭제
                viewModel.ImageList.Remove(itemToDelete);

                // 삭제 후 다른 이미지 선택 (가능한 경우)
                if (viewModel.ImageList.Count > 0)
                {
                    if (currentIndex >= viewModel.ImageList.Count)
                    {
                        // 마지막 항목이었으면 이전 항목 선택
                        viewModel.SelectedImageItem = viewModel.ImageList[viewModel.ImageList.Count - 1];
                    }
                    else
                    {
                        // 같은 인덱스의 다음 항목 선택
                        viewModel.SelectedImageItem = viewModel.ImageList[currentIndex];
                    }
                }
                else
                {
                    viewModel.SelectedImageItem = null;
                }
            }
        }

        public static void HandleDeleteSelectedImage(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null || viewModel.ImageList == null || viewModel.ImageList.Count == 0)
            {
                MessageBox.Show("삭제할 이미지가 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (viewModel.SelectedImageItem == null)
            {
                MessageBox.Show("삭제할 이미지를 선택해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"선택한 이미지 '{viewModel.SelectedImageItem.FileName}'을(를) 삭제하시겠습니까?",
                "이미지 삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                var itemToDelete = viewModel.SelectedImageItem;
                if (itemToDelete == null) return; // 컴파일러를 위한 null 체크

                int currentIndex = viewModel.ImageList.IndexOf(itemToDelete);

                // 선택된 항목 삭제
                viewModel.ImageList.Remove(itemToDelete);

                // 삭제 후 다른 이미지 선택 (가능한 경우)
                if (viewModel.ImageList.Count > 0)
                {
                    if (currentIndex >= viewModel.ImageList.Count)
                    {
                        // 마지막 항목이었으면 이전 항목 선택
                        viewModel.SelectedImageItem = viewModel.ImageList[viewModel.ImageList.Count - 1];
                    }
                    else
                    {
                        // 같은 인덱스의 다음 항목 선택
                        viewModel.SelectedImageItem = viewModel.ImageList[currentIndex];
                    }
                }
                else
                {
                    viewModel.SelectedImageItem = null;
                }
            }
        }

        public static void HandleDeleteSelectedImage(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null || viewModel.ImageList == null || viewModel.ImageList.Count == 0)
            {
                MessageBox.Show("삭제할 이미지가 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (viewModel.SelectedImageItem == null)
            {
                MessageBox.Show("삭제할 이미지를 선택해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"선택한 이미지 '{viewModel.SelectedImageItem.FileName}'을(를) 삭제하시겠습니까?",
                "이미지 삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                var itemToDelete = viewModel.SelectedImageItem;
                if (itemToDelete == null) return; // 컴파일러를 위한 null 체크

                int currentIndex = viewModel.ImageList.IndexOf(itemToDelete);

                // 선택된 항목 삭제
                viewModel.ImageList.Remove(itemToDelete);

                // 삭제 후 다른 이미지 선택 (가능한 경우)
                if (viewModel.ImageList.Count > 0)
                {
                    if (currentIndex >= viewModel.ImageList.Count)
                    {
                        // 마지막 항목이었으면 이전 항목 선택
                        viewModel.SelectedImageItem = viewModel.ImageList[viewModel.ImageList.Count - 1];
                    }
                    else
                    {
                        // 같은 인덱스의 다음 항목 선택
                        viewModel.SelectedImageItem = viewModel.ImageList[currentIndex];
                    }
                }
                else
                {
                    viewModel.SelectedImageItem = null;
                }
            }
        }

        /// <summary>
        /// 전체 이미지 삭제 버튼 클릭 처리
        /// </summary>
        public static void HandleDeleteAllImages(PatternInspectionViewModel viewModel)
        {
            if (viewModel == null || viewModel.ImageList == null || viewModel.ImageList.Count == 0)
            {
                MessageBox.Show("삭제할 이미지가 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"모든 이미지 ({viewModel.ImageList.Count}개)을(를) 삭제하시겠습니까?",
                "전체 이미지 삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                viewModel.ImageList.Clear();
                viewModel.SelectedImageItem = null;
            }
        }

        public static void HandleDeleteAllImages(BrightnessInspectionViewModel viewModel)
        {
            if (viewModel == null || viewModel.ImageList == null || viewModel.ImageList.Count == 0)
            {
                MessageBox.Show("삭제할 이미지가 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"모든 이미지 ({viewModel.ImageList.Count}개)을(를) 삭제하시겠습니까?",
                "전체 이미지 삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                viewModel.ImageList.Clear();
                viewModel.SelectedImageItem = null;
            }
        }

        public static void HandleDeleteAllImages(SlidingInspectionViewModel viewModel)
        {
            if (viewModel == null || viewModel.ImageList == null || viewModel.ImageList.Count == 0)
            {
                MessageBox.Show("삭제할 이미지가 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"모든 이미지 ({viewModel.ImageList.Count}개)을(를) 삭제하시겠습니까?",
                "전체 이미지 삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                viewModel.ImageList.Clear();
                viewModel.SelectedImageItem = null;
            }
        }
    }
}
