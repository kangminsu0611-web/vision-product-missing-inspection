using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Services.DTOs
{
    public class BaseROISettingApi
    {
        [JsonProperty("roi_id")] public int? RoiId { get; set; }
        [JsonProperty("name")] public string Name { get; set; } = "";
        [JsonProperty("x")] public int? X { get; set; }
        [JsonProperty("y")] public int? Y { get; set; }
        [JsonProperty("width")] public int? Width { get; set; }
        [JsonProperty("height")] public int? Height { get; set; }
        [JsonProperty("is_selected")] public bool IsSelected { get; set; } = true;

    }

    // ========== Pattern 검사 전용 ROI ==========
    public class PatternROISettingApi : BaseROISettingApi
    {
        // 2단계 ROI 방식: 검색 ROI
        [JsonProperty("search_roi_x")] public int? SearchRoiX { get; set; }
        [JsonProperty("search_roi_y")] public int? SearchRoiY { get; set; }
        [JsonProperty("search_roi_width")] public int? SearchRoiWidth { get; set; }
        [JsonProperty("search_roi_height")] public int? SearchRoiHeight { get; set; }

        // 2단계 ROI 방식: 템플릿 ROI
        [JsonProperty("template_roi_x")] public int? TemplateRoiX { get; set; }
        [JsonProperty("template_roi_y")] public int? TemplateRoiY { get; set; }
        [JsonProperty("template_roi_width")] public int? TemplateRoiWidth { get; set; }
        [JsonProperty("template_roi_height")] public int? TemplateRoiHeight { get; set; }

        // 패턴 검사용 판정 기준
        [JsonProperty("ok_min")] public double? OkMin { get; set; }
        [JsonProperty("ok_max")] public double? OkMax { get; set; }
        [JsonProperty("threshold")] public double? Threshold { get; set; }
    }


    // ========== Brightness 검사 전용 ROI ==========
    public class BrightnessROISettingApi : BaseROISettingApi
    {
        [JsonProperty("rgb_min")] public double? RgbMin { get; set; }
        [JsonProperty("rgb_max")] public double? RgbMax { get; set; }
    }

    // ========== Saturation 검사 전용 ROI ==========
    public class SaturationROISettingApi : BaseROISettingApi
    {
        [JsonProperty("sat_min")] public double? SatMin { get; set; }
        [JsonProperty("sat_max")] public double? SatMax { get; set; }
    }

    // ========== Sliding 검사 전용 ROI ==========

    // 폴리곤 포인트 (이미지 좌표)
    public class PolygonPointApi
    {
        [JsonProperty("x")] public int X { get; set; }
        [JsonProperty("y")] public int Y { get; set; }
    }

    // 슬라이딩 윈도우 ROI 설정
    public class SlidingROISettingApi : BaseROISettingApi
    {
        [JsonProperty("roi_id")]
        public int? RoiId { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; } = "";

        // 검색 영역 (Search Area)
        [JsonProperty("search_x")]
        public int SearchX { get; set; }

        [JsonProperty("search_y")]
        public int SearchY { get; set; }

        [JsonProperty("search_width")]
        public int SearchWidth { get; set; }

        [JsonProperty("search_height")]
        public int SearchHeight { get; set; }

        // 패턴 영역 (Pattern Area) - 폴리곤 포인트 사용
        [JsonProperty("pattern_polygon_points")]
        public List<PolygonPointApi>? PatternPolygonPoints { get; set; }

        // 판정 기준
        [JsonProperty("ok_min")]
        public double OkMin { get; set; } = 0.7;

        [JsonProperty("ok_max")]
        public double OkMax { get; set; } = 1.0;

        [JsonProperty("threshold")]
        public double Threshold { get; set; } = 0.6;

        [JsonProperty("use_multi_scale")]
        public bool UseMultiScale { get; set; } = false;

        // 특징점 기반 매칭 옵션 (선택적, 기본값 사용)
        [JsonProperty("feature_detector")]
        public string FeatureDetector { get; set; } = "ORB";

        [JsonProperty("min_match_count")]
        public int MinMatchCount { get; set; } = 8;

        [JsonProperty("min_inlier_ratio")]
        public double MinInlierRatio { get; set; } = 0.2;

        [JsonProperty("ransac_threshold")]
        public double RansacThreshold { get; set; } = 10.0;

        [JsonProperty("use_template_verification")]
        public bool UseTemplateVerification { get; set; } = true;

        [JsonProperty("verification_threshold")]
        public double VerificationThreshold { get; set; } = 0.7;

        [JsonProperty("verification_method")]
        public string VerificationMethod { get; set; } = "TM_CCORR_NORMED";

        [JsonProperty("is_selected")]
        public bool IsSelected { get; set; } = true;
    }

}
