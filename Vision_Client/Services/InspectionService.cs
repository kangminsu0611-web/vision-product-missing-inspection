using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;
using Vision_Client.Models;

namespace Vision_Client.Services
{
    // ========     코드 리팩토링 필요!!     ========

    public class InspectionService
    {
        private readonly string _apiBaseUrl = Constants.ApiBaseUrl;
        private static readonly HttpClient _client = new HttpClient();

        // ROI 설정을 API 형식으로 변환
        public class ROISettingApi
        {
            [JsonProperty("roi_id")]
            public int? RoiId { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; } = "";

            [JsonProperty("x")]
            public int? X { get; set; }

            [JsonProperty("y")]
            public int? Y { get; set; }

            [JsonProperty("width")]
            public int? Width { get; set; }

            [JsonProperty("height")]
            public int? Height { get; set; }

            // 2단계 ROI 방식: 검색 ROI
            [JsonProperty("search_roi_x")]
            public int? SearchRoiX { get; set; }

            [JsonProperty("search_roi_y")]
            public int? SearchRoiY { get; set; }

            [JsonProperty("search_roi_width")]
            public int? SearchRoiWidth { get; set; }

            [JsonProperty("search_roi_height")]
            public int? SearchRoiHeight { get; set; }

            // 2단계 ROI 방식: 템플릿 ROI
            [JsonProperty("template_roi_x")]
            public int? TemplateRoiX { get; set; }

            [JsonProperty("template_roi_y")]
            public int? TemplateRoiY { get; set; }

            [JsonProperty("template_roi_width")]
            public int? TemplateRoiWidth { get; set; }

            [JsonProperty("template_roi_height")]
            public int? TemplateRoiHeight { get; set; }

            // 패턴 검사용
            [JsonProperty("ok_min")]
            public double? OkMin { get; set; }

            [JsonProperty("ok_max")]
            public double? OkMax { get; set; }

            [JsonProperty("threshold")]
            public double? Threshold { get; set; }

            // 명암 검사용
            [JsonProperty("rgb_min")]
            public double? RgbMin { get; set; }

            [JsonProperty("rgb_max")]
            public double? RgbMax { get; set; }

            // 채도 검사용
            [JsonProperty("sat_min")]
            public double? SatMin { get; set; }

            [JsonProperty("sat_max")]
            public double? SatMax { get; set; }

            [JsonProperty("is_selected")]
            public bool IsSelected { get; set; } = true;
        }

        // 패턴 검사 요청
        public class PatternInspectionRequest
        {
            [JsonProperty("inspection_id")]
            public int InspectionId { get; set; }

            [JsonProperty("template_image_path")]
            public string TemplateImagePath { get; set; } = "";

            [JsonProperty("test_image_path")]
            public string TestImagePath { get; set; } = "";

            [JsonProperty("roi_settings")]
            public List<ROISettingApi> RoiSettings { get; set; } = new();

            [JsonProperty("parameters")]
            public Dictionary<string, object>? Parameters { get; set; }
        }

        // 명암 검사 요청
        public class BrightnessInspectionRequest
        {
            [JsonProperty("inspection_id")]
            public int InspectionId { get; set; }

            [JsonProperty("test_image_path")]
            public string TestImagePath { get; set; } = "";

            [JsonProperty("roi_settings")]
            public List<ROISettingApi> RoiSettings { get; set; } = new();

            [JsonProperty("parameters")]
            public Dictionary<string, object>? Parameters { get; set; }
        }

        // 채도 검사 요청
        public class SaturationInspectionRequest
        {
            [JsonProperty("inspection_id")]
            public int InspectionId { get; set; }

            [JsonProperty("test_image_path")]
            public string TestImagePath { get; set; } = "";

            [JsonProperty("roi_settings")]
            public List<ROISettingApi> RoiSettings { get; set; } = new();

