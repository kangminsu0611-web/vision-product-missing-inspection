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
    public class InfoService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/infos";
        private static readonly HttpClient _client = new HttpClient();

        public async Task<List<Info>> GetInfosByRecipeIdAsync(int recipeId)
        {
            string url = $"{Constants.ApiBaseUrl}/recipes/{recipeId}/infos/";
            try
            {
                HttpResponseMessage response = await _client.GetAsync(url);

                response.EnsureSuccessStatusCode();

                var recipes = await response.Content.ReadAsStringAsync();

                System.Diagnostics.Debug.WriteLine($"[API 응답] {recipes}");

                return JsonConvert.DeserializeObject<List<Info>>(recipes) ?? new List<Info>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return new List<Info>();
            }
        }

        public async Task<bool> CreateInfoAsync(Info newInfo)
        {
            string url = $"{Constants.ApiBaseUrl}/recipes/{newInfo.RecipeId}/infos/";
            try
            {
                var jsonContent = JsonConvert.SerializeObject(newInfo); // JSON 직렬화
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

        public async Task<bool> UpdateInfoAsync(Info updateInfo)
        {
            try
            {
                var jsonContent = JsonConvert.SerializeObject(updateInfo);
                System.Diagnostics.Debug.WriteLine($"[요청 전송] {jsonContent}");

                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PutAsync($"{_apiUrl}/{updateInfo.Id}", content);
                response.EnsureSuccessStatusCode();

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteInfoAsync(int id)
        {
            try
            {
                HttpResponseMessage response = await _client.DeleteAsync($"{_apiUrl}/{id}");
                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return false;
            }
        }

    }
}
