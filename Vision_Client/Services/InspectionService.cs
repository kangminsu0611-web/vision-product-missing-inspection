using Newtonsoft.Json;
using System.Net.Http;
using System.Text;
using Vision_Client.Common;
using Vision_Client.Models.Inspection.Brightness;
using Vision_Client.Models.Inspection.Pattern;
using Vision_Client.Models.Inspection.Saturation;
using Vision_Client.Services.DTOs;
using Vision_Client.Services.Converters;

namespace Vision_Client.Services
{

    public class InspectionService
    {
        private readonly string _apiBaseUrl = Constants.ApiBaseUrl;
        private static readonly HttpClient _client = new HttpClient();
        

        // ========== 패턴 검사 실행 ==========
        // 패턴 검사 실행 (PatternItem 리스트 직접 사용)
        public async Task<InspectionResponse?> RunPatternInspectionAsync(
            string templateImagePath,
            string testImagePath,
            List<PatternItem> patternItems,
            int inspectionId = 1)
        {
            try
            {
                var request = new PatternInspectionRequest
                {
                    InspectionId = inspectionId,
                    TemplateImagePath = templateImagePath,
                    TestImagePath = testImagePath,
                    RoiSettings = InspectionItemConverter.ToApiList(patternItems)
                };

                var json = JsonConvert.SerializeObject(request, Formatting.Indented);
                System.Diagnostics.Debug.WriteLine($"[Pattern API] 요청:\n{json}");

                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/pattern/inspect", content);

                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"패턴 검사 실행 오류: {ex.Message}");
                return null;
            }
        }

        // ========== 명암 검사 실행 ==========
        public async Task<InspectionResponse?> RunBrightnessInspectionAsync(
            string testImagePath,
            List<BrightnessItem> brightnessItems,
            int inspectionId = 1)
        {
            try
            {
                var request = new BrightnessInspectionRequest
                {
                    InspectionId = inspectionId,
                    TestImagePath = testImagePath,
                    RoiSettings = InspectionItemConverter.ToApiList(brightnessItems)
                };

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/brightness/inspect", content);

                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"명암 검사 오류: {ex.Message}");
                return null;
            }
        }

        // ========== 채도 검사 실행 ==========
        public async Task<InspectionResponse?> RunSaturationInspectionAsync(
            string testImagePath,
            List<SaturationItem> saturationItems,
            int inspectionId = 1)
        {
            try
            {
                var request = new SaturationInspectionRequest
                {
                    InspectionId = inspectionId,
                    TestImagePath = testImagePath,
                    RoiSettings = InspectionItemConverter.ToApiList(saturationItems)
                };

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _client.PostAsync($"{_apiBaseUrl}/inspections/saturation/inspect", content);

                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<InspectionResponse>(result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"채도 검사 오류: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 슬라이딩 윈도우 검사 실행
        /// </summary>
        public async Task<InspectionResponse?> RunSlidingInspectionAsync(
            string templateImagePath, 
            string testImagePath, 
            List<SlidingROISettingApi> roiSettings,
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
            var roiSettings = InspectionItemConverter.ToApiList(slidingItems);
            return await RunSlidingInspectionAsync(templateImagePath, testImagePath, roiSettings, inspectionId);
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
