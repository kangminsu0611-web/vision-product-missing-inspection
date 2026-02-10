using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models.Domain
{
    // 검사 실행 정보
    public class Run
    {
        [JsonProperty("run_id")]
        public int Id { get; set; }
        [JsonProperty("overall_result")]
        public bool? OverallResult { get; set; }
        [JsonProperty("inspection_time")]
        public DateTime InspectionTime { get; set; }
        [JsonProperty("recipe_id")]
        public int RecipeId { get; set; }
        [JsonProperty("result_image_data")]
        public string? ResultImageData { get; set; }  // base64로 인코딩된 결과 이미지
        [JsonProperty("execution_logs")]
        public List<string> ExecutionLogs { get; set; } = new List<string>();  // 실행 로그

    }
}
