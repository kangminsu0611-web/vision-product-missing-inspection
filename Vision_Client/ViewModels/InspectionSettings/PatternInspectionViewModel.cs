using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Windows;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public enum RoiMode
    {
        None,           // 모드 없음 (기존 방식)
        SearchRoi,      // 검색 ROI 모드 (파란색)
        TemplateRoi     // 템플릿 ROI 모드 (빨간색)
    }

    public partial class PatternInspectionViewModel : BaseInspectionViewModel<PatternItem, PatternParams>
    {

        // ROI 모드 (검색 ROI / 템플릿 ROI)
        [ObservableProperty] private RoiMode _currentRoiMode = RoiMode.None;

        // [글로벌 전처리 설정 (Global Preprocessing)]
        [ObservableProperty] private bool _isPreprocessingEnabled = false;
        [ObservableProperty] private int _blurLevel = 0;


        // Pattern 검사 ROI 앞 접두사 지정 : pm_01 형식
        protected override string GetRoiIdPrefix() => "pm_";

        // Pattern 검사 ROI 이름 지정 : Pattern ROI 1 형식
        protected override string GetRoiNamePrefix() => "Pattern ROI";


        // Rois 컬렉션 → PatternParams 변환 (Save 시 호출)
        protected override PatternParams CreateParamsFromRois()
        {
            return new PatternParams
            {
                RoiList = Rois.ToList()
            };
        }

        // 기준 이미지 경로 찾기 (Pattern 검사는 템플릿 경로 필요)
        private async Task<string?> GetTemplateImagePathAsync()
        {
            if (_currentInfo == null) return null;

            try
            {
                Info? refImageStep = null;

                // WorkList에서 찾기
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                // DB에서 찾기
                if (refImageStep == null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps?.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 경로 추출
                if (refImageStep?.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var token))
                        return token.ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] 템플릿 경로 탐색 실패: {ex.Message}");
            }

            return null;
        }

        // 단일 검사 실행 (Pattern 검사)
        protected override async Task<InspectionService.InspectionResponse?> RunSingleInspection(string testImagePath)
        {
            // 1. 기준 이미지 경로 찾기
            string? templateImagePath = await GetTemplateImagePathAsync();
            if (string.IsNullOrWhiteSpace(templateImagePath))
            {
                return null;
            }

            // 2. ROI 설정값을 ROISetting 리스트로 변환
            var roiSettings = new List<ROISetting>();

            foreach (var patternItem in Rois)
            {
                // 2단계 ROI 방식 체크
                bool isTwoStageRoi = patternItem.SearchRoi != null && patternItem.TemplateRoi != null;

                if (isTwoStageRoi)
                {
                    // 검색 ROI + 템플릿 ROI (상대 좌표)
                    var roiSetting = new ROISetting
                    {
                        Name = patternItem.SearchRoi.Name ?? $"ROI_{roiSettings.Count + 1}",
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

                    // ★ 2단계 ROI 로그 ★
                    Console.WriteLine($"[RunInspection] 2단계 ROI 전송:");
                    Console.WriteLine($"  SearchRoi: {roiSetting.SearchRoiX},{roiSetting.SearchRoiY} {roiSetting.SearchRoiWidth}x{roiSetting.SearchRoiHeight} (절대 좌표)");
                    Console.WriteLine($"  TemplateRoi: {roiSetting.TemplateRoiX},{roiSetting.TemplateRoiY} {roiSetting.TemplateRoiWidth}x{roiSetting.TemplateRoiHeight} (상대 좌표)");
                    
                    roiSettings.Add(roiSetting);
                }
                else
                {
                    // 기존 방식: 단일 ROI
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

                    // ★ 단일 ROI 로그 ★
                    Console.WriteLine($"[RunInspection] 단일 ROI 전송: {roiSetting.X},{roiSetting.Y} {roiSetting.Width}x{roiSetting.Height}");

                    roiSettings.Add(roiSetting);
                }
            }

            // ★ 총 ROI 개수 로그 ★
            Console.WriteLine($"[RunInspection] 총 {roiSettings.Count}개 ROI 설정 전송 준비 완료");

            // 3. 패턴 검사 API 호출
            return await _inspectionService.RunPatternInspectionAsync(
                templateImagePath: templateImagePath,
                testImagePath: testImagePath,
                roiSettings: roiSettings,
                inspectionId: _currentInfo?.Id ?? 1
            );
        }

        // PatternParams 파싱 (Load 시 호출)
        protected override void ParseParams(PatternParams p)
        {
            // null 체크
            if (p.RoiList == null)
                p.RoiList = new List<PatternItem>();

            // ROI 리스트 파싱
            foreach (var pattern in p.RoiList)
            {
                // 1. Roi 기본 객체 초기화
                if (pattern.Roi == null)
                    pattern.Roi = new RoiData();

                // 2. ID/Name 자동 생성
                if (string.IsNullOrWhiteSpace(pattern.Roi.Id))
                    pattern.Roi.Id = GetNextRoiId();  // Base 메서드 사용
                if (string.IsNullOrWhiteSpace(pattern.Roi.Name))
                    pattern.Roi.Name = GetNextRoiName();  // Base 메서드 사용

                // 3. SearchRoi ID/Name 자동 생성 (2단계 ROI 방식)
                if (pattern.SearchRoi != null)
                {
                    if (string.IsNullOrWhiteSpace(pattern.SearchRoi.Id))
                        pattern.SearchRoi.Id = $"search_{pattern.Roi.Id}";
                    if (string.IsNullOrWhiteSpace(pattern.SearchRoi.Name))
                        pattern.SearchRoi.Name = $"Search ROI {Rois.Count + 1}";
                }

                // 4. TemplateRoi ID/Name 자동 생성
                if (pattern.TemplateRoi != null)
                {
                    if (string.IsNullOrWhiteSpace(pattern.TemplateRoi.Id))
                        pattern.TemplateRoi.Id = $"template_{pattern.Roi.Id}";
                    if (string.IsNullOrWhiteSpace(pattern.TemplateRoi.Name))
                        pattern.TemplateRoi.Name = $"Template ROI {Rois.Count + 1}";
                }

                // 5. Rois 컬렉션에 추가
                Rois.Add(pattern);
            }
        }

                
        protected override void OnBeforeParse(Info info, PatternParams p)
        {
            // 원본 JSON 로그
            Console.WriteLine("[Load] 원본 JSON: " + info.Parameters?.ToString(Formatting.Indented));
            Console.WriteLine("[Load] GetParams 결과: " + (p != null ? $"RoiList.Count={p.RoiList?.Count}" : "null"));

            // JArray 호환성 체크 로그
            if (info.Parameters != null && info.Parameters.Type == JTokenType.Array)
            {
                Console.WriteLine("[Load] JArray 형식 감지 - 호환성 처리 진행");
            }
        }

        protected override void OnAfterParse(PatternParams p)
        {
            // 파싱 완료 후 ROI 상태 로그
            if (p.RoiList != null)
            {
                Console.WriteLine($"[Load] 로드된 ROI 개수: {p.RoiList.Count}");
                foreach (var roi in Rois)  // ← Rois 컬렉션 사용 (ID/Name 자동 부여 후)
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
        }

        protected override void OnBeforeSave(PatternParams p)
        {
            // 저장 전 ROI 리스트 상태 로그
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

            // 직렬화된 JSON 로그
            var newJson = JObject.FromObject(p);
            Console.WriteLine("[Save] 직렬화된 JSON: " + newJson.ToString(Formatting.Indented));
        }

        protected override void OnAfterSave(Info info)
        {
            // 최종 저장 JSON 로그
            Console.WriteLine("[Save] 최종 저장 JSON: " + info.Parameters?.ToString(Formatting.Indented));
        }

        // ---------------------------------------------------------------------
        // ROI 관리 (추가/삭제/ID생성)
        // ---------------------------------------------------------------------

        // 마우스 드래그로 ROI 추가 (View에서 호출)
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
        private void SetSearchRoiMode()     // 검색 ROI 모드 설정
        {
            CurrentRoiMode = RoiMode.SearchRoi;
            Console.WriteLine("[ViewModel] Search ROI Mode Activated");
        }

        [RelayCommand]
        private void SetTemplateRoiMode()   // 템플릿 ROI 모드 설정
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
        private void AddRoi()               // 버튼으로 ROI 추가
        {
            // 버튼으로 추가 시 기본 위치(0,0)에 생성
            AddNewRoiFromDrag(50, 50, 200, 200);
        }

        [RelayCommand]
        private void RemoveRoi()            // 선택된 ROI 삭제
        {
            if (SelectedRoi != null)
            {
                Rois.Remove(SelectedRoi);
                SelectedRoi = Rois.FirstOrDefault();
            }
        }
    }
}