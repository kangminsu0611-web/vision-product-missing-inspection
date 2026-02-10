using CommunityToolkit.Mvvm.Input;
using Vision_Client.Models.Inspection.Saturation;
using Vision_Client.Models.Inspection.Common;
using Vision_Client.Models.Domain;
using Vision_Client.Services.DTOs;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public partial class SaturationInspectionViewModel : BaseInspectionViewModel<SaturationItem, SaturationParams>
    {
        // Saturation 검사 ROI 앞 접두사 지정 : br_01 형식
        protected override string GetRoiIdPrefix() => "st_";

        // Saturation 검사 ROI 이름 지정 : Saturation ROI 1 형식
        protected override string GetRoiNamePrefix() => "Saturation ROI";

        // Rois 컬렉션 → SaturationParams 변환 (Save 시 호출)
        protected override SaturationParams CreateParamsFromRois()
        {
            return new SaturationParams
            {
                RoiList = Rois.ToList()
            };
        }

        // SaturationParams 파싱 (Load 시 호출)
        protected override void ParseParams(SaturationParams p)
        {
            // null 체크
            if (p.RoiList == null)
                p.RoiList = new List<SaturationItem>();

            // ROI 리스트 파싱
            foreach (var saturation in p.RoiList)
            {
                if (saturation.Roi == null)
                    saturation.Roi = new RoiData();

                if (string.IsNullOrWhiteSpace(saturation.Roi.Id))
                    saturation.Roi.Id = GetNextRoiId();
                if (string.IsNullOrWhiteSpace(saturation.Roi.Name))
                    saturation.Roi.Name = GetNextRoiName();

                Rois.Add(saturation);
            }
        }

        // 단일 검사 실행 (Saturation 검사)
        protected override async Task<InspectionResponse?> RunSingleInspection(string testImagePath)
        {
            // Saturation 검사 API 호출 (Rois를 직접 전달!)
            return await _inspectionService.RunSaturationInspectionAsync(
                testImagePath: testImagePath,
                saturationItems: Rois.ToList(),
                inspectionId: _currentInfo?.Id ?? 1
            );
        }

        protected override void OnBeforeParse(Info info, SaturationParams p)
        {
            Console.WriteLine($"[Saturation] 로드 시작: RoiList.Count={p.RoiList?.Count}");
        }

        protected override void OnAfterParse(SaturationParams p)
        {
            Console.WriteLine($"[Saturation] 로드 완료: {Rois.Count}개 ROI");
            foreach (var roi in Rois)
            {
                Console.WriteLine($"  - {roi.Roi?.Name}: SAT {roi.SatMin}~{roi.SatMax}");
            }
        }

        protected override void OnBeforeSave(SaturationParams p)
        {
            Console.WriteLine($"[Saturation] 저장 시작: {Rois.Count}개 ROI");
        }

        protected override void OnAfterSave(Info info)
        {
            Console.WriteLine("[Saturation] 저장 완료");
        }

        // [New] 마우스 드래그로 ROI 추가 (View에서 호출)
        public override void AddNewRoiFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;

            var newRoi = new SaturationItem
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
                SatMin = 0.0,
                SatMax = 60.0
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