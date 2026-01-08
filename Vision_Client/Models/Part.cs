using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    // 부품 정보
    public class Part : IModel
    {
        [JsonProperty("part_id")]
        public int Id { get; set; }
        [JsonProperty("part_name")]
        public string Name { get; set; } = String.Empty;
        [JsonProperty("model_id")]
        public int ModelId { get; set; }
    }
}
