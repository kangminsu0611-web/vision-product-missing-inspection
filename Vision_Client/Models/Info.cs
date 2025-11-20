using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    public class Info : IModel
    {
        [JsonProperty("inspection_id")]
        public int Id { get; set; }
        [JsonProperty("inspection_name")]
        public string Name { get; set; } = String.Empty;
        [JsonProperty("recipe_id")]
        public int RecipeId { get; set; }
        [JsonProperty("part_id")]
        public int PartId { get; set; }
        [JsonProperty("inspection_type")]
        public string InspectionType { get; set; } = String.Empty;
        [JsonProperty("camera_id")]
        public int CameraId { get; set; }
        [JsonProperty("parameters")]
        public Dictionary<string, string> ParametersDict { get; set; } = new Dictionary<string, string>();
        [JsonIgnore]
        public string ParametersDisplay
        {
            get => ParametersDict != null ? JsonConvert.SerializeObject(ParametersDict) : "{}";
        }

        [JsonIgnore]
        public List<ParameterItem> ParameterList { get; set; } = new List<ParameterItem>();

        // 리스트 내용을 -> JSON 문자열로 변환 (저장할 때 씀)
        public void SyncListToJson()
        {
            ParametersDict = new Dictionary<string, string>();
            foreach (var item in ParameterList)
            {
                if (!string.IsNullOrWhiteSpace(item.Name))
                {
                    ParametersDict[item.Name] = item.Value;
                }
            }
        }

        // JSON 문자열을 -> 리스트로 변환 (조회할 때 씀)
        public void SyncJsonToList()
        {
            ParameterList.Clear();
            if (ParametersDict != null)
            {
                foreach (var kvp in ParametersDict)
                {
                    ParameterList.Add(new ParameterItem { Name = kvp.Key, Value = kvp.Value });
                }
            }
        }

    }
}
