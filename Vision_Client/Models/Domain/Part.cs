using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models.Domain
{
    // 부품 정보
    // ==============================================================
    // ==                                                          ==
    // !!!!!!! *** 현재 이 테이블은 사용하지 않음 *** !!!!!!!
    // 기존 목표 : 부품별로 여러 모델(검사 정보)를 묶기 위한 용도였음
    // ==                                                          ==
    // ==============================================================

    public class Part : IModel
    {
        [JsonProperty("part_id")]
        public int Id { get; set; }
        [JsonProperty("part_name")]
        public string Name { get; set; } = string.Empty;
        [JsonProperty("model_id")]
        public int ModelId { get; set; }
    }
}
