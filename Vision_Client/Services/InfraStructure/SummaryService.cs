using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;

namespace Vision_Client.Services.InfraStructure
{
    /// <summary>
    /// 통계 데이터 조회 서비스
    /// </summary>
    public class SummaryService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/summaries";
        private static readonly HttpClient _client = new HttpClient();

        /// <summary>
        /// 시간별 집계 데이터 모델
        /// </summary>
        public class ResultSummary
        {
            [JsonProperty("summary_id")]
            public int SummaryId { get; set; }

            [JsonProperty("hour")]
            public DateTime Hour { get; set; }

            [JsonProperty("ok_count")]
            public int OkCount { get; set; }

            [JsonProperty("ng_count")]
            public int NgCount { get; set; }

            [JsonProperty("model_id")]
            public int ModelId { get; set; }
        }

        /// <summary>
        /// ROI별 NG 건수 집계 응답 모델
        /// </summary>
        public class RoiNgCountDto
        {
            [JsonProperty("inspection_id")]
            public int InspectionId { get; set; }

            [JsonProperty("roi_name")]
            public string RoiName { get; set; } = "";

            [JsonProperty("ng_count")]
            public int NgCount { get; set; }
        }

        /// <summary>
        /// ROI별 NG 건수 조회
        /// </summary>
        /// <param name="modelId">모델 ID</param>
        /// <param name="startHour">시작 시간</param>
        /// <param name="endHour">종료 시간</param>
        /// <returns>ROI별 NG 건수 리스트</returns>
        public async Task<List<RoiNgCountDto>> GetRoiNgCountsAsync(int modelId, DateTime startHour, DateTime endHour)
        {
            try
            {
                var startStr = startHour.ToString("yyyy-MM-ddTHH:mm:ss");
                var endStr = endHour.ToString("yyyy-MM-ddTHH:mm:ss");
                var url = $"{_apiUrl}/roi_ng_counts?model_id={modelId}&start_hour={Uri.EscapeDataString(startStr)}&end_hour={Uri.EscapeDataString(endStr)}";

                var response = await _client.GetAsync(url);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync();
                var list = JsonConvert.DeserializeObject<List<RoiNgCountDto>>(json) ?? new List<RoiNgCountDto>();
                return list;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ROI NG 집계 API 에러: {ex.Message}");
                return new List<RoiNgCountDto>();
            }
        }

        /// <summary>
        /// 시간별 집계 데이터 조회
        /// </summary>
        /// <param name="modelId">모델 ID</param>
        /// <param name="startHour">시작 시간</param>
        /// <param name="endHour">종료 시간</param>
        /// <returns>시간별 집계 데이터 리스트</returns>
        public async Task<List<ResultSummary>> GetHourlySummariesAsync(int modelId, DateTime startHour, DateTime endHour)
        {
            try
            {
                // ISO 8601 형식으로 날짜 변환
                var startHourStr = startHour.ToString("yyyy-MM-ddTHH:mm:ss");
                var endHourStr = endHour.ToString("yyyy-MM-ddTHH:mm:ss");

                var url = $"{_apiUrl}/hourly?model_id={modelId}&start_hour={Uri.EscapeDataString(startHourStr)}&end_hour={Uri.EscapeDataString(endHourStr)}";

                HttpResponseMessage response = await _client.GetAsync(url);

                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();

                var summaries = JsonConvert.DeserializeObject<List<ResultSummary>>(json) ?? new List<ResultSummary>();

                return summaries;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SummaryService] 통계 조회 API 에러: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[SummaryService] StackTrace: {ex.StackTrace}");
                return new List<ResultSummary>();
            }
        }
    }
}
