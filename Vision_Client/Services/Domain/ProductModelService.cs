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
    public class ProductModelService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/models";
        private static readonly HttpClient _client = new HttpClient();

        public async Task<List<ProductModel>> GetModelsAsync()
        {
            try
            {
                HttpResponseMessage response = await _client.GetAsync(_apiUrl);

                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();

                return JsonConvert.DeserializeObject<List<ProductModel>>(json) ?? new List<ProductModel>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"API 에러: {ex.Message}");
                return new List<ProductModel>();
            }
        }
        
        public async Task<bool> CreateModelAsync(ProductModel newModel)
        {
            try
            {
                var jsonContent = JsonConvert.SerializeObject(newModel);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PostAsync(_apiUrl, content);

                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"API 에러: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> UpdateModelAsync(ProductModel updateModel)
        {
            try
            {
                var jsonContent = JsonConvert.SerializeObject(updateModel);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PutAsync($"{_apiUrl}/{updateModel.Id}", content);

                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"API 에러: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteModelAsync(int modelId)
        {
            try
            {
                HttpResponseMessage response = await _client.DeleteAsync($"{_apiUrl}/{modelId}");
                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"API 에러: {ex.Message}");
                return false;
            }
        }
    }
}
