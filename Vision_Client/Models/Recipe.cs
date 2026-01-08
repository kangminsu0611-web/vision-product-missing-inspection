using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    // 레시피 정보
    public class Recipe : IModel
    {
        [JsonProperty("recipe_id")]
        public int Id { get; set; }

        [JsonProperty("recipe_name")]
        public  string Name { get; set; } = String.Empty;
        [JsonProperty("model_id")]
        public int ModelId { get; set; }
    }
}
