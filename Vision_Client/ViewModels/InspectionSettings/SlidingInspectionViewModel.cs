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
using Vision_Client.Models;
using Vision_Client.Services;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Common;
using Vision_Client.Helpers;

namespace Vision_Client.ViewModels.InspectionSettings
{
    /// <summary>
    /// 슬라이딩 윈도우 검사 설정 ViewModel
    /// 검색 영역(Search ROI)과 패턴 영역(Pattern ROI) 2개를 지정하여 검사
    /// </summary>
    public partial class SlidingInspectionViewModel : ObservableObject, ITestExecutionViewModel
    {
        private Info? _currentInfo;
        private List<Info>? _workList;
        private readonly InfoService _infoService = new InfoService();
        private readonly InspectionService _inspectionService = new InspectionService();
        private readonly ImageUploadService _imageUploadService = new ImageUploadService();
        private readonly TestExecutionHelper _testExecutionHelper = new TestExecutionHelper();

        // ===================== 화면 바인딩 속성 =====================

        [ObservableProperty]
        private BitmapSource? _displayImage;

        // 이미지 크기 (스크린 좌표 변환용)
        public double ImageWidth => DisplayImage?.PixelWidth ?? 0;
        public double ImageHeight => DisplayImage?.PixelHeight ?? 0;

        partial void OnDisplayImageChanged(BitmapSource? value)
        {
            OnPropertyChanged(nameof(ImageWidth));
            OnPropertyChanged(nameof(ImageHeight));
            
            // 이미지가 로드되면 ROI 위치 업데이트를 위해 Rois 컬렉션을 재설정하여 바인딩 갱신
            if (value != null && Rois != null && Rois.Count > 0)
            {
                // 컬렉션을 재설정하여 모든 바인딩 갱신
                var roisCopy = Rois.ToList();
                Rois.Clear();
                foreach (var roi in roisCopy)
                {
                    Rois.Add(roi);
                }
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TotalRoisCount))]
        private ObservableCollection<SlidingItem> _rois = new();

        [ObservableProperty]
        private SlidingItem? _selectedRoi;

        public string TotalRoisCount => $"Total: {Rois.Count}";

        // ===================== ROI 편집 모드 =====================
        // 검색 영역 또는 패턴 영역 중 어떤 것을 편집 중인지
        [ObservableProperty]
        private string _currentEditMode = "Search"; // "Search" or "Pattern"

        [ObservableProperty]
        private bool _isEditingSearchRoi = true;

        [ObservableProperty]
        private bool _isEditingPatternRoi = false;

        // 폴리곤 모드 (패턴 ROI 그리기 모드)
        [ObservableProperty]
        private bool _isPolygonMode = false;

        partial void OnIsEditingSearchRoiChanged(bool value)
        {
            if (value)
            {
                IsEditingPatternRoi = false;
                CurrentEditMode = "Search";
                IsPolygonMode = false; // 검색 ROI 선택 시 폴리곤 모드 OFF
            }
        }

        partial void OnIsEditingPatternRoiChanged(bool value)
        {
            if (value)
            {
                IsEditingSearchRoi = false;
                CurrentEditMode = "Pattern";
                IsPolygonMode = true; // 패턴 ROI 선택 시 폴리곤 모드 자동 ON
            }
        }

        // ===================== 전처리 설정 =====================
        [ObservableProperty] private bool _isPreprocessingEnabled = false;
        [ObservableProperty] private int _blurLevel = 0;
        [ObservableProperty] private int _thresholdLevel = 128;

        // ===================== 테스트 실행 관련 =====================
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

        // ===================== 생성자 =====================
        public SlidingInspectionViewModel()
        {
            _testExecutionHelper.PropertyChanged += (s, e) =>
            {
                OnPropertyChanged(e.PropertyName);
            };
        }

