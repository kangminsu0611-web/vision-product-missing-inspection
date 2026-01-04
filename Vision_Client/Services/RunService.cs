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
    public class RunService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/runs";
        private static readonly HttpClient _httpClient = new HttpClient();

        /// <summary>
        /// 검사 실행 요청
        /// </summary>
        public class RunCreateRequest
        {
            [JsonProperty("recipe_id")]
            public int RecipeId { get; set; }

            [JsonProperty("test_image_path")]
            public string? TestImagePath { get; set; }
        }

        /// <summary>
        /// 검사 실행
        /// </summary>
        public async Task<Run?> RunInspectionAsync(int recipeId, string? testImagePath = null)
        {
            try
            {
                var request = new RunCreateRequest
                {
                    RecipeId = recipeId,
                    TestImagePath = testImagePath
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(_apiUrl, content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"검사 실행 실패: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<Run>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"검사 실행 오류: {ex.Message}");
                throw;
            }
        }
    }
}
