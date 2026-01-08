using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    // 제품 모델 정보
    public class ProductModel : IModel
    {
        [JsonProperty("model_id")]
        public int Id { get; set; }
        [JsonProperty("model_name")]
        public string Name { get; set; } = String.Empty;
    }

    
}
