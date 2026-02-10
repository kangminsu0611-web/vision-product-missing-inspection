using Newtonsoft.Json;
using System.Collections.Generic;

namespace Vision_Client.Services.DTOs
{
    // ========== 검사 응답 ==========

   // 검사 실행 응답 (모든 검사 공통)
    public class InspectionResponse
    {
        [JsonProperty("inspection_id")] public int InspectionId { get; set; }
        [JsonProperty("roi_results")] public List<ROIResult>? RoiResults { get; set; }
        [JsonProperty("final_result")] public string FinalResult { get; set; } = "";
        [JsonProperty("result_image_path")] public string? ResultImagePath { get; set; }
    }

    // ROI별 검사 결과
    public class ROIResult
    {
        [JsonProperty("roi_id")] public int? RoiId { get; set; }
        [JsonProperty("name")] public string Name { get; set; } = "";
        [JsonProperty("score")] public double? Score { get; set; }
        [JsonProperty("mean_rgb")] public double? MeanRgb { get; set; }
        [JsonProperty("mean_r")] public double? MeanR { get; set; }
        [JsonProperty("mean_g")] public double? MeanG { get; set; }
        [JsonProperty("mean_b")] public double? MeanB { get; set; }
        [JsonProperty("result")] public string Result { get; set; } = "";
        [JsonProperty("position")] public Dictionary<string, object>? Position { get; set; }
    }

    // ========== 결과 이미지 저장 응답 ==========
    public class ResultImageSaveResponse
    {
        [JsonProperty("success")] public bool Success { get; set; }
        [JsonProperty("file_path")] public string FilePath { get; set; } = "";
        [JsonProperty("filename")] public string Filename { get; set; } = "";
    }
}
