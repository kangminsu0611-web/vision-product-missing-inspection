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
                    // 서버에서 이미 절대 URL을 반환한 경우 그대로 사용
                    if (Uri.IsWellFormedUriString(FilePath, UriKind.Absolute))
                        return FilePath;

                    // 서버 응답에 파일 이름이 포함되어 있으면 API의 공개 이미지 경로 규칙에 따라 URL을 구성
                    // 예: ApiBaseUrl/images/{filename}
                    if (!string.IsNullOrWhiteSpace(Filename))
                        return Constants.ApiBaseUrl.TrimEnd('/') + "/images/" + Filename;

                    // 그 외의 경우에는 내부 경로(예: /app/images/abc.jpg) 에서 파일 이름을 추출하여
                    // 공개 접근 가능한 경로로 변환을 시도
                    // 이 처리는 서버가 내부 경로를 반환하는 상황을 보완하기 위한 폴백 로직
                    try
                    {
                        var fn = Path.GetFileName(FilePath ?? string.Empty);
                        if (!string.IsNullOrWhiteSpace(fn))
                            return Constants.ApiBaseUrl.TrimEnd('/') + "/images/" + fn;
                    }
                    catch { }

                    // 모든 시도가 실패하면 원래의 파일 경로(또는 빈 문자열)를 반환
                    return FilePath ?? string.Empty;
                }
            }
        }

        /// <summary>
        /// 기준 이미지를 레시피별 폴더에 업로드하고 서버 경로를 반환
        /// </summary>
        public async Task<UploadResponse?> UploadReferenceImageAsync(string imagePath, string modelName, string recipeName)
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
                    
                    // 모델명과 레시피명을 쿼리 파라미터로 전달
                    var url = $"{_apiUrl}?is_reference=true&model_name={Uri.EscapeDataString(modelName)}&recipe_name={Uri.EscapeDataString(recipeName)}";

                    var response = await _client.PostAsync(url, content);
                    response.EnsureSuccessStatusCode();

                    var responseContent = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<UploadResponse>(responseContent);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"기준 이미지 업로드 오류: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 테스트 이미지를 서버에 업로드하고 서버 경로를 반환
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
        /// - 요청 바디에 JSON 형식으로 base64 인코딩 문자열을 담아 전송
        /// - 서버는 base64 문자열을 디코딩하여 파일로 저장한 뒤 업로드 결과를 반환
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
        /// Accepts either a full URL or a server path (e.g. /app/images/xxx.jpg or /app/images/{모델명}_{레시피명}/xxx.jpg).
        /// </summary>
        public async Task<byte[]?> DownloadImageAsync(string serverPath, string modelName = "", string recipeName = "")
        {
            try
            {
                if (string.IsNullOrWhiteSpace(serverPath))
                {
                    Debug.WriteLine("서버 경로가 존재하지 않습니다.");
                    return null;
                }

                // If serverPath looks like a full URL, try it directly
                if (Uri.IsWellFormedUriString(serverPath, UriKind.Absolute))
                {
                    var response = await _client.GetAsync(serverPath);
                    if (response.IsSuccessStatusCode)
                    {
                        return await response.Content.ReadAsByteArrayAsync();
                    }
                    return null;
                }
                else
                {
                    // 서버 경로 파싱: /app/images/{모델명}_{레시피명}/filename 또는 /app/images/filename
                    string url;
                    
                    if (serverPath.Contains("/images/") && serverPath.Split(new[] { "/images/" }, StringSplitOptions.None).Length > 1)
                    {
                        // 경로에 /images/가 포함된 경우, 그 뒤의 경로를 사용
                        var pathAfterImages = serverPath.Split(new[] { "/images/" }, StringSplitOptions.None)[1];
                        // /app/images/ 제거하고 /images/로 시작하는 경로로 변환
                        url = $"{Constants.ApiBaseUrl}/images/{pathAfterImages}";
                    }
                    else
                    {
                        // 기본 경로인 경우 filename만 추출
                        var filename = Path.GetFileName(serverPath);
                        
                        // 기준 이미지인 경우 모델명과 레시피명으로 경로 구성 시도
                        if (!string.IsNullOrWhiteSpace(modelName) && !string.IsNullOrWhiteSpace(recipeName))
                        {
                            var folderName = $"{modelName}_{recipeName}";
                            url = $"{Constants.ApiBaseUrl}/images/{folderName}/{filename}";
                        }
                        else
                        {
                            // 기존 방식: /image?filename=xxx
                            url = $"{Constants.ApiBaseUrl}/image?filename={filename}";
                            if (!string.IsNullOrWhiteSpace(modelName) && !string.IsNullOrWhiteSpace(recipeName))
                            {
                                url += $"&model_name={Uri.EscapeDataString(modelName)}&recipe_name={Uri.EscapeDataString(recipeName)}";
                            }
                        }
                    }

                    Debug.WriteLine($"이미지 다운로드 요청: {url}");

                    var response = await _client.GetAsync(url);
                    if (!response.IsSuccessStatusCode)
                    {
                        Debug.WriteLine($"다운로드 실패: {response.StatusCode}");
                        return null;
                    }

                    return await response.Content.ReadAsByteArrayAsync();
                }

                // 과거에는 여러 URL을 순차적으로 시도하는 방식으로 구현되어 있었음
                // 아래 주석 블록은 다양한 후보 URL을 시도하면서 다운로드가 성공하면 즉시 반환하는 로직 예시
                // 필요하다면 이 방식을 복원하여 직접 URL 확인 -> 파일명 기반 URL 순으로 재시도하도록 할 수 있음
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
                //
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
                //        // 다음 후보 URL로 시도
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
