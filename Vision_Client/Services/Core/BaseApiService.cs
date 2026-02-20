using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;

namespace Vision_Client.Services.Core
{
    /// <summary>
    /// API 서비스 기본 구현 클래스
    /// 공통 CRUD 로직을 제공하여 코드 중복 제거
    /// </summary>
    /// <typeparam name="T">도메인 엔티티 타입</typeparam>
    public abstract class BaseApiService<T> : IApiService<T> where T : class
    {
        // ========== 필드 ==========
        protected static readonly HttpClient HttpClient = new HttpClient();
        protected abstract string BaseUrl { get; }  // 하위 클래스에서 구현 필요

        // ========== 로깅 ==========
        protected void Log(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[{GetType().Name}] {message}");
        }

        protected void LogError(string message, Exception? ex = null)
        {
            System.Diagnostics.Debug.WriteLine($"[{GetType().Name}] 오류: {message}");
            if (ex != null)
            {
                System.Diagnostics.Debug.WriteLine($"[{GetType().Name}] 예외: {ex.Message}");
            }
        }

        // ========== CRUD 구현 ==========

        /// <summary>
        /// GET 요청으로 모든 항목 조회
        /// </summary>
        public virtual async Task<List<T>> GetAllAsync()
        {
            try
            {
                Log($"GetAllAsync 호출: {BaseUrl}");
                HttpResponseMessage response = await HttpClient.GetAsync(BaseUrl);
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();
                var result = JsonConvert.DeserializeObject<List<T>>(json) ?? new List<T>();
                
                Log($"GetAllAsync 성공: {result.Count}개 항목");
                return result;
            }
            catch (Exception ex)
            {
                LogError("GetAllAsync 실패", ex);
                return new List<T>();
            }
        }

        /// <summary>
        /// GET 요청으로 특정 ID 항목 조회
        /// </summary>
        public virtual async Task<T?> GetByIdAsync(int id)
        {
            try
            {
                string url = $"{BaseUrl}/{id}";
                Log($"GetByIdAsync 호출: {url}");
                
                HttpResponseMessage response = await HttpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();
                var result = JsonConvert.DeserializeObject<T>(json);
                
                Log($"GetByIdAsync 성공: ID={id}");
                return result;
            }
            catch (Exception ex)
            {
                LogError($"GetByIdAsync 실패: ID={id}", ex);
                return null;
            }
        }

        /// <summary>
        /// POST 요청으로 새 항목 생성
        /// </summary>
        public virtual async Task<bool> CreateAsync(T item)
        {
            try
            {
                Log($"CreateAsync 호출: {BaseUrl}");
                
                var jsonContent = JsonConvert.SerializeObject(item);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await HttpClient.PostAsync(BaseUrl, content);
                response.EnsureSuccessStatusCode();

                Log("CreateAsync 성공");
                return true;
            }
            catch (Exception ex)
            {
                LogError("CreateAsync 실패", ex);
                return false;
            }
        }

        /// <summary>
        /// POST 요청으로 새 항목 생성하고 생성된 객체 반환
        /// </summary>
        public virtual async Task<T?> CreateAndReturnAsync(T item)
        {
            try
            {
                Log($"CreateAndReturnAsync 호출: {BaseUrl}");
                
                var jsonContent = JsonConvert.SerializeObject(item);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await HttpClient.PostAsync(BaseUrl, content);
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();
                var result = JsonConvert.DeserializeObject<T>(json);
                
                Log("CreateAndReturnAsync 성공");
                return result;
            }
            catch (Exception ex)
            {
                LogError("CreateAndReturnAsync 실패", ex);
                return null;
            }
        }

        /// <summary>
        /// PUT 요청으로 기존 항목 수정
        /// </summary>
        public virtual async Task<bool> UpdateAsync(T item)
        {
            try
            {
                int id = GetIdFromItem(item);
                string url = $"{BaseUrl}/{id}";
                
                Log($"UpdateAsync 호출: {url}");
                
                var jsonContent = JsonConvert.SerializeObject(item);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await HttpClient.PutAsync(url, content);
                response.EnsureSuccessStatusCode();

                Log("UpdateAsync 성공");
                return true;
            }
            catch (Exception ex)
            {
                LogError("UpdateAsync 실패", ex);
                return false;
            }
        }

        /// <summary>
        /// PUT 요청으로 항목 수정하고 수정된 객체 반환
        /// </summary>
        public virtual async Task<(T? result, string? errorMessage)> UpdateAndReturnAsync(T item)
        {
            try
            {
                int id = GetIdFromItem(item);
                string url = $"{BaseUrl}/{id}";
                
                Log($"UpdateAndReturnAsync 호출: {url}");
                
                var jsonContent = JsonConvert.SerializeObject(item);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await HttpClient.PutAsync(url, content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (null, $"서버 오류 ({(int)response.StatusCode}): {errorContent}");
                }

                string json = await response.Content.ReadAsStringAsync();
                var result = JsonConvert.DeserializeObject<T>(json);
                
                Log("UpdateAndReturnAsync 성공");
                return (result, null);
            }
            catch (HttpRequestException ex)
            {
                LogError("UpdateAndReturnAsync 실패: 서버 연결 오류", ex);
                return (null, $"서버 연결 오류: {ex.Message}");
            }
            catch (Exception ex)
            {
                LogError("UpdateAndReturnAsync 실패", ex);
                return (null, $"저장 중 오류 발생: {ex.Message}");
            }
        }

        /// <summary>
        /// DELETE 요청으로 항목 삭제
        /// </summary>
        public virtual async Task<bool> DeleteAsync(int id)
        {
            try
            {
                string url = $"{BaseUrl}/{id}";
                Log($"DeleteAsync 호출: {url}");
                
                HttpResponseMessage response = await HttpClient.DeleteAsync(url);
                response.EnsureSuccessStatusCode();

                Log("DeleteAsync 성공");
                return true;
            }
            catch (Exception ex)
            {
                LogError($"DeleteAsync 실패: ID={id}", ex);
                return false;
            }
        }

        /// <summary>
        /// DELETE 요청 (상세 에러 메시지 포함)
        /// </summary>
        public virtual async Task<(bool success, string? errorMessage)> DeleteWithDetailAsync(int id)
        {
            try
            {
                string url = $"{BaseUrl}/{id}";
                Log($"DeleteWithDetailAsync 호출: {url}");
                
                HttpResponseMessage response = await HttpClient.DeleteAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    
                    // FastAPI 에러 응답에서 detail 추출 시도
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

                Log("DeleteWithDetailAsync 성공");
                return (true, null);
            }
            catch (HttpRequestException ex)
            {
                LogError("DeleteWithDetailAsync 실패: 서버 연결 오류", ex);
                return (false, $"서버 연결 오류: {ex.Message}");
            }
            catch (Exception ex)
            {
                LogError($"DeleteWithDetailAsync 실패: ID={id}", ex);
                return (false, $"삭제 중 오류 발생: {ex.Message}");
            }
        }

        // ========== 추상 메서드 ==========

        /// <summary>
        /// 엔티티 객체에서 ID 추출 (하위 클래스에서 구현)
        /// </summary>
        protected abstract int GetIdFromItem(T item);
    }
}
