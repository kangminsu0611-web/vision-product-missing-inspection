using Newtonsoft.Json;
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;

namespace Vision_Client.Services
{
    public class ImageUploadService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/upload-image";
        private static readonly HttpClient _client = new HttpClient();

        public class UploadResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }

            [JsonProperty("file_path")]
            public string FilePath { get; set; } = "";

            [JsonProperty("filename")]
            public string Filename { get; set; } = "";
        }

        /// <summary>
        /// 이미지 파일을 서버에 업로드하고 서버 경로를 반환
        /// </summary>
        public async Task<UploadResponse?> UploadImageAsync(string imagePath)
        {
            try
            {
                if (!File.Exists(imagePath))
                {
                    throw new FileNotFoundException($"이미지 파일을 찾을 수 없습니다: {imagePath}");
                }

                using (var content = new MultipartFormDataContent())
                {
                    var fileContent = new ByteArrayContent(await File.ReadAllBytesAsync(imagePath));
                    fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
                    
                    var fileName = Path.GetFileName(imagePath);
                    content.Add(fileContent, "file", fileName);

                    var response = await _client.PostAsync(_apiUrl, content);
                    response.EnsureSuccessStatusCode();

                    var responseContent = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<UploadResponse>(responseContent);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"이미지 업로드 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Base64로 인코딩된 이미지를 서버에 업로드
        /// </summary>
        public async Task<UploadResponse?> UploadImageBase64Async(string base64Image)
        {
            try
            {
                var requestBody = new
                {
                    image = base64Image
                };

                var jsonContent = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _client.PostAsync($"{Constants.ApiBaseUrl}/upload-image-base64", content);
                response.EnsureSuccessStatusCode();

                var responseContent = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<UploadResponse>(responseContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"이미지 업로드 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 서버에서 이미지 다운로드
        /// </summary>
        public async Task<byte[]?> DownloadImageAsync(string serverPath)
        {
            try
            {
                // 서버 경로를 URL로 변환 (파일명만 추출)
                var filename = Path.GetFileName(serverPath);
                if (string.IsNullOrEmpty(filename))
                {
                    filename = serverPath.Replace("/app/images/", "").Replace("\\", "/");
                    filename = Path.GetFileName(filename);
                }
                
                var url = $"{Constants.ApiBaseUrl}/images/{filename}";
                
                var response = await _client.GetAsync(url);
                response.EnsureSuccessStatusCode();
                
                return await response.Content.ReadAsByteArrayAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"이미지 다운로드 오류: {ex.Message}");
                return null;
            }
        }
    }
}
