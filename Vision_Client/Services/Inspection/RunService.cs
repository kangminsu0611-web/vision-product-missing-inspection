using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using Vision_Client.Common;
using Vision_Client.Models.Domain;

namespace Vision_Client.Services.Inspection
{
    public class RunService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/runs";
        private static readonly HttpClient _httpClient = new HttpClient();

        /// <summary>
        /// 검사 실행 요청
        /// </summary>
        public class RunCreateRequest
        {
            [JsonProperty("recipe_id")]
            public int RecipeId { get; set; }

            [JsonProperty("test_image_path")]
            public string? TestImagePath { get; set; }

            [JsonProperty("test_only")]
            public bool TestOnly { get; set; } = false;
        }

        /// <summary>
        /// 검사 실행
        /// </summary>
        /// <param name="recipeId">레시피 ID</param>
        /// <param name="testImagePath">테스트 이미지 경로 (선택)</param>
        /// <param name="testOnly">테스트 전용 모드 (true면 DB 저장/통계 업데이트 스킵)</param>
        public async Task<Run?> RunInspectionAsync(int recipeId, string? testImagePath = null, bool testOnly = false)
        {
            try
            {
                var correlationId = Guid.NewGuid().ToString();
                int seqIndex = 1;  // 시작 순번
                var request = new RunCreateRequest
                {
                    RecipeId = recipeId,
                    TestImagePath = testImagePath,
                    TestOnly = testOnly
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                var requestMsg = new HttpRequestMessage(HttpMethod.Post, _apiUrl)
                {
                    Content = new StringContent(jsonContent, Encoding.UTF8, "application/json")
                };
                requestMsg.Headers.Add("X-Correlation-ID", correlationId);
                requestMsg.Headers.Add("X-Sequence-Index", seqIndex.ToString());
                Console.WriteLine("=================================================! 검사 실행 !==================================================");
                Console.WriteLine($"[RunService] [cid={correlationId}] [seq={seqIndex}] 요청 전송: POST {_apiUrl} recipeId={recipeId} testOnly={testOnly}");
                var sw = Stopwatch.StartNew();
                var response = await _httpClient.SendAsync(requestMsg);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"검사 실행 실패: {response.StatusCode} - {errorContent}");
                }

                Console.WriteLine($"[RunService] [cid={correlationId}] [seq={seqIndex}] 응답 수신: status={response.StatusCode}");
                var responseContent = await response.Content.ReadAsStringAsync();
                var run = JsonConvert.DeserializeObject<Run>(responseContent);
                sw.Stop();
                Console.WriteLine($"[RunService] [cid={correlationId}] [seq={seqIndex}] 응답 JSON 변환 완료 — 소요시간: {sw.ElapsedMilliseconds} ms");
                
                // 백엔드 실행 로그 출력
                if (run?.ExecutionLogs != null && run.ExecutionLogs.Count > 0)
                {
                    Console.WriteLine($"\n========== 백엔드 실행 흐름 ==========");
                    foreach (var log in run.ExecutionLogs)
                    {
                        Console.WriteLine($"[Backend] {log}");
                    }
                    Console.WriteLine($"====================================\n");
                }
                
                return run;

            }
            catch (Exception ex)
            {
                Console.WriteLine($"검사 실행 오류: {ex.Message}");
                throw;
            }
        }
    }
}