        // ===================== 명령 =====================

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
        /// 슬라이딩 윈도우 검사 실행
        /// </summary>
        [RelayCommand]
        private async Task RunInspectionAsync()
        {
            if (IsInspectionRunning) return;

            var validImages = _testExecutionHelper.GetValidImages();
            if (validImages.Count == 0)
            {
                MessageBox.Show("검사할 이미지가 없습니다. 이미지를 추가해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (Rois == null || Rois.Count == 0)
            {
                MessageBox.Show("검사할 ROI 영역이 설정되지 않았습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_currentInfo == null)
            {
                MessageBox.Show("검사 정보를 찾을 수 없습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // 템플릿 이미지 경로 찾기
            string? templateImagePath = await GetTemplateImagePathAsync();
            if (string.IsNullOrWhiteSpace(templateImagePath))
            {
                MessageBox.Show("기준 이미지가 설정되지 않았습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                IsInspectionRunning = true;
                _testExecutionHelper.ClearResultImages();

                int successCount = 0;
                int failCount = 0;

                foreach (var imageItem in validImages)
                {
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

                    // 슬라이딩 윈도우 검사 실행
                    var response = await _inspectionService.RunSlidingInspectionAsync(
                        templateImagePath: templateImagePath,
                        testImagePath: testImagePath,
                        slidingItems: Rois.ToList(),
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

                _testExecutionHelper.ShowFirstResultImage();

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

        private async Task<string?> GetTemplateImagePathAsync()
        {
            try
            {
                Info? refImageStep = null;

                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep == null && _currentInfo != null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep != null && refImageStep.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var token))
                        return token.ToString();
                }

                if (_currentInfo?.Parameters is JObject selfObj)
                {
                    if (selfObj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var token))
                        return token.ToString();
                }
            }
            catch (Exception ex)
            {
            }

            return null;
        }

        // ===================== 이미지 불러오기 =====================

        [RelayCommand]
        private void LoadImage()
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp|모든 파일|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(openFileDialog.FileName, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    DisplayImage = bitmap;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"이미지 로드 실패: {ex.Message}");
                }
            }
        }

        [RelayCommand]
        private async Task LoadReferenceImage()
        {
            if (_currentInfo == null)
            {
                MessageBox.Show("Info 정보가 없습니다.");
                return;
            }

            try
            {
                string? serverPath = null;
                string? localPath = null;

                // WorkList에서 image 타입 찾기
                Info? refImageStep = null;
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep == null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps?.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep?.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                        serverPath = sToken.ToString();
                    if (obj.TryGetValue("TemplateImageLocalPath", StringComparison.OrdinalIgnoreCase, out var lToken))
                        localPath = lToken.ToString();
                }

                if (string.IsNullOrWhiteSpace(serverPath) && string.IsNullOrWhiteSpace(localPath))
                {
                    MessageBox.Show("기준 이미지가 설정되지 않았습니다. 먼저 기준 이미지를 등록해주세요.");
                    return;
                }

                BitmapImage? loadedImage = null;

                // 로컬 우선
                if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
                {
                    loadedImage = LoadBitmapFromPath(localPath);
                }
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

        // ===================== 데이터 로드/저장 =====================

        public void LoadData(Info info, List<Info>? workList = null)
        {
            _currentInfo = info;
            _workList = workList;

            var p = info.GetParams<SlidingParams>();

            if (p == null)
            {
                if (info.Parameters != null && info.Parameters.Type == JTokenType.Array)
                {
                    var list = info.Parameters.ToObject<List<SlidingItem>>() ?? new List<SlidingItem>();
                    p = new SlidingParams { RoiList = list };
                }
                else
                {
                    p = new SlidingParams();
                }
            }
            else if (p.RoiList == null)
            {
                p.RoiList = new List<SlidingItem>();
            }

            Rois.Clear();
            if (p.RoiList != null && p.RoiList.Count > 0)
            {
                foreach (var item in p.RoiList)
                {
                    if (item.Roi == null) item.Roi = new SlidingRoiData();
                    if (string.IsNullOrWhiteSpace(item.Roi.Id)) item.Roi.Id = GetNextRoiId();
                    if (string.IsNullOrWhiteSpace(item.Roi.Name)) item.Roi.Name = GetNextRoiName();
                    Rois.Add(item);
                }
            }

            if (Rois.Count > 0) SelectedRoi = Rois[0];

            Task.Run(async () => await LoadReferenceImage());
        }

        // ===================== ROI 관리 =====================

        /// <summary>
        /// 마우스 드래그로 검색 ROI 추가/업데이트
        /// </summary>
        public void AddOrUpdateRoiFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            if (!IsEditingSearchRoi) return; // 검색 영역 편집 모드일 때만

            // 검색 ROI 편집 모드에서는 항상 새로운 ROI 생성
            // (기존 ROI를 수정하려면 선택 후 리사이즈/이동 사용)
            var newRoi = new SlidingItem
            {
                Roi = new SlidingRoiData
                {
                    Id = GetNextRoiId(),
                    Name = GetNextRoiName()
                },
                MinScore = 0.8,
                MaxScore = 1.0,
                Threshold = 0.8
            };
            
            // 검색 영역 설정
            newRoi.Roi.SearchX = x;
            newRoi.Roi.SearchY = y;
            newRoi.Roi.SearchW = w;
            newRoi.Roi.SearchH = h;
            
            Rois.Add(newRoi);
            SelectedRoi = newRoi;
        }

        /// <summary>
        /// 패턴 폴리곤에 포인트 추가
        /// </summary>
        public void AddPatternPolygonPoint(int x, int y)
        {
            if (SelectedRoi == null)
            {
                // 새 ROI 생성
                var newRoi = new SlidingItem
                {
                    Roi = new SlidingRoiData
                    {
                        Id = GetNextRoiId(),
                        Name = GetNextRoiName()
                    },
                    MinScore = 0.8,
                    MaxScore = 1.0,
                    Threshold = 0.8
                };
                Rois.Add(newRoi);
                SelectedRoi = newRoi;
            }

            if (SelectedRoi.Roi.PatternPolygonPoints == null)
            {
                SelectedRoi.Roi.PatternPolygonPoints = new ObservableCollection<PolygonPoint>();
            }

            SelectedRoi.Roi.PatternPolygonPoints.Add(new PolygonPoint(x, y));
            SelectedRoi.Roi.UpdateBoundingBoxFromPolygon();
            // 포인트 추가 시 저장 상태 초기화
            SelectedRoi.Roi.IsPolygonSaved = false;
        }

        /// <summary>
        /// 패턴 폴리곤 포인트 삭제
        /// </summary>
        public void RemovePatternPolygonPoint(PolygonPoint point)
        {
            if (SelectedRoi?.Roi?.PatternPolygonPoints != null)
            {
                SelectedRoi.Roi.PatternPolygonPoints.Remove(point);
                SelectedRoi.Roi.UpdateBoundingBoxFromPolygon();
                // 포인트 삭제 시 저장 상태 초기화
                SelectedRoi.Roi.IsPolygonSaved = false;
            }
        }

        /// <summary>
        /// 패턴 폴리곤 초기화
        /// </summary>
        public void ClearPatternPolygon()
        {
            if (SelectedRoi?.Roi?.PatternPolygonPoints != null)
            {
                SelectedRoi.Roi.PatternPolygonPoints.Clear();
            }
        }

        // 폴리곤 모드 토글 명령 제거됨 - 패턴 ROI 라디오 버튼이 자동으로 토글

        /// <summary>
        /// 패턴 폴리곤 완성 (저장 버튼 클릭 시) - 코드 비하인드에서 호출
        /// </summary>
        public void CompletePatternPolygonFromDrawing(List<System.Windows.Point> screenPoints)
        {
            if (SelectedRoi == null || SelectedRoi.Roi == null)
            {
                MessageBox.Show("ROI가 선택되지 않았습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (screenPoints == null || screenPoints.Count < 3)
            {
                MessageBox.Show("최소 3개 이상의 점이 필요합니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 화면 좌표를 이미지 좌표로 변환하는 것은 코드 비하인드에서 처리
            // 여기서는 완성 후 처리만 수행
            IsPolygonMode = false;
        }

        /// <summary>
        /// 패턴 폴리곤 완성 (저장 버튼 클릭 시) - 기존 방식 호환
        /// </summary>
        [RelayCommand]
        private void CompletePatternPolygon()
        {
            if (SelectedRoi?.Roi?.PatternPolygonPoints == null || SelectedRoi.Roi.PatternPolygonPoints.Count < 3)
            {
                MessageBox.Show("최소 3개 이상의 점이 필요합니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 바운딩 박스 업데이트
            SelectedRoi.Roi.UpdateBoundingBoxFromPolygon();
            
            // 폴리곤 저장 상태로 표시 (영역이 채워져서 보이도록)
            SelectedRoi.Roi.IsPolygonSaved = true;
            
            // 폴리곤 모드 종료
            IsPolygonMode = false;
            
            MessageBox.Show($"폴리곤이 완성되었습니다. (점 {SelectedRoi.Roi.PatternPolygonPoints.Count}개)", "완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>
        /// 패턴 폴리곤 취소
        /// </summary>
        [RelayCommand]
        private void CancelPatternPolygon()
        {
            if (SelectedRoi?.Roi?.PatternPolygonPoints != null && SelectedRoi.Roi.PatternPolygonPoints.Count > 0)
            {
                var result = MessageBox.Show("작성 중인 폴리곤을 취소하시겠습니까?", "확인", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result == MessageBoxResult.Yes)
                {
                    ClearPatternPolygon();
                    // 저장 상태 초기화
                    if (SelectedRoi?.Roi != null)
                    {
                        SelectedRoi.Roi.IsPolygonSaved = false;
                    }
                }
            }
            
            // 폴리곤 모드 종료
            IsPolygonMode = false;
        }

        [RelayCommand]
        private void AddRoi()
        {
            var newRoi = new SlidingItem
            {
                Roi = new SlidingRoiData
                {
                    Id = GetNextRoiId(),
                    Name = GetNextRoiName(),
                    SearchX = 50, SearchY = 50, SearchW = 300, SearchH = 300,
                    PatternX = 100, PatternY = 100, PatternW = 100, PatternH = 100
                },
                MinScore = 0.8,
                MaxScore = 1.0,
                Threshold = 0.8
            };
            Rois.Add(newRoi);
            SelectedRoi = newRoi;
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
                var digits = new string(id.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n) && n > max) max = n;
            }
            return $"sw_{max + 1:00}";
        }

        private string GetNextRoiName()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                var name = item?.Roi?.Name;
                if (string.IsNullOrEmpty(name)) continue;
                var digits = new string(name.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n) && n > max) max = n;
            }
            return $"Sliding ROI {max + 1}";
        }

        // ===================== 저장/닫기 =====================

        [RelayCommand]
        private Task Save(Window window)
        {
            if (_currentInfo == null) return Task.CompletedTask;

            JObject existingParams = _currentInfo.Parameters as JObject ?? new JObject();

            var slidingParams = new SlidingParams
            {
                RoiList = Rois.ToList()
            };

            var newJson = JObject.FromObject(slidingParams);
            existingParams.Merge(newJson, new JsonMergeSettings
            {
                MergeArrayHandling = MergeArrayHandling.Replace
            });

            _currentInfo.Parameters = existingParams;

            MessageBox.Show("설정이 저장되었습니다.");
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(true));
            return Task.CompletedTask;
        }

        [RelayCommand]
        private void Close(Window window)
        {
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(false));
        }

        [RelayCommand]
        private async Task Test()
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _testExecutionHelper.EnterTestMode();
            });
        }

        // ===================== 헬퍼 =====================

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
