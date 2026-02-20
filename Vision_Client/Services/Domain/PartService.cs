using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;
using Vision_Client.Models.Domain;

namespace Vision_Client.Services.Domain
{
    /// <summary>
    /// 부품(Part) 관련 서비스 CRUD
    /// </summary> 
    public class PartService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/parts";
        private static readonly HttpClient _client = new HttpClient();

        public async Task<List<Part>> GetPartsByModelIdAsync(int modelId)
        {
            string url = $"{Constants.ApiBaseUrl}/models/{modelId}/parts/";
            try
            {
                HttpResponseMessage response = await _client.GetAsync(url);

                response.EnsureSuccessStatusCode();

                var parts = await response.Content.ReadAsStringAsync();

                return JsonConvert.DeserializeObject<List<Part>>(parts) ?? new List<Part>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return new List<Part>();
            }
        }

        public async Task<bool> CreatePartAsync(Part newPart)
        {
            string url = $"{Constants.ApiBaseUrl}/models/{newPart.ModelId}/parts/";
            try
            {
                var jsonContent = JsonConvert.SerializeObject(newPart); // JSON 직렬화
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

        public async Task<bool> UpdatePartAsync(Part updatePart)
        {
            try
            {
                var jsonContent = JsonConvert.SerializeObject(updatePart);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PutAsync($"{_apiUrl}/{updatePart.Id}", content);
                response.EnsureSuccessStatusCode();

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"에러 발생: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeletePartAsync(int id)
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
