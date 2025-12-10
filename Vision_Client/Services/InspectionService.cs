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
            public int X { get; set; }

            [JsonProperty("y")]
            public int Y { get; set; }

            [JsonProperty("width")]
            public int Width { get; set; }

            [JsonProperty("height")]
            public int Height { get; set; }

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
            public Dictionary<string, int>? Position { get; set; }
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
                OkMin = roi.OkMin,
                OkMax = roi.OkMax,
                Threshold = roi.Threshold,
                RgbMin = roi.RgbMin,
                RgbMax = roi.RgbMax,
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

                var jsonContent = JsonConvert.SerializeObject(request);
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

        // 결과 이미지 생성 요청
        public class ResultImageRequest
        {
            [JsonProperty("test_image_path")]
            public string TestImagePath { get; set; } = "";

            [JsonProperty("pattern_results")]
            public List<ROIResultForImage> PatternResults { get; set; } = new();

            [JsonProperty("brightness_results")]
            public List<ROIResultForImage> BrightnessResults { get; set; } = new();

            [JsonProperty("final_result")]
            public string FinalResult { get; set; } = "";
        }

        public class ROIResultForImage
        {
            [JsonProperty("roi_id")]
            public int? RoiId { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; } = "";

            [JsonProperty("x")]
            public int X { get; set; }

            [JsonProperty("y")]
            public int Y { get; set; }

            [JsonProperty("width")]
            public int Width { get; set; }

            [JsonProperty("height")]
            public int Height { get; set; }

            [JsonProperty("result")]
            public string Result { get; set; } = "";

            [JsonProperty("score")]
            public double? Score { get; set; }

            [JsonProperty("mean_rgb")]
            public double? MeanRgb { get; set; }
        }

        public class ResultImageResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }

            [JsonProperty("file_path")]
            public string FilePath { get; set; } = "";

            [JsonProperty("filename")]
            public string Filename { get; set; } = "";
        }

        /// <summary>
        /// 결과 이미지 생성 (원본 ROI 좌표 사용)
        /// </summary>
        public async Task<ResultImageResponse?> GenerateResultImageAsync(
            string testImagePath,
            InspectionResponse? patternResult,
            InspectionResponse? brightnessResult,
            string finalResult,
            List<ROISetting> originalPatternROIs,
            List<ROISetting> originalBrightnessROIs)
        {
            try
            {
                var request = new ResultImageRequest
                {
                    TestImagePath = testImagePath,
                    FinalResult = finalResult
                };

                // 패턴 검사 결과 변환 (원본 ROI 좌표 사용 - 중요!)
                if (patternResult?.RoiResults != null && originalPatternROIs != null)
                {
                    // 검사 결과와 원본 ROI를 이름으로 매칭
                    foreach (var roi in patternResult.RoiResults)
                    {
                        var originalRoi = originalPatternROIs.FirstOrDefault(r => r.Name == roi.Name);
                        if (originalRoi != null)
                        {
                            request.PatternResults.Add(new ROIResultForImage
                            {
                                RoiId = roi.RoiId,
                                Name = roi.Name,
                                X = originalRoi.X,  // 원본 ROI 좌표 사용
                                Y = originalRoi.Y,
                                Width = originalRoi.Width,
                                Height = originalRoi.Height,
                                Result = roi.Result,
                                Score = roi.Score
                            });
                        }
                    }
                }

                // 명암 검사 결과 변환 (원본 ROI 좌표 사용 - 중요!)
                if (brightnessResult?.RoiResults != null && originalBrightnessROIs != null)
                {
                    // 검사 결과와 원본 ROI를 이름으로 매칭
                    foreach (var roi in brightnessResult.RoiResults)
                    {
                        var originalRoi = originalBrightnessROIs.FirstOrDefault(r => r.Name == roi.Name);
                        if (originalRoi != null)
                        {
                            request.BrightnessResults.Add(new ROIResultForImage
                            {
                                RoiId = roi.RoiId,
                                Name = roi.Name,
                                X = originalRoi.X,  // 원본 ROI 좌표 사용
                                Y = originalRoi.Y,
                                Width = originalRoi.Width,
                                Height = originalRoi.Height,
                                Result = roi.Result,
                                MeanRgb = roi.MeanRgb
                            });
                        }
                    }
                }

                var jsonContent = JsonConvert.SerializeObject(request);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _client.PostAsync($"{_apiBaseUrl}/generate-result-image", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"결과 이미지 생성 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<ResultImageResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"결과 이미지 생성 오류: {ex.Message}");
                throw;
            }
        }

    }
}
