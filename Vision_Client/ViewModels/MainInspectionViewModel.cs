using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using System.IO;
using Vision_Client.Common.Messages;
using Vision_Client.Views;
using Vision_Client.Views.Windows;
using Vision_Client.ViewModels;
using Vision_Client.Services;
using Vision_Client.Models;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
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

        private DispatcherTimer? _timer;

        public MainInspectionViewModel()
        {
            // 초기 시간 설정
            UpdateDateTime();
            
            // 실시간 시간 업데이트 타이머 시작
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (s, e) => UpdateDateTime();
            _timer.Start();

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
                // 모델이 선택되지 않았을 때 카운트 초기화
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
            }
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
        private void CapturePhoto()
        {
            if (!IsManualMode)
            {
                MessageBox.Show("수동 모드에서만 사용할 수 있습니다.", "알림",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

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
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"이미지를 로드할 수 없습니다: {ex.Message}", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // [검사 실행 버튼 명령 - Recipe 기반 검사 실행]
        [RelayCommand]
        private async Task ExecuteInspection()
        {
            try
            {
                // 1. 모델/레시피 확인
                if (CurrentRecipe == null || CurrentModel == null)
                {
                    MessageBox.Show("먼저 [모델 변경] 메뉴에서 모델과 레시피를 선택하여 적용해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 2. Recipe의 Info 목록 조회
                var infoService = new InfoService();
                var recipeInfos = await infoService.GetInfosByRecipeIdAsync(CurrentRecipe.Id);
                
                if (recipeInfos == null || recipeInfos.Count == 0)
                {
                    MessageBox.Show("선택한 레시피에 검사 항목이 없습니다.\n[모델 수정] 메뉴에서 검사 항목을 추가해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 기준 이미지 항목 확인
                var referenceImageInfo = recipeInfos.FirstOrDefault(i => i.InspectionType == "image");
                if (referenceImageInfo == null)
                {
                    MessageBox.Show("레시피에 기준 이미지 항목이 없습니다.\n[모델 수정] 메뉴에서 기준 이미지를 설정해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Pattern/Brightness 항목 확인
                var hasPatternOrBrightness = recipeInfos.Any(i => 
                    i.InspectionType == "Pattern" || 
                    i.InspectionType == "Brightness" || 
                    i.InspectionType == "brightness");
                
                if (!hasPatternOrBrightness)
                {
                    MessageBox.Show("레시피에 Pattern 또는 Brightness 검사 항목이 없습니다.\n[모델 수정] 메뉴에서 검사 항목을 추가해주세요.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 3. 테스트 이미지 설정 (수동/자동 모드에 따라)
                string testImageLocalPath = "";
                
                if (IsManualMode)
                {
                    // 수동 모드: 이미 선택된 테스트 이미지 사용
                    if (string.IsNullOrEmpty(TestImagePath))
                    {
                        MessageBox.Show("먼저 [사진 촬영] 버튼으로 테스트 이미지를 선택해주세요.", "알림",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    testImageLocalPath = TestImagePath;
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
                var imageUploadService = new ImageUploadService();
                var testUploadResult = await imageUploadService.UploadImageAsync(testImageLocalPath);
                
                if (testUploadResult == null || !testUploadResult.Success)
                {
                    MessageBox.Show("테스트 이미지 업로드에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string testServerPath = testUploadResult.FilePath;

                // 5. 검사 실행 (POST /runs API 호출 - DB에 저장됨)
                var runService = new RunService();
                var runResult = await runService.RunInspectionAsync(CurrentRecipe.Id, testServerPath);

                if (runResult == null)
                {
                    MessageBox.Show("검사 실행에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 6. 최종 결과 업데이트 (UI 바인딩용)
                FinalInspectionResult = (runResult.OverallResult == true) ? "OK" : "NG";

                // 7. 결과 이미지 표시 (API 응답에서 받은 이미지 사용)
                if (!string.IsNullOrEmpty(runResult.ResultImageData))
                {
                    try
                    {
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
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"결과 이미지 표시 오류: {ex.Message}");
                    }
                }

                // 8. 통계 데이터 갱신 (검사 실행 후 통계 업데이트)
                await LoadStatisticsAsync();

                // 9. Save 항목이 있으면 결과 이미지를 클라이언트에 저장
                var resultImageSaveService = new ResultImageSaveService();
                await resultImageSaveService.SaveResultImageIfNeededAsync(
                    CurrentRecipe.Id,
                    CurrentModel?.Name ?? "UnknownModel",
                    runResult,
                    testImageLocalPath);
            }
            catch (Exception ex)
            {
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
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"통계 로드 오류: {ex.Message}");
                // 오류 발생 시 카운트 초기화
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
            }
        }
    }
}
