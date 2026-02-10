using Vision_Client.Models;
using Vision_Client.Models.Inspection.Brightness;
using Vision_Client.Models.Inspection.Pattern;
using Vision_Client.Models.Inspection.Saturation;
using Vision_Client.Services.DTOs;

namespace Vision_Client.Services.Converters
{
    public static class InspectionItemConverter
    {
        // PatternItem → PatternROISettingApi 변환
        public static PatternROISettingApi ToApi(PatternItem item)
        {
            var api = new PatternROISettingApi
            {
                RoiId = null,
                Name = item.Roi?.Name ?? "",
                X = item.Roi?.X,
                Y = item.Roi?.Y,
                Width = item.Roi?.W,
                Height = item.Roi?.H,
                OkMin = item.MinScore,
                OkMax = item.MaxScore,
                Threshold = item.Threshold,
                IsSelected = true
            };

            // 2단계 ROI 확인
            if (item.SearchRoi != null && item.TemplateRoi != null)
            {
                api.SearchRoiX = item.SearchRoi.X;
                api.SearchRoiY = item.SearchRoi.Y;
                api.SearchRoiWidth = item.SearchRoi.W;
                api.SearchRoiHeight = item.SearchRoi.H;

                api.TemplateRoiX = item.TemplateRoi.X;
                api.TemplateRoiY = item.TemplateRoi.Y;
                api.TemplateRoiWidth = item.TemplateRoi.W;
                api.TemplateRoiHeight = item.TemplateRoi.H;
            }

            return api;
        }

        // BrightnessItem → BrightnessROISettingApi 변환
        public static BrightnessROISettingApi ToApi(BrightnessItem item)
        {
            return new BrightnessROISettingApi
            {
                RoiId = null,
                Name = item.Roi?.Name ?? "",
                X = item.Roi?.X,
                Y = item.Roi?.Y,
                Width = item.Roi?.W,
                Height = item.Roi?.H,
                RgbMin = item.RgbMin,
                RgbMax = item.RgbMax,
                IsSelected = true
            };
        }

        // SaturationItem → SaturationROISettingApi 변환
        public static SaturationROISettingApi ToApi(SaturationItem item)
        {
            return new SaturationROISettingApi
            {
                RoiId = null,
                Name = item.Roi?.Name ?? "",
                X = item.Roi?.X,
                Y = item.Roi?.Y,
                Width = item.Roi?.W,
                Height = item.Roi?.H,
                SatMin = item.SatMin,
                SatMax = item.SatMax,
                IsSelected = true
            };
        }

        // SlidingItem → SlidingROISettingApi 변환
        public static SlidingROISettingApi ToApi(SlidingItem item)
        {
            // 폴리곤 포인트 변환
            List<PolygonPointApi>? polygonPoints = null;
            if (item.Roi?.PatternPolygonPoints != null && item.Roi.PatternPolygonPoints.Count >= 3)
            {
                polygonPoints = item.Roi.PatternPolygonPoints.Select(p => new PolygonPointApi
                {
                    X = p.X,
                    Y = p.Y
                }).ToList();
            }

            return new SlidingROISettingApi
            {
                RoiId = int.TryParse(item.Roi?.Id?.Replace("sw_", ""), out int id) ? id : (int?)null,
                Name = item.Roi?.Name ?? "",
                SearchX = item.Roi?.SearchX ?? 0,
                SearchY = item.Roi?.SearchY ?? 0,
                SearchWidth = item.Roi?.SearchW ?? 0,
                SearchHeight = item.Roi?.SearchH ?? 0,
                PatternPolygonPoints = polygonPoints,
                OkMin = item.MinScore,
                OkMax = item.MaxScore,
                Threshold = item.Threshold,
                UseMultiScale = item.UseMultiScale
            };
        }


        // ========== 리스트 변환 헬퍼 ==========

        public static List<PatternROISettingApi> ToApiList(IEnumerable<PatternItem> items)
            => items.Select(ToApi).ToList();

        public static List<BrightnessROISettingApi> ToApiList(IEnumerable<BrightnessItem> items)
            => items.Select(ToApi).ToList();

        public static List<SaturationROISettingApi> ToApiList(IEnumerable<SaturationItem> items)
            => items.Select(ToApi).ToList();

        public static List<SlidingROISettingApi> ToApiList(IEnumerable<SlidingItem> items)
            => items.Select(ToApi).ToList();
    }
}
