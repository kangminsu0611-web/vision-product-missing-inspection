using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Vision_Client.Models.Domain
{
    // 검사 결과 정보
    public class Result
    {
        [JsonProperty("single_inspect_id")]
        public int Id { get; set; }
        [JsonProperty("result")]
        public bool ResultValue { get; set; }
        [JsonProperty("result_time")]
        public DateTime ResultTime { get; set; }
        [JsonProperty("details")]
        public JsonObject Details { get; set; }
        [JsonProperty("run_id")]
        public int RunId { get; set; }
        [JsonProperty("inspection_id")]
        public int InspectionId { get; set; }

    }
}
