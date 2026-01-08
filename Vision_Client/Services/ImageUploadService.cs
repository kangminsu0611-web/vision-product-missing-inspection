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
        /// 이미지 파일을 서버에 업로드하고 서버가 반환하는 정보(파일 경로, 파일명 등)를 포함한 응답을 반환
        /// - 로컬 파일 경로가 존재하는지 검사
        /// - Multipart/form-data 형식으로 파일 바이트를 전송
        /// - 서버의 성공 응답(HTTP 2xx)을 확인하고, 응답 본문을 파싱하여 UploadResponse 객체로 반환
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
        /// 서버에서 이미지를 다운로드
        /// - 매개변수 serverPath는 전체 URL(예: https://.../img.jpg) 또는 서버 내부 경로(예: /app/images/xxx.jpg)를 허용
        /// - 전체 URL인 경우에는 해당 URL에서 직접 다운로드를 시도
        /// - 내부 경로 형태이거나 직접 URL로 접근이 불가능한 경우에는 파일 이름을 추출하여
        ///   ApiBaseUrl에서 제공하는 이미지 전송 엔드포인트(/image?filename={filename})로 요청을 시도
        /// - 반환값은 이미지의 바이트 배열이며, 실패 시 null을 반환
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

                // serverPath가 전체 URL처럼 보이면 우선 해당 URL로 바로 시도
                string[] tryUrls;
                if (Uri.IsWellFormedUriString(serverPath, UriKind.Absolute))
                {
                    tryUrls = new[] { serverPath };
                    return null;
                }
                else
                {
                    // 파일 이름을 추출하여 API의 파일 제공 엔드포인트로 요청
                    // 경우에 따라 serverPath가 이미 "/images/.." 형태일 수 있으므로 직접 구성하는 로직을 추가할 수도 있음
                    var filename = Path.GetFileName(serverPath);
                    var url = $"{Constants.ApiBaseUrl}/image?filename={filename}";

                    Debug.WriteLine($"이미지 다운로드 요청: {url}");

                    var response = await _client.GetAsync(url);
                    //// serverPath에 이미 "/images/"와 같은 공개 경로가 포함되어 있다면
                    //// ApiBaseUrl과 결합하여 절대 URL을 만들어 시도할 수 있음
                    //// 예: serverPath가 "/images/abc.jpg"이면 Constants.ApiBaseUrl.TrimEnd('/') + serverPath 로 시도
                    //string maybeDirect = serverPath.StartsWith("/") ? Constants.ApiBaseUrl.TrimEnd('/') + serverPath : serverPath;

                    //tryUrls = new[] { maybeDirect, url };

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
