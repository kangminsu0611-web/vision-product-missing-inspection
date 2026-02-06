using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.Helpers;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Common;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public enum RoiMode
    {
        None,           // 모드 없음 (기존 방식)
        SearchRoi,      // 검색 ROI 모드 (파란색)
        TemplateRoi     // 템플릿 ROI 모드 (빨간색)
    }

    public partial class PatternInspectionViewModel : ObservableObject, ITestExecutionViewModel
    {
        private Info? _currentInfo; // 원본 정보 (저장할 때 씀)
        private List<Info>? _workList; // WorkEditViewModel의 WorkList (로컬 메모리)
        private readonly InfoService _infoService = new InfoService();
        private readonly InspectionService _inspectionService = new InspectionService();
        private readonly ImageUploadService _imageUploadService = new ImageUploadService(); // LoadReferenceImage에서 사용
        
        // 테스트 실행 관련 Helper
        private readonly TestExecutionHelper _testExecutionHelper = new TestExecutionHelper();

        // [화면 바인딩용 속성들]
        [ObservableProperty]
        private BitmapSource? _displayImage;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TotalRoisCount))]
        private ObservableCollection<PatternItem> _rois = new();

        [ObservableProperty] private PatternItem? _selectedRoi;

        // ROI 모드 (검색 ROI / 템플릿 ROI)
        [ObservableProperty] private RoiMode _currentRoiMode = RoiMode.None;

        public string TotalRoisCount => $"Total: {Rois.Count}";

        // [글로벌 전처리 설정 (Global Preprocessing)]
        [ObservableProperty] private bool _isPreprocessingEnabled = false;
        [ObservableProperty] private int _blurLevel = 0;
        [ObservableProperty] private int _thresholdLevel = 128;

        // 테스트 실행 관련 속성들 (Helper 위임)
        public bool IsResultViewMode
        {
            get => _testExecutionHelper.IsResultViewMode;
            set => _testExecutionHelper.IsResultViewMode = value;
        }

        public ObservableCollection<TestExecutionHelper.ImageItem> ImageList => _testExecutionHelper.ImageList;
        public TestExecutionHelper.ImageItem? SelectedImageItem
        {
            get => _testExecutionHelper.SelectedImageItem;
            set => _testExecutionHelper.SelectedImageItem = value;
        }

        public BitmapSource? CurrentDisplayImage
        {
            get => _testExecutionHelper.CurrentDisplayImage;
            set => _testExecutionHelper.CurrentDisplayImage = value;
        }

        public bool IsInspectionRunning
        {
            get => _testExecutionHelper.IsInspectionRunning;
            set => _testExecutionHelper.IsInspectionRunning = value;
        }

        public ObservableCollection<BitmapSource> ResultImages => _testExecutionHelper.ResultImages;
        public int CurrentResultImageIndex
        {
            get => _testExecutionHelper.CurrentResultImageIndex;
            set => _testExecutionHelper.CurrentResultImageIndex = value;
        }

        [RelayCommand]
        private void BackToSettings()
        {
            _testExecutionHelper.BackToSettingsCommand.Execute(null);
        }

        [RelayCommand]
        private void PreviousResultImage()
        {
            _testExecutionHelper.PreviousResultImageCommand.Execute(null);
        }

        [RelayCommand]
        private void NextResultImage()
        {
            _testExecutionHelper.NextResultImageCommand.Execute(null);
        }

        /// <summary>
        /// 패턴 검사 실행
        /// </summary>
        [RelayCommand]
        private async Task RunInspectionAsync()
        {
            if (IsInspectionRunning)
            {
                return;
            }

            // 이미지 목록 확인
            var validImages = _testExecutionHelper.GetValidImages();
            if (validImages.Count == 0)
            {
                MessageBox.Show("검사할 이미지가 없습니다. 이미지를 추가해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // ROI 확인
            if (Rois == null || Rois.Count == 0)
            {
                MessageBox.Show("검사할 ROI 영역이 설정되지 않았습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 기준 이미지 확인 (LoadReferenceImage와 동일한 로직 사용)
            if (_currentInfo == null)
            {
                MessageBox.Show("검사 정보를 찾을 수 없습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string templateImagePath = null;

            try
            {
                Info refImageStep = null;

                // 1. 우선순위: WorkList(로컬 메모리)에서 찾기
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 2. WorkList에 없으면 DB에서 가져오기
                if (refImageStep == null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep != null && refImageStep.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                        templateImagePath = sToken.ToString();
                }
                else
                {
                    // 하위 호환성: 내 정보에서 찾기
                    if (_currentInfo.Parameters is JObject selfObj)
                    {
                        if (selfObj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                            templateImagePath = sToken.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"기준 이미지 경로 탐색 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (string.IsNullOrWhiteSpace(templateImagePath))
            {
                MessageBox.Show("기준 이미지가 설정되지 않았습니다. 기준 이미지를 먼저 설정해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                IsInspectionRunning = true;

                // ROI 설정값을 ROISetting 리스트로 변환
                var roiSettings = new List<ROISetting>();
                foreach (var patternItem in Rois)
                {
                    // 2단계 ROI 방식인지 확인
                    bool isTwoStageRoi = patternItem.SearchRoi != null && patternItem.TemplateRoi != null;

                    if (isTwoStageRoi)
                    {
                        // 2단계 ROI 방식: 검색 ROI와 템플릿 ROI 사용
                        if (patternItem.SearchRoi == null || patternItem.TemplateRoi == null) continue;

                        var roiSetting = new ROISetting
                        {
                            Name = patternItem.SearchRoi.Name ?? patternItem.Roi?.Name ?? $"ROI_{roiSettings.Count + 1}",
                            // 기존 필드도 설정 (하위 호환성)
                            X = patternItem.SearchRoi.X,
                            Y = patternItem.SearchRoi.Y,
                            Width = patternItem.SearchRoi.W,
                            Height = patternItem.SearchRoi.H,
                            // 2단계 ROI 필드 설정
                            SearchRoiX = patternItem.SearchRoi.X,
                            SearchRoiY = patternItem.SearchRoi.Y,
                            SearchRoiWidth = patternItem.SearchRoi.W,
                            SearchRoiHeight = patternItem.SearchRoi.H,
                            TemplateRoiX = patternItem.TemplateRoi.X,
                            TemplateRoiY = patternItem.TemplateRoi.Y,
                            TemplateRoiWidth = patternItem.TemplateRoi.W,
                            TemplateRoiHeight = patternItem.TemplateRoi.H,
                            InspectionType = "Pattern",
                            OkMin = patternItem.MinScore,
                            OkMax = patternItem.MaxScore,
                            Threshold = patternItem.Threshold,
                            IsSelected = true
                        };
                        
                        // 디버깅: 서버로 전송할 ROI 설정 로그
                        Console.WriteLine($"[RunInspection] 2단계 ROI 전송:");
                        Console.WriteLine($"  SearchRoi: {roiSetting.SearchRoiX},{roiSetting.SearchRoiY} {roiSetting.SearchRoiWidth}x{roiSetting.SearchRoiHeight} (절대 좌표)");
                        Console.WriteLine($"  TemplateRoi: {roiSetting.TemplateRoiX},{roiSetting.TemplateRoiY} {roiSetting.TemplateRoiWidth}x{roiSetting.TemplateRoiHeight} (상대 좌표)");
                        
                        roiSettings.Add(roiSetting);
                    }
                    else
                    {
                        // 기존 방식: 단일 ROI 사용
                        if (patternItem.Roi == null) continue;

                        var roiSetting = new ROISetting
                        {
                            Name = patternItem.Roi.Name ?? $"ROI_{roiSettings.Count + 1}",
                            X = patternItem.Roi.X,
                            Y = patternItem.Roi.Y,
                            Width = patternItem.Roi.W,
                            Height = patternItem.Roi.H,
                            InspectionType = "Pattern",
                            OkMin = patternItem.MinScore,
                            OkMax = patternItem.MaxScore,
                            Threshold = patternItem.Threshold,
                            IsSelected = true
                        };
                        
                        Console.WriteLine($"[RunInspection] 단일 ROI 전송: {roiSetting.X},{roiSetting.Y} {roiSetting.Width}x{roiSetting.Height}");
                        
                        roiSettings.Add(roiSetting);
                    }
                }
                
                Console.WriteLine($"[RunInspection] 총 {roiSettings.Count}개 ROI 설정 전송 준비 완료");

                // 결과 이미지 목록 초기화
                _testExecutionHelper.ClearResultImages();

                // 모든 이미지 검사
                int successCount = 0;
                int failCount = 0;
                
                foreach (var imageItem in validImages)
                {
                    // 로컬 이미지 경로를 서버 경로로 변환
                    if (string.IsNullOrEmpty(imageItem.FilePath) || string.IsNullOrEmpty(imageItem.FileName))
                    {
                        failCount++;
                        continue;
                    }
                    
                    string? testImagePath = await _testExecutionHelper.ConvertToServerPathAsync(imageItem.FilePath, imageItem.FileName);
                    if (testImagePath == null)
                    {
                        failCount++;
                        continue;
                    }

                    // 패턴 검사 실행
                    var response = await _inspectionService.RunPatternInspectionAsync(
                        templateImagePath: templateImagePath,
                        testImagePath: testImagePath,
                        roiSettings: roiSettings,
                        inspectionId: _currentInfo?.Id ?? 1
                    );

                    if (response != null)
                    {
                        if (response.FinalResult == "OK")
                            successCount++;
                        else
                            failCount++;
                        
                        // 결과 이미지가 있으면 로드하여 결과 이미지 목록에 추가
                        if (!string.IsNullOrEmpty(response.ResultImagePath))
                        {
                            var resultBitmap = await _testExecutionHelper.LoadResultImageAsync(response.ResultImagePath);
                            if (resultBitmap != null)
                            {
                                ResultImages.Add(resultBitmap);
                            }
                        }
                    }
                    else
                    {
                        failCount++;
                    }
                }
                
                // 첫 번째 결과 이미지 표시
                _testExecutionHelper.ShowFirstResultImage();
                
                // 검사 완료 메시지
                MessageBox.Show($"검사 완료\n총 {validImages.Count}개 이미지 검사\n성공: {successCount}개\n실패: {failCount}개\n결과 이미지: {ResultImages.Count}개", 
                    "검사 완료", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"검사 실행 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsInspectionRunning = false;
            }
        }

        // ImageItem은 TestExecutionHelper에 정의됨

        // ROI 아이템을 감싸는 뷰모델 (필요 시 확장)
        public class RoiItemViewModel : ObservableObject
        {
            public RoiData Roi { get; set; }
        }

        public PatternInspectionViewModel()
        {
            // Helper의 PropertyChanged 이벤트를 ViewModel에 전파
            _testExecutionHelper.PropertyChanged += (s, e) =>
            {
                OnPropertyChanged(e.PropertyName);
            };
        }

        // ---------------------------------------------------------------------
        // [1] 이미지 불러오기 (Local & Server)
        // ---------------------------------------------------------------------

        [RelayCommand]
        private void LoadImage()
        {
            var openFileDialog = new OpenFileDialog
            {
                Title = "검사 이미지 불러오기",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|All Files|*.*",
                Multiselect = false
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(openFileDialog.FileName);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad; // 로드 후 파일 잠금 해제
                    bitmap.EndInit();
                    bitmap.Freeze(); // UI 스레드 접근 허용

                    DisplayImage = bitmap;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"이미지 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        [RelayCommand]
        private async Task LoadReferenceImage()
        {
            if (_currentInfo == null)
            {
                MessageBox.Show("검사 정보가 설정되어 있지 않습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string serverPath = null;
            string localPath = null;

            try
            {
                Info refImageStep = null;

                // 1. 우선순위: WorkList(로컬 메모리)에서 찾기
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 2. WorkList에 없으면 DB에서 가져오기
                if (refImageStep == null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep != null && refImageStep.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                        serverPath = sToken.ToString();

                    if (obj.TryGetValue("TemplateImageLocalPath", StringComparison.OrdinalIgnoreCase, out var lToken))
                        localPath = lToken.ToString();
                }
                else
                {
                    // 하위 호환성: 내 정보에서 찾기
                    if (_currentInfo.Parameters is JObject selfObj)
                    {
                        if (selfObj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                            serverPath = sToken.ToString();
                        if (selfObj.TryGetValue("TemplateImageLocalPath", StringComparison.OrdinalIgnoreCase, out var lToken))
                            localPath = lToken.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] 경로 탐색 실패: {ex.Message}");
            }

            if (string.IsNullOrWhiteSpace(serverPath) && string.IsNullOrWhiteSpace(localPath))
            {
                return; // 조용히 종료 (아직 설정 안 된 경우)
            }

            try
            {
                BitmapSource? loadedImage = null;

                // Priority 1: Local File
                if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
                {
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        loadedImage = LoadBitmapFromPath(localPath);
                    });
                }
                // Priority 2: Server Download
                else if (!string.IsNullOrWhiteSpace(serverPath))
                {
                    var imageBytes = await _imageUploadService.DownloadImageAsync(serverPath);
                    if (imageBytes != null)
                    {
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            loadedImage = LoadBitmapFromBytes(imageBytes);
                        });
                    }
                }

                if (loadedImage != null)
                {
                    await Application.Current.Dispatcher.InvokeAsync(() => DisplayImage = loadedImage);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이미지 로드 중 오류: {ex.Message}");
            }
        }

        // ---------------------------------------------------------------------
        // [2] 데이터 로드 (DB -> ViewModel)
        // ---------------------------------------------------------------------
        public void LoadData(Info info, List<Info> workList = null)
        {
            _currentInfo = info;
            _workList = workList; // WorkEditViewModel의 WorkList 전달

            // JSON 파싱
            Console.WriteLine("[Load] 원본 JSON: " + info.Parameters?.ToString(Formatting.Indented));
            
            var p = info.GetParams<PatternParams>();
            Console.WriteLine("[Load] GetParams 결과: " + (p != null ? $"RoiList.Count={p.RoiList?.Count}" : "null"));

            if (p == null)
            {
                // JArray나 다른 형식이면 호환성 처리
                if (info.Parameters != null && info.Parameters.Type == JTokenType.Array)
                {
                    var list = info.Parameters.ToObject<List<PatternItem>>() ?? new List<PatternItem>();
                    Console.WriteLine($"[Load] Array 형식으로 파싱: {list.Count}개 ROI");
                    p = new PatternParams { RoiList = list };
                }
                else
                {
                    Console.WriteLine("[Load] 파라미터가 null이거나 빈 객체 - 새로 생성");
                    p = new PatternParams();
                }
            }
            else if (p.RoiList == null)
            {
                Console.WriteLine("[Load] RoiList가 null - 빈 리스트로 초기화");
                p.RoiList = new List<PatternItem>();
            }
            
            // 디버깅: 로드된 ROI 상태 확인
            if (p.RoiList != null)
            {
                Console.WriteLine($"[Load] 로드된 ROI 개수: {p.RoiList.Count}");
                foreach (var roi in p.RoiList)
                {
                    Console.WriteLine($"[Load] ROI: {roi.Roi?.Name}, SearchRoi: {roi.SearchRoi?.Name}, TemplateRoi: {roi.TemplateRoi?.Name}");
                    if (roi.SearchRoi != null)
                    {
                        Console.WriteLine($"[Load]   SearchRoi: {roi.SearchRoi.X},{roi.SearchRoi.Y} {roi.SearchRoi.W}x{roi.SearchRoi.H}");
                    }
                    if (roi.TemplateRoi != null)
                    {
                        Console.WriteLine($"[Load]   TemplateRoi: {roi.TemplateRoi.X},{roi.TemplateRoi.Y} {roi.TemplateRoi.W}x{roi.TemplateRoi.H}");
                    }
                }
            }

            // Global Settings 로드 (만약 저장된 게 있다면)
            // (p 객체에 GlobalBlurLevel 같은 속성이 있다면 여기서 _blurLevel = p.GlobalBlurLevel; 처럼 연결)

            Rois.Clear();
            if (p.RoiList != null && p.RoiList.Count > 0)
            {
                foreach (var pattern in p.RoiList)
                {
                    if (pattern.Roi == null) pattern.Roi = new RoiData();

                    // ID/Name 없으면 자동 부여
                    if (string.IsNullOrWhiteSpace(pattern.Roi.Id)) pattern.Roi.Id = GetNextRoiId();
                    if (string.IsNullOrWhiteSpace(pattern.Roi.Name)) pattern.Roi.Name = GetNextRoiName();
                    
                    // SearchRoi가 있으면 ID/Name 자동 부여
                    if (pattern.SearchRoi != null)
                    {
                        if (string.IsNullOrWhiteSpace(pattern.SearchRoi.Id)) 
                            pattern.SearchRoi.Id = $"search_{pattern.Roi.Id}";
                        if (string.IsNullOrWhiteSpace(pattern.SearchRoi.Name)) 
                            pattern.SearchRoi.Name = $"Search ROI {Rois.Count + 1}";
                    }
                    
                    // TemplateRoi가 있으면 ID/Name 자동 부여
                    if (pattern.TemplateRoi != null)
                    {
                        if (string.IsNullOrWhiteSpace(pattern.TemplateRoi.Id)) 
                            pattern.TemplateRoi.Id = $"template_{pattern.Roi.Id}";
                        if (string.IsNullOrWhiteSpace(pattern.TemplateRoi.Name)) 
                            pattern.TemplateRoi.Name = $"Template ROI {Rois.Count + 1}";
                    }

                    Console.WriteLine($"[Load] ROI 추가: {pattern.Roi.Name}, SearchRoi={pattern.SearchRoi != null}, TemplateRoi={pattern.TemplateRoi != null}");
                    Rois.Add(pattern);
                }
            }

            if (Rois.Count > 0) SelectedRoi = Rois[0];

            // 이미지 로드 시작
            Task.Run(async () => await LoadReferenceImage());
        }

        // ---------------------------------------------------------------------
        // [3] ROI 관리 (추가/삭제/ID생성)
        // ---------------------------------------------------------------------

        // [New] 마우스 드래그로 ROI 추가 (View에서 호출)
        public void AddNewRoiFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;

            // 현재 모드에 따라 SearchRoi 또는 TemplateRoi 설정
            if (CurrentRoiMode == RoiMode.SearchRoi)
            {
                // 검색 ROI 모드: SearchRoi 설정
                var newRoi = new PatternItem
                {
                    Roi = new RoiData
                    {
                        Id = GetNextRoiId(),
                        Name = GetNextRoiName(),
                        X = x,
                        Y = y,
                        W = w,
                        H = h
                    },
                    SearchRoi = new RoiData
                    {
                        Id = GetNextRoiId(),
                        Name = $"Search ROI {Rois.Count + 1}",
                        X = x,
                        Y = y,
                        W = w,
                        H = h
                    },
                    MinScore = 0.8,
                    MaxScore = 1.0,
                    MaxAngle = 10.0,
                    IsGrayScale = true,
                    IsBinarize = false
                };

                Rois.Add(newRoi);
                SelectedRoi = newRoi;
                Console.WriteLine($"[ViewModel] Search ROI Added: {x},{y} {w}x{h}");
            }
            else if (CurrentRoiMode == RoiMode.TemplateRoi)
            {
                // 템플릿 ROI 모드: TemplateRoi 설정 (선택된 ROI가 있고 SearchRoi가 있어야 함)
                if (SelectedRoi == null || SelectedRoi.SearchRoi == null)
                {
                    MessageBox.Show("먼저 검색 ROI를 설정해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // 검색 ROI 내부 상대 좌표로 변환
                var searchRoi = SelectedRoi.SearchRoi;
                int relX = x - searchRoi.X;
                int relY = y - searchRoi.Y;

                // 검색 ROI 범위 체크
                if (relX < 0 || relY < 0 || relX + w > searchRoi.W || relY + h > searchRoi.H)
                {
                    MessageBox.Show("템플릿 ROI는 검색 ROI 내부에 있어야 합니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                SelectedRoi.TemplateRoi = new RoiData
                {
                    Id = $"template_{SelectedRoi.Roi.Id}",
                    Name = $"Template ROI {Rois.Count}",
                    X = relX,
                    Y = relY,
                    W = w,
                    H = h
                };

                // UI 업데이트를 위해 SelectedRoi를 다시 설정
                var currentSelected = SelectedRoi;
                SelectedRoi = null;
                SelectedRoi = currentSelected;

                Console.WriteLine($"[ViewModel] Template ROI Added: {relX},{relY} {w}x{h} (relative to Search ROI)");
            }
            else
            {
                // 기존 방식: 단일 ROI
                var newRoi = new PatternItem
                {
                    Roi = new RoiData
                    {
                        Id = GetNextRoiId(),
                        Name = GetNextRoiName(),
                        X = x,
                        Y = y,
                        W = w,
                        H = h
                    },
                    MinScore = 0.8,
                    MaxScore = 1.0,
                    MaxAngle = 10.0,
                    IsGrayScale = true,
                    IsBinarize = false
                };

                Rois.Add(newRoi);
                SelectedRoi = newRoi;
                Console.WriteLine($"[ViewModel] ROI Added: {x},{y} {w}x{h}");
            }
        }

        [RelayCommand]
        private void SetSearchRoiMode()
        {
            CurrentRoiMode = RoiMode.SearchRoi;
            Console.WriteLine("[ViewModel] Search ROI Mode Activated");
        }

        [RelayCommand]
        private void SetTemplateRoiMode()
        {
            if (SelectedRoi == null || SelectedRoi.SearchRoi == null)
            {
                MessageBox.Show("먼저 검색 ROI를 선택하고 설정해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            CurrentRoiMode = RoiMode.TemplateRoi;
            Console.WriteLine("[ViewModel] Template ROI Mode Activated");
        }

        [RelayCommand]
        private void AddRoi()
        {
            // 버튼으로 추가 시 기본 위치(0,0)에 생성
            AddNewRoiFromDrag(50, 50, 200, 200);
        }

        [RelayCommand]
        private void RemoveRoi()
        {
            if (SelectedRoi != null)
            {
                Rois.Remove(SelectedRoi);
                SelectedRoi = Rois.FirstOrDefault();
            }
        }

        private string GetNextRoiId()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                var id = item?.Roi?.Id;
                if (string.IsNullOrEmpty(id)) continue;

                // 숫자 추출 (pm_01 -> 1)
                var digits = new string(id.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n))
                {
                    if (n > max) max = n;
                }
            }
            return $"pm_{max + 1:00}";
        }

        private string GetNextRoiName()
        {
            // ID와 동일한 로직으로 카운팅
            int max = 0;
            foreach (var item in Rois)
            {
                var name = item?.Roi?.Name;
                if (string.IsNullOrEmpty(name)) continue;

                var digits = new string(name.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n))
                {
                    if (n > max) max = n;
                }
            }
            return $"Pattern ROI {max + 1}";
        }

        // ---------------------------------------------------------------------
        // [4] 저장 및 닫기
        // ---------------------------------------------------------------------
        [RelayCommand]
        private Task Save(Window window)
        {
            if (_currentInfo == null) return Task.CompletedTask;

            JObject existingParams = _currentInfo.Parameters as JObject ?? new JObject();

            // 1. 현재 ROI 리스트와 글로벌 설정 저장
            var patternParams = new PatternParams
            {
                RoiList = Rois.ToList()
                // 추후 GlobalBlurLevel 등도 여기에 추가
            };

            // 디버깅: ROI 리스트 상태 확인
            Console.WriteLine($"[Save] ROI 개수: {Rois.Count}");
            foreach (var roi in Rois)
            {
                Console.WriteLine($"[Save] ROI: {roi.Roi?.Name}, SearchRoi: {roi.SearchRoi?.Name}, TemplateRoi: {roi.TemplateRoi?.Name}");
                if (roi.SearchRoi != null)
                {
                    Console.WriteLine($"[Save]   SearchRoi: {roi.SearchRoi.X},{roi.SearchRoi.Y} {roi.SearchRoi.W}x{roi.SearchRoi.H}");
                }
                if (roi.TemplateRoi != null)
                {
                    Console.WriteLine($"[Save]   TemplateRoi: {roi.TemplateRoi.X},{roi.TemplateRoi.Y} {roi.TemplateRoi.W}x{roi.TemplateRoi.H}");
                }
            }

            var newJson = JObject.FromObject(patternParams);

            // 디버깅: JSON 직렬화 결과 확인
            Console.WriteLine("[Save] 직렬화된 JSON: " + newJson.ToString(Formatting.Indented));

            // 2. 기존 데이터와 병합 (이미지 경로 등 유지)
            existingParams.Merge(newJson, new JsonMergeSettings
            {
                MergeArrayHandling = MergeArrayHandling.Replace
            });

            _currentInfo.Parameters = existingParams;

            Console.WriteLine("[Save] 최종 저장 JSON: " + _currentInfo.Parameters?.ToString(Formatting.Indented));

            // TODO: 실제 DB 업데이트 호출 필요
            // await _infoService.UpdateInfoAsync(_currentInfo); 

            MessageBox.Show("설정이 저장되었습니다.");
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(true));
            return Task.CompletedTask;
        }

        [RelayCommand]
        private void Close(Window window)
        {
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(false));
        }

        // [5] 테스트 실행 (Vision Engine 연동)
        [RelayCommand]
        private async Task Test()
        {
            // 결과 뷰 모드로 전환 (별도 창 대신 기존 창 내에서 전환)
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _testExecutionHelper.EnterTestMode();
            });
        }

        // ---------------------------------------------------------------------
        // [Helpers] 이미지 로드 유틸
        // ---------------------------------------------------------------------
        private BitmapImage? LoadBitmapFromPath(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private BitmapImage? LoadBitmapFromBytes(byte[] bytes)
        {
            try
            {
                using (var ms = new MemoryStream(bytes))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = ms;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }
    }
}