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
    public class InfoService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/infos";
        private static readonly HttpClient _client = new HttpClient();

        // 레시피 Id로 검사 정보 리스트 조회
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

        // 서버에 생성 요청, 생성된 Info(JSON)를 반환(특히 Id 포함)
        public async Task<Info?> CreateInfoAsync(Info newInfo)
        {
            string url = $"{Constants.ApiBaseUrl}/recipes/{newInfo.RecipeId}/infos/";
            try
            {
                var jsonContent = JsonConvert.SerializeObject(newInfo);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                HttpResponseMessage response = await _client.PostAsync(url, content);
                response.EnsureSuccessStatusCode();
                var respJson = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"[Create 응답] {respJson}");
                return JsonConvert.DeserializeObject<Info>(respJson);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"CreateInfoAsync 에러: {ex.Message}");
                return null;
            }
        }

        // 서버에 업데이트 요청, 서버가 업데이트된 객체를 반환하면 동기화
        public async Task<(Info? result, string? errorMessage)> UpdateInfoAsync(Info updateInfo)
        {
            try
            {
                var jsonContent = JsonConvert.SerializeObject(updateInfo);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                HttpResponseMessage response = await _client.PutAsync($"{_apiUrl}/{updateInfo.Id}", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (null, $"서버 오류 ({(int)response.StatusCode}): {errorContent}");
                }
                
                var respJson = await response.Content.ReadAsStringAsync();
                var result = JsonConvert.DeserializeObject<Info>(respJson) ?? updateInfo;
                return (result, null);
            }
            catch (HttpRequestException ex)
            {
                return (null, $"서버 연결 오류: {ex.Message}");
            }
            catch (Exception ex)
            {
                return (null, $"저장 중 오류 발생: {ex.Message}");
            }
        }

        // 서버에 검사 삭제 요청
        public async Task<bool> DeleteInfoAsync(int id)
        {
            try
            {
                HttpResponseMessage response = await _client.DeleteAsync($"{_apiUrl}/{id}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DeleteInfoAsync 오류: {ex.Message}");
                return false;
            }
        }

        // 전체 저장: 삭제 -> 생성 -> 수정 순으로 처리. 생성 시 서버가 반환한 Id를 로컬 객체에 반영.
        // 반환값: (성공 여부, 삭제 실패 목록)
        public async Task<(bool success, List<Info> failedDeletes)> SaveAllAsync(int recipeId, List<Info> infos, List<Info>? removedInfos = null)
        {
            List<Info> failedDeletes = new List<Info>();
            
            try
            {
                // 삭제 처리 (서버에 존재하던 항목만)
                if (removedInfos != null && removedInfos.Count > 0)
                {
                    foreach (var r in removedInfos.Where(x => x.Id > 0))
                    {
                        bool deleteSuccess = await DeleteInfoAsync(r.Id);
                        if (!deleteSuccess)
                        {
                            failedDeletes.Add(r);
                        }
                    }
                }

                // 생성 및 수정 처리
                foreach (var info in infos)
                {
                    if (info.Id <= 0)
                    {
                        var created = await CreateInfoAsync(info);
                        if (created != null)
                        {
                            // 로컬 참조의 Id/Index 동기화
                            info.Id = created.Id;
                            info.InspectionIndex = created.InspectionIndex;
                        }
                    }
                    else
                    {
                        var (updated, errorMessage) = await UpdateInfoAsync(info);
                        if (updated != null)
                        {
                            info.InspectionIndex = updated.InspectionIndex;
                        }
                    }
                }

                return (true, failedDeletes);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SaveAllAsync 에러: {ex.Message}");
                return (false, failedDeletes);
            }
        }
    }
}
