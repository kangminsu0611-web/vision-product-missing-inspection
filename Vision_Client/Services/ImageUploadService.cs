using Newtonsoft.Json;
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;
using System.Diagnostics;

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

            [JsonIgnore]
            public string PublicUrl
            {
                get
                {
                    // If server already returned an absolute URL, use it
                    if (Uri.IsWellFormedUriString(FilePath, UriKind.Absolute))
                        return FilePath;

                    // If filename present, construct public access URL
                    if (!string.IsNullOrWhiteSpace(Filename))
                        return Constants.ApiBaseUrl.TrimEnd('/') + "/images/" + Filename;

                    // Fallback: try to convert internal path like /app/images/filename -> /images/filename
                    try
                    {
                        var fn = Path.GetFileName(FilePath ?? string.Empty);
                        if (!string.IsNullOrWhiteSpace(fn))
                            return Constants.ApiBaseUrl.TrimEnd('/') + "/images/" + fn;
                    }
                    catch { }

                    return FilePath ?? string.Empty;
                }
            }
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
        /// Accepts either a full URL or a server path (e.g. /app/images/xxx.jpg). Tries direct URL first, then falls back to ApiBaseUrl/images/{filename}.
        /// </summary>
        public async Task<byte[]?> DownloadImageAsync(string serverPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(serverPath))
                {
                    Debug.WriteLine("서버 경로가 존재하지 않습니다.");
                    return null;
                }

                // If serverPath looks like a full URL, try it directly
                string[] tryUrls;
                if (Uri.IsWellFormedUriString(serverPath, UriKind.Absolute))
                {
                    tryUrls = new[] { serverPath };
                    return null;
                }
                else
                {
                    // try direct (maybe it's already a path under images) and fallback to filename based URL
                    var filename = Path.GetFileName(serverPath);
                    var url = $"{Constants.ApiBaseUrl}/image?filename={filename}";

                    Debug.WriteLine($"이미지 다운로드 요청: {url}");

                    var response = await _client.GetAsync(url);
                    //// if serverPath already contains /images/ or similar, try to construct absolute from ApiBaseUrl
                    //string maybeDirect = serverPath.StartsWith("/") ? Constants.ApiBaseUrl.TrimEnd('/') + serverPath : serverPath;

                    //tryUrls = new[] { maybeDirect, url };

                    if (!response.IsSuccessStatusCode)
                    {
                        Debug.WriteLine($"다운로드 실패: {response.StatusCode}");
                        return null;
                    }

                    return await response.Content.ReadAsByteArrayAsync();
                }

                //foreach (var url in tryUrls)
                //{
                //    try
                //    {
                //        Debug.WriteLine($"Attempting image download from: {url}");
                //        var response = await _client.GetAsync(url);
                //        if (!response.IsSuccessStatusCode)
                //        {
                //            Debug.WriteLine($"다운로드 실패({response.StatusCode}) from {url}");
                //            continue;
                //        }

                //        var bytes = await response.Content.ReadAsByteArrayAsync();
                //        if (bytes != null && bytes.Length > 0)
                //        {
                //            Debug.WriteLine($"Downloaded image ({bytes.Length} bytes) from {url}");
                //            return bytes;
                //        }
                //    }
                //    catch (Exception ex)
                //    {
                //        Debug.WriteLine($"이미지 다운로드 시도 중 예외: {ex.Message} from {url}");
                //        // try next url
                //    }
                //}
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"이미지 다운로드 오류: {ex.Message}");
                return null;
            }
        }
    }
}
