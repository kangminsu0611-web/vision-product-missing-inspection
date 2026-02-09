using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json.Linq;
using System.Collections.ObjectModel;
using System.Windows;
using Vision_Client.Models;
using static Vision_Client.Services.InspectionService;

namespace Vision_Client.ViewModels.InspectionSettings
{
    /// <summary>
    /// 슬라이딩 윈도우 검사 ViewModel (Base 상속으로 중복 제거)
    /// - 고유 기능: 검색 ROI + 패턴 폴리곤, 전처리 설정
    /// </summary>
    public partial class SlidingInspectionViewModel : BaseInspectionViewModel<SlidingItem, SlidingParams>
    {
        // ========== 고유 속성 (Sliding 검사만 사용) ==========

        // ROI 편집 모드
        [ObservableProperty] private string _currentEditMode = "Search";
        [ObservableProperty] private bool _isEditingSearchRoi = true;
        [ObservableProperty] private bool _isEditingPatternRoi = false;
        [ObservableProperty] private bool _isPolygonMode = false;

        // 전처리 설정
        [ObservableProperty] private bool _isPreprocessingEnabled = false;
        [ObservableProperty] private int _blurLevel = 0;
        [ObservableProperty] private int _thresholdLevel = 128;

        // 이미지 크기 (폴리곤 좌표 변환용)
        public double ImageWidth => DisplayImage?.PixelWidth ?? 0;
        public double ImageHeight => DisplayImage?.PixelHeight ?? 0;

        // ========== 생성자 (DisplayImage 변경 감지 추가) ==========

        public SlidingInspectionViewModel()
        {
            // DisplayImage 변경 시 이미지 크기 갱신 + ROI 리프레시
            this.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(DisplayImage))
                {
                    OnPropertyChanged(nameof(ImageWidth));
                    OnPropertyChanged(nameof(ImageHeight));

                    if (DisplayImage != null && Rois != null && Rois.Count > 0)
                    {
                        var roisCopy = Rois.ToList();
                        Rois.Clear();
                        foreach (var roi in roisCopy)
                        {
                            Rois.Add(roi);
                        }
                    }
                }
            };
        }

        // ========== 편집 모드 연동 ==========

        partial void OnIsEditingSearchRoiChanged(bool value)
        {
            if (value)
            {
                IsEditingPatternRoi = false;
                CurrentEditMode = "Search";
                IsPolygonMode = false;
            }
        }

        partial void OnIsEditingPatternRoiChanged(bool value)
        {
            if (value)
            {
                IsEditingSearchRoi = false;
                CurrentEditMode = "Pattern";
                IsPolygonMode = true;
            }
        }

        // ========== 추상 메서드 구현 ==========

        protected override string GetRoiIdPrefix() => "sw_";

        protected override string GetRoiNamePrefix() => "Sliding ROI";

        protected override SlidingParams CreateParamsFromRois()
        {
            return new SlidingParams { RoiList = Rois.ToList() };
        }

        protected override void ParseParams(SlidingParams p)
        {
            if (p.RoiList == null)
                p.RoiList = new List<SlidingItem>();

            foreach (var item in p.RoiList)
            {
                if (item.Roi == null) 
                    item.Roi = new SlidingRoiData();
                if (string.IsNullOrWhiteSpace(item.Roi.Id)) 
                    item.Roi.Id = GetNextRoiId();
                if (string.IsNullOrWhiteSpace(item.Roi.Name)) 
                    item.Roi.Name = GetNextRoiName();

                Rois.Add(item);
            }
        }

        protected override async Task<InspectionResponse?> RunSingleInspection(string testImagePath)
        {
            // 1. 템플릿 이미지 경로 찾기
            string? templateImagePath = await GetTemplateImagePathAsync();
            if (string.IsNullOrWhiteSpace(templateImagePath))
            {
                return null;
            }

            // 2. 슬라이딩 검사 API 호출
            return await _inspectionService.RunSlidingInspectionAsync(
                templateImagePath: templateImagePath,
                testImagePath: testImagePath,
                slidingItems: Rois.ToList(),
                inspectionId: _currentInfo?.Id ?? 1
            );
        }

        // ========== 고유 메서드 (Sliding 전용) ==========

        /// <summary>
        /// 템플릿 이미지 경로 찾기 (Sliding도 템플릿 필요)
        /// </summary>
        private async Task<string?> GetTemplateImagePathAsync()
        {
            if (_currentInfo == null) return null;

            try
            {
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
                Console.WriteLine($"[Sliding] 템플릿 경로 탐색 실패: {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// 마우스 드래그로 검색 ROI 추가 (View에서 호출)
        /// </summary>
        public void AddNewRoiFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            if (!IsEditingSearchRoi) return;

            var newRoi = new SlidingItem
            {
                Roi = new SlidingRoiData
                {
                    Id = GetNextRoiId(),
                    Name = GetNextRoiName(),
                    SearchX = x,
                    SearchY = y,
                    SearchW = w,
                    SearchH = h
                },
                MinScore = 0.8,
                MaxScore = 1.0,
                Threshold = 0.8
            };

            Rois.Add(newRoi);
            SelectedRoi = newRoi;
        }

        /// <summary>
        /// 패턴 폴리곤 포인트 추가 (View에서 호출)
        /// </summary>
        public void AddPatternPolygonPoint(int x, int y)
        {
            if (SelectedRoi == null)
            {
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

        /// <summary>
        /// 패턴 폴리곤 완성 (코드 비하인드에서 호출)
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

            IsPolygonMode = false;
        }

        [RelayCommand]
        private void CompletePatternPolygon()
        {
            if (SelectedRoi?.Roi?.PatternPolygonPoints == null || SelectedRoi.Roi.PatternPolygonPoints.Count < 3)
            {
                MessageBox.Show("최소 3개 이상의 점이 필요합니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SelectedRoi.Roi.UpdateBoundingBoxFromPolygon();
            SelectedRoi.Roi.IsPolygonSaved = true;
            IsPolygonMode = false;

            MessageBox.Show($"폴리곤이 완성되었습니다. (점 {SelectedRoi.Roi.PatternPolygonPoints.Count}개)", "완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        [RelayCommand]
        private void CancelPatternPolygon()
        {
            if (SelectedRoi?.Roi?.PatternPolygonPoints != null && SelectedRoi.Roi.PatternPolygonPoints.Count > 0)
            {
                var result = MessageBox.Show("작성 중인 폴리곤을 취소하시겠습니까?", "확인", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result == MessageBoxResult.Yes)
                {
                    ClearPatternPolygon();
                    if (SelectedRoi?.Roi != null)
                    {
                        SelectedRoi.Roi.IsPolygonSaved = false;
                    }
                }
            }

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
    }
}