            [JsonProperty("parameters")]
            public Dictionary<string, object>? Parameters { get; set; }
        }

        // 폴리곤 포인트 (서버 전송용)
        public class PolygonPointApi
        {
            [JsonProperty("x")]
            public int X { get; set; }

            [JsonProperty("y")]
            public int Y { get; set; }
        }

        // 슬라이딩 윈도우 ROI 설정
        public class SlidingWindowROISettingApi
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

        // 슬라이딩 윈도우 검사 요청
        public class SlidingInspectionRequest
        {
            [JsonProperty("inspection_id")]
            public int InspectionId { get; set; }

            [JsonProperty("template_image_path")]
            public string TemplateImagePath { get; set; } = "";

            [JsonProperty("test_image_path")]
            public string TestImagePath { get; set; } = "";

            [JsonProperty("roi_settings")]
            public List<SlidingWindowROISettingApi> RoiSettings { get; set; } = new();

            [JsonProperty("parameters")]
            public Dictionary<string, object>? Parameters { get; set; }
        }

        // 검사 응답
        public class InspectionResponse
        {
            [JsonProperty("inspection_id")]
            public int InspectionId { get; set; }

            [JsonProperty("roi_results")]
            public List<ROIResult>? RoiResults { get; set; }

            [JsonProperty("final_result")]
            public string FinalResult { get; set; } = "";

            [JsonProperty("result_image_path")]
            public string? ResultImagePath { get; set; }
        }

        public class ROIResult
        {
            [JsonProperty("roi_id")]
            public int? RoiId { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; } = "";

            [JsonProperty("score")]
            public double? Score { get; set; }

            [JsonProperty("mean_rgb")]
            public double? MeanRgb { get; set; }

            [JsonProperty("mean_r")]
            public double? MeanR { get; set; }

            [JsonProperty("mean_g")]
            public double? MeanG { get; set; }

            [JsonProperty("mean_b")]
            public double? MeanB { get; set; }

            [JsonProperty("result")]
            public string Result { get; set; } = "";

            [JsonProperty("position")]
            public Dictionary<string, object>? Position { get; set; }
        }

        /// <summary>
        /// ROI 설정을 API 형식으로 변환
        /// </summary>
        private ROISettingApi ConvertROISetting(ROISetting roi)
        {
            return new ROISettingApi
            {
                RoiId = roi.RoiId,
                Name = roi.Name,
                X = roi.X,
                Y = roi.Y,
                Width = roi.Width,
                Height = roi.Height,
                SearchRoiX = roi.SearchRoiX,
                SearchRoiY = roi.SearchRoiY,
                SearchRoiWidth = roi.SearchRoiWidth,
                SearchRoiHeight = roi.SearchRoiHeight,
                TemplateRoiX = roi.TemplateRoiX,
                TemplateRoiY = roi.TemplateRoiY,
                TemplateRoiWidth = roi.TemplateRoiWidth,
                TemplateRoiHeight = roi.TemplateRoiHeight,
                OkMin = roi.OkMin,
                OkMax = roi.OkMax,
                Threshold = roi.Threshold,
                RgbMin = roi.RgbMin,
                RgbMax = roi.RgbMax,
                SatMin = roi.SatMin,
                SatMax = roi.SatMax,
                IsSelected = roi.IsSelected
            };
        }

