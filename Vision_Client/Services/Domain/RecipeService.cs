using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media.Media3D;
using Vision_Client.Common;
using Vision_Client.Models.Domain;

namespace Vision_Client.Services.Domain
{
    public class RecipeService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/recipes";
        private static readonly HttpClient _client = new HttpClient();

        public async Task<List<Recipe>> GetRecipesByModelIdAsync(int modelId)
        {
            string url = $"{Constants.ApiBaseUrl}/models/{modelId}/recipes/";
            try
            {
                HttpResponseMessage response = await _client.GetAsync(url);

                response.EnsureSuccessStatusCode();

                var recipes = await response.Content.ReadAsStringAsync();

                return JsonConvert.DeserializeObject<List<Recipe>>(recipes) ?? new List<Recipe>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return new List<Recipe>();
            }
        }

        public async Task<bool> CreateRecipeAsync(Recipe newRecipe)
        {
            string url = $"{Constants.ApiBaseUrl}/models/{newRecipe.ModelId}/recipes/";
            try
            {
                var jsonContent = JsonConvert.SerializeObject(newRecipe); // JSON 직렬화
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PostAsync(url, content); // POST 요청 후 결과 반환
                response.EnsureSuccessStatusCode(); // 상태코드 반환

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> UpdateRecipeAsync(Recipe updateRecipe)
        {
            try
            {
                var jsonContent = JsonConvert.SerializeObject(updateRecipe);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PutAsync($"{_apiUrl}/{updateRecipe.Id}", content);
                response.EnsureSuccessStatusCode();

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return false;
            }
        }

        public async Task<(bool success, string? errorMessage)> DeleteRecipeAsync(int id)
        {
            try
            {
                HttpResponseMessage response = await _client.DeleteAsync($"{_apiUrl}/{id}");
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    // FastAPI 에러 응답에서 detail 메시지 추출 시도
                    string errorMessage = errorContent;
                    try
                    {
                        var errorJson = JsonConvert.DeserializeObject<dynamic>(errorContent);
                        if (errorJson?.detail != null)
                        {
                            errorMessage = errorJson.detail.ToString();
                        }
                    }
                    catch
                    {
                        // JSON 파싱 실패 시 원본 메시지 사용
                    }
                    return (false, errorMessage);
                }
                
                return (true, null);
            }
            catch (HttpRequestException ex)
            {
                return (false, $"서버 연결 오류: {ex.Message}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return (false, $"삭제 중 오류 발생: {ex.Message}");
            }
        }

    }
}
