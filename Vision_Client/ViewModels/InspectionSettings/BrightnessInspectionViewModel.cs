using CommunityToolkit.Mvvm.Input;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public partial class BrightnessInspectionViewModel : BaseInspectionViewModel<BrightnessItem, BrightnessParams>
    {

        // Brightness 검사 ROI 앞 접두사 지정 : br_01 형식
        protected override string GetRoiIdPrefix() => "br_";

        // Brightness 검사 ROI 이름 지정 : Brightness ROI 1 형식
        protected override string GetRoiNamePrefix() => "Brightness ROI";

        // Rois 컬렉션 → BrightnessParams 변환 (Save 시 호출)
        protected override BrightnessParams CreateParamsFromRois()
        {
            return new BrightnessParams
            {
                RoiList = Rois.ToList()
            };
        }

        // 단일 검사 실행 (Brightness 검사)
        protected override async Task<InspectionService.InspectionResponse?> RunSingleInspection(string testImagePath)
        {
            // 1. ROI 설정값을 ROISetting 리스트로 변환
            var roiSettings = new List<ROISetting>();

            foreach (var brightnessItem in Rois)  // ← brightnessItem 변수명
            {
                if (brightnessItem.Roi == null) continue;

                roiSettings.Add(new ROISetting
                {
                    Name = brightnessItem.Roi.Name ?? $"ROI_{roiSettings.Count + 1}",
                    X = brightnessItem.Roi.X,
                    Y = brightnessItem.Roi.Y,
                    Width = brightnessItem.Roi.W,
                    Height = brightnessItem.Roi.H,
                    InspectionType = "Brightness",
                    RgbMin = brightnessItem.RgbMin,  // Brightness 전용 속성 : RGB 최소값
                    RgbMax = brightnessItem.RgbMax,  // Brightness 전용 속성 : RGB 최대값
                    IsSelected = true
                });
            }

            // 2. 명암 검사 API 호출 (템플릿 이미지 불필요)
            return await _inspectionService.RunBrightnessInspectionAsync(
                testImagePath: testImagePath,
                roiSettings: roiSettings,
                inspectionId: _currentInfo?.Id ?? 1
            );
        }

        // BrightnessParams 파싱 (Load 시 호출)
        protected override void ParseParams(BrightnessParams p)
        {
            // null 체크
            if (p.RoiList == null)
                p.RoiList = new List<BrightnessItem>();

            // ROI 리스트 파싱
            foreach (var brightness in p.RoiList)
            {
                if (brightness.Roi == null)
                    brightness.Roi = new RoiData();

                if (string.IsNullOrWhiteSpace(brightness.Roi.Id))
                    brightness.Roi.Id = GetNextRoiId();
                if (string.IsNullOrWhiteSpace(brightness.Roi.Name))
                    brightness.Roi.Name = GetNextRoiName();

                Rois.Add(brightness);
            }
        }

        protected override void OnBeforeParse(Info info, BrightnessParams p)
        {
            Console.WriteLine($"[Brightness] 로드 시작: RoiList.Count={p.RoiList?.Count}");
        }

        protected override void OnAfterParse(BrightnessParams p)
        {
            Console.WriteLine($"[Brightness] 로드 완료: {Rois.Count}개 ROI");
            foreach (var roi in Rois)
            {
                Console.WriteLine($"  - {roi.Roi?.Name}: RGB {roi.RgbMin}~{roi.RgbMax}");
            }
        }

        protected override void OnBeforeSave(BrightnessParams p)
        {
            Console.WriteLine($"[Brightness] 저장 시작: {Rois.Count}개 ROI");
        }

        protected override void OnAfterSave(Info info)
        {
            Console.WriteLine("[Brightness] 저장 완료");
        }

        // 마우스 드래그로 ROI 추가 (View에서 호출)
        public override void AddNewRoiFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;

            var newRoi = new BrightnessItem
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
                RgbMin = 0.0,
                RgbMax = 60.0
            };

            Rois.Add(newRoi);
            SelectedRoi = newRoi;
            Console.WriteLine($"[ViewModel] ROI Added: {x},{y} {w}x{h}");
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
                SelectedRoi = Rois.FirstOrDefault()!; // null이면 빈 컬렉션이므로 안전
            }
        }
    }
}