        /// <summary>
        /// 패턴 검사 실행
        /// </summary>
        public async Task<InspectionResponse?> RunPatternInspectionAsync(
            string templateImagePath, 
            string testImagePath, 
            List<ROISetting> roiSettings,
            int inspectionId = 1)
        {
            try
            {
                var request = new PatternInspectionRequest
                {
                    InspectionId = inspectionId,
                    TemplateImagePath = templateImagePath,
                    TestImagePath = testImagePath,
                    RoiSettings = roiSettings.Select(ConvertROISetting).ToList()
                };

                var jsonContent = JsonConvert.SerializeObject(request, Formatting.Indented);
                
                // 디버깅: 서버로 전송할 JSON 확인
                System.Diagnostics.Debug.WriteLine($"[InspectionService] 서버로 전송할 JSON:\n{jsonContent}");
                Console.WriteLine($"[InspectionService] 서버로 전송할 JSON:\n{jsonContent}");
                
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // api_gateway를 통해 pattern_checker 호출
                // 실제로는 api_gateway에 프록시 엔드포인트가 필요하지만, 일단 직접 호출 테스트
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/pattern/inspect", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"패턴 검사 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"패턴 검사 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 명암 검사 실행
        /// </summary>
        public async Task<InspectionResponse?> RunBrightnessInspectionAsync(
            string testImagePath, 
            List<ROISetting> roiSettings,
            int inspectionId = 1)
        {
            try
            {
                var request = new BrightnessInspectionRequest
                {
                    InspectionId = inspectionId,
                    TestImagePath = testImagePath,
                    RoiSettings = roiSettings.Select(ConvertROISetting).ToList()
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // api_gateway를 통해 brightness_checker 호출
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/brightness/inspect", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"명암 검사 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"명암 검사 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 채도 검사 실행
        /// </summary>
        public async Task<InspectionResponse?> RunSaturationInspectionAsync(
            string testImagePath, 
            List<ROISetting> roiSettings,
            int inspectionId = 1)
        {
            try
            {
                var request = new SaturationInspectionRequest
                {
                    InspectionId = inspectionId,
                    TestImagePath = testImagePath,
                    RoiSettings = roiSettings.Select(ConvertROISetting).ToList()
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // api_gateway를 통해 saturation_checker 호출
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/saturation/inspect", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"채도 검사 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"채도 검사 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 슬라이딩 윈도우 검사 실행
        /// </summary>
        public async Task<InspectionResponse?> RunSlidingInspectionAsync(
            string templateImagePath, 
            string testImagePath, 
            List<SlidingWindowROISettingApi> roiSettings,
            int inspectionId = 1)
        {
            try
            {
                var request = new SlidingInspectionRequest
                {
                    InspectionId = inspectionId,
                    TemplateImagePath = templateImagePath,
                    TestImagePath = testImagePath,
                    RoiSettings = roiSettings
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // api_gateway를 통해 특징점 기반 검사 호출 (회전 대응)
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/feature-based/inspect", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"슬라이딩 검사 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"슬라이딩 검사 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 슬라이딩 윈도우 검사 실행 (SlidingItem 리스트 사용)
        /// </summary>
        public async Task<InspectionResponse?> RunSlidingInspectionAsync(
            string templateImagePath, 
            string testImagePath, 
            List<Models.SlidingItem> slidingItems,
            int inspectionId = 1)
        {
            // SlidingItem을 API 형식으로 변환
            var roiSettings = slidingItems.Select(item =>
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

                return new SlidingWindowROISettingApi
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
            }).ToList();

            return await RunSlidingInspectionAsync(templateImagePath, testImagePath, roiSettings, inspectionId);
        }

        // 결과 이미지 저장 응답
        public class ResultImageSaveResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }

            [JsonProperty("file_path")]
            public string FilePath { get; set; } = "";

            [JsonProperty("filename")]
            public string Filename { get; set; } = "";
        }

        /// <summary>
        /// 결과 이미지 저장 (base64 이미지 데이터를 서버에 저장)
        /// </summary>
        public async Task<ResultImageSaveResponse?> SaveResultImageAsync(
            string imageDataBase64,
            string? filename = null)
        {
            try
            {
                var request = new
                {
                    image_data = imageDataBase64,
                    filename = filename
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _client.PostAsync($"{_apiBaseUrl}/save-result-image", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"결과 이미지 저장 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<ResultImageSaveResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"결과 이미지 저장 오류: {ex.Message}");
                throw;
            }
        }


    }
}
