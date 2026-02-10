using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Services.DTOs
{
    // ========== 패턴 검사 요청 ==========
    public class PatternInspectionRequest
    {
        [JsonProperty("inspection_id")] public int InspectionId { get; set; }
        [JsonProperty("template_image_path")] public string TemplateImagePath { get; set; } = "";
        [JsonProperty("test_image_path")] public string TestImagePath { get; set; } = "";
        [JsonProperty("roi_settings")] public List<PatternROISettingApi> RoiSettings { get; set; } = new();  // ← 타입 변경!
        [JsonProperty("parameters")] public Dictionary<string, object>? Parameters { get; set; }
    }

    // ========== 명암 검사 요청 ==========
    public class BrightnessInspectionRequest
    {
        [JsonProperty("inspection_id")] public int InspectionId { get; set; }
        [JsonProperty("test_image_path")] public string TestImagePath { get; set; } = "";
        [JsonProperty("roi_settings")] public List<BrightnessROISettingApi> RoiSettings { get; set; } = new();  // ← 타입 변경!
        [JsonProperty("parameters")] public Dictionary<string, object>? Parameters { get; set; }
    }

    // ========== 채도 검사 요청 ==========
    public class SaturationInspectionRequest
    {
        [JsonProperty("inspection_id")] public int InspectionId { get; set; }
        [JsonProperty("test_image_path")] public string TestImagePath { get; set; } = "";
        [JsonProperty("roi_settings")] public List<SaturationROISettingApi> RoiSettings { get; set; } = new();  // ← 타입 변경!
        [JsonProperty("parameters")] public Dictionary<string, object>? Parameters { get; set; }
    }

    // ========== 슬라이딩 검사 요청 ==========
    public class SlidingInspectionRequest
    {
        [JsonProperty("inspection_id")] public int InspectionId { get; set; }
        [JsonProperty("template_image_path")] public string TemplateImagePath { get; set; } = "";
        [JsonProperty("test_image_path")] public string TestImagePath { get; set; } = "";
        [JsonProperty("roi_settings")] public List<SlidingROISettingApi> RoiSettings { get; set; } = new();
        [JsonProperty("parameters")] public Dictionary<string, object>? Parameters { get; set; }
    }

}
