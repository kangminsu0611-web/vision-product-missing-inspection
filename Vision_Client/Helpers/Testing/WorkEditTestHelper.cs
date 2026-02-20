using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Models.Domain;
using Vision_Client.Models.Inspection.Others;
using Vision_Client.Services.Inspection;
using Vision_Client.Services.Media;
using Vision_Client.ViewModels;

namespace Vision_Client.Helpers
{
    public partial class WorkEditTestHelper : ObservableObject
    {
        // ========================================
        // WorkEditViewModel 테스트 실행 전담 Helper
        // ========================================
        // [역할]
        // - 전체 레시피 검사 실행 (RunService)
        // - 테스트 이미지 로드/촬영
        // - 검사 결과 이미지 표시
        // - 테스트 로그 관리
        // ========================================

        // ========== 서비스 인스턴스 ==========
        private readonly ImageUploadService _imageUploadService = new ImageUploadService();
        private readonly RunService _runService = new RunService();

        // ========== 4. 테스트 이미지 및 결과 ==========
        [ObservableProperty] private BitmapSource? _testImage;          // 테스트용 이미지 (사용자가 불러오거나 촬영한 이미지)
        [ObservableProperty] private BitmapSource? _resultImage;        // 검사 결과 이미지 (테스트 실행 후 표시)

        // ========== 5. 테스트 실행 ==========
        [ObservableProperty] private bool _isTesting = false;           // 테스트 실행 중 여부
        [ObservableProperty] private string _testResult = "";           // 최종 검사 결과 (OK/NG)
        [ObservableProperty] private ObservableCollection<string> _testLogs = new();         // 테스트 로그 메시지

        [ObservableProperty] private string _testImageName = "";        // 테스트 이미지 파일명 (UI 표시용)
        [ObservableProperty] private string? _testImagePath;            // 테스트에 사용할 이미지 경로 (사용자가 선택하거나 촬영한 이미지)
        [ObservableProperty] private bool _hasTestImage;                // 테스트 이미지가 설정되었는지 여부


        // ========== 속성 변경 감지 ==========
        partial void OnTestImagePathChanged(string? value)
        {
            HasTestImage = !string.IsNullOrWhiteSpace(value);
            TestImageName = HasTestImage ? Path.GetFileName(value) : "";
        }

        // ========== 메서드 1: 파일에서 테스트 이미지 불러오기 ==========
        [RelayCommand]
        private void LoadTestImage()
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "테스트 이미지 선택",
                    Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp|모든 파일|*.*",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
                };

