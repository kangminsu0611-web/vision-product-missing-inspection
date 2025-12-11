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
        private bool _isAutoMode = true; // 기본값은 자동 모드
        [ObservableProperty]
        private bool _isManualMode = false;

        [ObservableProperty]
        private string _templateImagePath = ""; // 템플릿 이미지 경로
        [ObservableProperty]
        private string _testImagePath = ""; // 테스트 이미지 경로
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
            catch (Exception ex)
            {
                // 예외 처리
                MessageBox.Show($"모델 수정 창을 여는 중 오류가 발생했습니다: {ex.Message}");
            }

        }

        // [검사 실행 버튼 명령 - 이미지 선택 및 검사 실행]
        [RelayCommand]
        private async Task ExecuteInspection()
        {
            try
            {
                // 1. 템플릿 이미지 선택
                var templateDialog = new OpenFileDialog
                {
                    Title = "템플릿 이미지 선택",
                    Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.tiff|모든 파일|*.*",
                    FilterIndex = 1
                };

                if (templateDialog.ShowDialog() == true)
                {
                    TemplateImagePath = templateDialog.FileName;
                }
                else
                {
                    MessageBox.Show("템플릿 이미지를 선택하지 않았습니다.", "알림", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 2. 테스트 이미지 선택
                var testDialog = new OpenFileDialog
                {
                    Title = "테스트 이미지 선택",
                    Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.tiff|모든 파일|*.*",
                    FilterIndex = 1
                };

                if (testDialog.ShowDialog() == true)
                {
                    TestImagePath = testDialog.FileName;
                }
                else
                {
                    MessageBox.Show("테스트 이미지를 선택하지 않았습니다.", "알림", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 선택한 이미지 확인
                var confirmResult = MessageBox.Show(
                    $"선택한 이미지:\n\n템플릿: {Path.GetFileName(TemplateImagePath)}\n테스트: {Path.GetFileName(TestImagePath)}\n\n검사를 실행하시겠습니까?",
                    "검사 실행 확인",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirmResult == MessageBoxResult.Yes)
                {
                    // ROI 설정 창 열기
                    var roiViewModel = new ROISettingViewModel(TemplateImagePath);
                    var roiWindow = new ROISettingWindow(roiViewModel);
                    
                    if (roiWindow.ShowDialog() == true)
                    {
                        // ROI 설정 완료 후 검사 실행
                        await ExecuteInspectionWithROIs(roiViewModel);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"검사 실행 중 오류가 발생했습니다: {ex.Message}", "오류",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ROI 설정 후 검사 실행
        private async Task ExecuteInspectionWithROIs(ROISettingViewModel roiViewModel)
        {
            try
            {
                var imageUploadService = new ImageUploadService();
                var inspectionService = new InspectionService();

                // 진행 상황 표시
                MessageBox.Show("이미지를 서버에 업로드하는 중...", "검사 실행", 
                    MessageBoxButton.OK, MessageBoxImage.Information);

                // 1. 템플릿 이미지 업로드
                var templateUploadResult = await imageUploadService.UploadImageAsync(TemplateImagePath);
                if (templateUploadResult == null || !templateUploadResult.Success)
                {
                    MessageBox.Show("템플릿 이미지 업로드에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 2. 테스트 이미지 업로드
                var testUploadResult = await imageUploadService.UploadImageAsync(TestImagePath);
                if (testUploadResult == null || !testUploadResult.Success)
                {
                    MessageBox.Show("테스트 이미지 업로드에 실패했습니다.", "오류",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string templateServerPath = templateUploadResult.FilePath;
                string testServerPath = testUploadResult.FilePath;

                InspectionService.InspectionResponse? patternResult = null;
                InspectionService.InspectionResponse? brightnessResult = null;
                string finalResult = "OK";

                // 3. 패턴 검사 실행
                if (roiViewModel.PatternROIs.Count > 0)
                {
                    patternResult = await inspectionService.RunPatternInspectionAsync(
                        templateServerPath,
                        testServerPath,
                        roiViewModel.PatternROIs.ToList()
                    );

                    if (patternResult != null && patternResult.FinalResult == "NG")
                    {
                        finalResult = "NG";
                    }
                }

                // 4. 명암 검사 실행
                if (roiViewModel.BrightnessROIs.Count > 0)
                {
                    brightnessResult = await inspectionService.RunBrightnessInspectionAsync(
                        testServerPath,
                        roiViewModel.BrightnessROIs.ToList()
                    );

                    if (brightnessResult != null && brightnessResult.FinalResult == "NG")
                    {
                        finalResult = "NG";
                    }
                }

                // 5. 최종 결과 업데이트 (UI 바인딩용)
                FinalInspectionResult = finalResult;

                // 6. 결과 이미지 생성 및 표시
                if (patternResult != null || brightnessResult != null)
                {
                    var resultImageResponse = await inspectionService.GenerateResultImageAsync(
                        testServerPath,
                        patternResult,
                        brightnessResult,
                        finalResult,
                        roiViewModel.PatternROIs.ToList(),  // 원본 ROI 좌표 전달
                        roiViewModel.BrightnessROIs.ToList()  // 원본 ROI 좌표 전달
                    );

                    if (resultImageResponse != null && resultImageResponse.Success)
                    {
                        // 결과 이미지 다운로드
                        var imageBytes = await imageUploadService.DownloadImageAsync(resultImageResponse.FilePath);
                        
                        if (imageBytes != null)
                        {
                            // BitmapImage로 변환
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
                    }
                }

                // 7. 최종 결과 표시
                if (roiViewModel.PatternROIs.Count == 0 && roiViewModel.BrightnessROIs.Count == 0)
                {
                    MessageBox.Show("검사할 ROI가 없습니다.", "알림",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    var resultMessage = $"검사 완료!\n\n최종 결과: {finalResult}";
                    if (patternResult != null)
                        resultMessage += $"\n패턴 검사: {patternResult.FinalResult}";
                    if (brightnessResult != null)
                        resultMessage += $"\n명암 검사: {brightnessResult.FinalResult}";
                    
                    MessageBox.Show(resultMessage, "검사 완료",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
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
                    var endHour = today.AddDays(1).AddSeconds(-1); // 오늘 23:59:59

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
                    var endHour = DateTime.Now;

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