                if (dialog.ShowDialog() == true)
                {
                    TestImagePath = dialog.FileName;

                    // 이미지 로드하여 미리보기
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(TestImagePath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    TestImage = bitmap;
                    ResultImage = null; // 기존 결과 이미지 초기화
                    TestResult = ""; // 결과 초기화

                    AddTestLog($"테스트 이미지 로드: {TestImageName}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이미지 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                AddTestLog($"[오류] 이미지 로드 실패: {ex.Message}");
            }
        }

        // ========== 메서드 2: 카메라로 테스트 이미지 촬영 ==========
        [RelayCommand]
        private async Task CaptureTestImage()
        {
            try
            {
                var cameraService = MainViewModel.SharedCameraService;
                if (cameraService == null || !cameraService.IsConnected)
                {
                    MessageBox.Show("카메라가 연결되어 있지 않습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    AddTestLog("[오류] 카메라 연결 안됨");
                    return;
                }

                AddTestLog("카메라 촬영 중...");

                // TaskCompletionSource를 사용하여 비동기 촬영 대기
                var tcs = new TaskCompletionSource<BitmapSource?>();

                void OnFrameCaptured(object? sender, VisionSystem.Models.Frame.VisionFrame frame)
                {
                    try
                    {
                        if (frame?.DisplayImage != null)
                        {
                            // UI 스레드에서 Freeze 처리
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                if (frame.DisplayImage.CanFreeze && !frame.DisplayImage.IsFrozen)
                                {
                                    frame.DisplayImage.Freeze();
                                }
                                tcs.TrySetResult(frame.DisplayImage);
                            });
                        }
                        else
                        {
                            tcs.TrySetResult(null);
                        }
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }

                // 이벤트 구독
                cameraService.FrameCaptured += OnFrameCaptured;

                try
                {
                    // 촬영 트리거
                    await cameraService.TriggerOnceAsync();

                    // 타임아웃 5초
                    var capturedImage = await Task.WhenAny(tcs.Task, Task.Delay(5000)) == tcs.Task
                        ? await tcs.Task
                        : null;

                    if (capturedImage == null)
                    {
                        MessageBox.Show("카메라 촬영에 실패했거나 타임아웃되었습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        AddTestLog("[오류] 카메라 촬영 실패/타임아웃");
                        return;
                    }

                    // 임시 파일로 저장
                    string tempFolder = Path.Combine(Path.GetTempPath(), "VisionTest");
                    Directory.CreateDirectory(tempFolder);
                    string tempFileName = $"test_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                    string tempFilePath = Path.Combine(tempFolder, tempFileName);

                    // BitmapSource를 파일로 저장
                    using (var fileStream = new FileStream(tempFilePath, FileMode.Create))
                    {
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(capturedImage));
                        encoder.Save(fileStream);
                    }

                    TestImagePath = tempFilePath;
                    TestImage = capturedImage;
                    ResultImage = null; // 기존 결과 이미지 초기화
                    TestResult = ""; // 결과 초기화

                    AddTestLog($"카메라 촬영 완료: {TestImageName}");
                }
                finally
                {
                    // 이벤트 구독 해제
                    cameraService.FrameCaptured -= OnFrameCaptured;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"카메라 촬영 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                AddTestLog($"[오류] 카메라 촬영 실패: {ex.Message}");
            }
        }

        // ========== 메서드 3: 전체 테스트 실행 ==========
        
        /// <summary>
        /// 전체 레시피 검사 실행 (RunService 호출)
        /// </summary>
        public async Task RunFullTestAsync(
            Recipe recipe,
            ObservableCollection<Info> workList,
            string currentModelName,
            string currentRecipeName)
        {
            if (IsTesting)
            {
                MessageBox.Show("이미 테스트가 실행 중입니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (recipe == null)
            {
                MessageBox.Show("레시피 정보가 없습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                IsTesting = true;
                TestLogs.Clear();
                AddTestLog("=== 전체 테스트 시작 ===");

                // 1. 테스트 이미지 경로 결정
                string testImagePath = await DetermineTestImagePathAsync(
                    workList, currentModelName, currentRecipeName);

                if (string.IsNullOrWhiteSpace(testImagePath))
                {
                    return;
                }

                // 2. 테스트 이미지 서버 업로드 (로컬 파일인 경우)
                string serverTestImagePath = await UploadTestImageIfNeededAsync(testImagePath);

                // 3. 백엔드 검사 실행 API 호출 (RunService 사용, testOnly=true로 DB 저장/통계 스킵)
                AddTestLog("백엔드 검사 API 호출 중... (테스트 모드)");
                var runResult = await _runService.RunInspectionAsync(recipe.Id, serverTestImagePath, testOnly: true);

                if (runResult == null)
                {
                    AddTestLog("[오류] 검사 실행 결과가 null입니다.");
                    MessageBox.Show("검사 실행에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 4. 백엔드 실행 로그 표시
                if (runResult.ExecutionLogs != null)
                {
                    foreach (var log in runResult.ExecutionLogs)
                    {
                        AddTestLog($"[Backend] {log}");
                    }
                }

                // 5. 최종 결과 표시
                string finalResult = runResult.OverallResult == true ? "OK" : "NG";
                TestResult = finalResult;
                AddTestLog($"=== 최종 결과: {finalResult} ===");

                // 6. 결과 이미지 표시 (백엔드에서 base64로 반환)
                if (!string.IsNullOrWhiteSpace(runResult.ResultImageData))
                {
                    ResultImage = LoadResultImageFromBase64(runResult.ResultImageData);
                    if (ResultImage != null)
                    {
                        AddTestLog("결과 이미지 로드 완료");
                    }
                }
                else
                {
                    AddTestLog("[경고] 결과 이미지 데이터가 없습니다.");
                }

                MessageBox.Show($"테스트 완료!\n\n최종 결과: {finalResult}", "테스트 완료",
                    MessageBoxButton.OK,
                    finalResult == "OK" ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AddTestLog($"[오류] {ex.Message}");
                MessageBox.Show($"테스트 실행 중 오류가 발생했습니다:\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsTesting = false;
            }
        }

        // ========== Private 헬퍼 메서드 =========
        /// <summary>
        /// 테스트 이미지 경로 결정 (사용자 선택 우선, 없으면 기준 이미지)
        /// </summary>
        private async Task<string> DetermineTestImagePathAsync(
            ObservableCollection<Info> workList,
            string modelName,
            string recipeName)
        {
            // 1. 사용자가 선택한 테스트 이미지 우선
            if (!string.IsNullOrWhiteSpace(TestImagePath) && File.Exists(TestImagePath))
            {
                AddTestLog($"사용자 테스트 이미지 사용: {Path.GetFileName(TestImagePath)}");
                return TestImagePath;
            }

            // 2. 기준 이미지를 테스트 이미지로 사용
            var imageInfo = workList.FirstOrDefault(i => i.InspectionType == "image");
            if (imageInfo == null)
            {
                MessageBox.Show("테스트 이미지를 선택하거나 기준 이미지를 설정해주세요.", "오류",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                AddTestLog("[오류] 테스트 이미지가 없습니다.");
                return string.Empty;
            }

            var refParams = imageInfo.GetParams<ReferenceImageParams>();

            // 3. 로컬 경로 우선 확인
            if (!string.IsNullOrWhiteSpace(refParams?.TemplateImageLocalPath) &&
                File.Exists(refParams.TemplateImageLocalPath))
            {
                // 로컬 기준 이미지를 서버에 업로드
                AddTestLog("로컬 기준 이미지 서버 업로드 중...");
                var uploadResult = await _imageUploadService.UploadReferenceImageAsync(
                    refParams.TemplateImageLocalPath, modelName, recipeName);

                if (uploadResult != null && uploadResult.Success &&
                    !string.IsNullOrWhiteSpace(uploadResult.FilePath))
                {
                    refParams.TemplateImagePath = uploadResult.FilePath;
                    imageInfo.SetParams(refParams);
                    AddTestLog($"로컬 기준 이미지 업로드 완료: {Path.GetFileName(uploadResult.Filename)}");
                    AddTestLog($"로컬 기준 이미지를 테스트 이미지로 사용: {Path.GetFileName(refParams.TemplateImageLocalPath)}");
                    return refParams.TemplateImageLocalPath;
                }
                else
                {
                    MessageBox.Show("기준 이미지 업로드에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    AddTestLog("[오류] 기준 이미지 업로드 실패");
                    return string.Empty;
                }
            }

            // 4. 서버 경로 사용
            if (!string.IsNullOrWhiteSpace(refParams?.TemplateImagePath))
            {
                AddTestLog($"서버 기준 이미지를 테스트 이미지로 사용: {Path.GetFileName(refParams.TemplateImagePath)}");
                return refParams.TemplateImagePath;
            }

            MessageBox.Show("테스트 이미지를 선택하거나 기준 이미지 경로를 설정해주세요.", "오류",
                MessageBoxButton.OK, MessageBoxImage.Error);
            AddTestLog("[오류] 기준 이미지 경로가 설정되지 않았습니다.");
            return string.Empty;
        }

        /// <summary>
        /// 테스트 이미지 서버 업로드 (로컬 파일인 경우)
        /// </summary>
        private async Task<string> UploadTestImageIfNeededAsync(string testImagePath)
        {
            if (!File.Exists(testImagePath))
            {
                return testImagePath; // 이미 서버 경로이거나 HTTP URL
            }

            AddTestLog("테스트 이미지 서버 업로드 중...");
            var uploadResult = await _imageUploadService.UploadImageAsync(testImagePath);

            if (uploadResult != null && uploadResult.Success)
            {
                AddTestLog($"업로드 완료: {uploadResult.Filename}");
                return uploadResult.FilePath;
            }
            else
            {
                AddTestLog("[경고] 이미지 업로드 실패, 로컬 경로로 시도합니다.");
                return testImagePath;
            }
        }

        /// <summary>
        /// Base64 이미지 데이터를 BitmapSource로 변환
        /// </summary>
        private BitmapSource? LoadResultImageFromBase64(string base64Data)
        {
            try
            {
                AddTestLog("결과 이미지 로드 중...");
                byte[] imageBytes = Convert.FromBase64String(base64Data);

                using (var ms = new MemoryStream(imageBytes))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = ms;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return bitmap;
                }
            }
            catch (Exception imgEx)
            {
                AddTestLog($"[경고] 결과 이미지 로드 실패: {imgEx.Message}");
                return null;
            }
        }

        // 테스트 로그 추가
        private void AddTestLog(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            TestLogs.Add($"[{timestamp}] {message}");
            System.Diagnostics.Debug.WriteLine($"[TEST] {message}");
        }

        /// <summary>
        /// 테스트 데이터 초기화
        /// </summary>
        public void ClearTestData()
        {
            TestImage = null;
            ResultImage = null;
            TestResult = "";
            TestLogs.Clear();
            TestImagePath = null;
        }

    }
}
