using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    // 검사 정보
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
        [JsonProperty("inspection_index")]
        public int InspectionIndex { get; set; }
        [JsonProperty("inspection_type")]
        public string InspectionType { get; set; } = String.Empty;
        [JsonProperty("camera_id")]
        public int CameraId { get; set; }
        [JsonProperty("parameters")]
        public JToken Parameters { get; set; } = "{}";


        [JsonIgnore]
        public List<ParameterItem> ParameterList { get; set; } = new List<ParameterItem>();

        // [UI] 아이콘 키: InspectionType에 따라 자동 결정
        [JsonIgnore]
        public string IconKey => InspectionType switch
        {
            "Camera" => "Icon_Camera",
            "image" => "Icon_Camera",
            "Measure" => "Icon_Measure",
            "Pattern" => "Icon_Pattern",
            "Save" => "Icon_Save",
            "test" => "Icon_Pattern", // 검사 실행 아이콘 (패턴과 동일한 아이콘 사용)
            _ => "Icon_File" // 기본값
        };

        // JSON -> 객체 역직렬화 : 특정 파라미터 객체로 꺼내기 (예: PatternParams p = info.GetParams<PatternParams>();)
        public T GetParams<T>() where T : new()
        {
            if (Parameters == null) return new T();

            try
            {
                JToken token = Parameters;

                // 경우: parameters가 문자열로 들어온 경우 (이중 직렬화)
                if (token.Type == JTokenType.String)
                {
                    var s = token.ToString();
                    if (string.IsNullOrWhiteSpace(s)) return new T();
                    token = JToken.Parse(s);
                }

                // 경우: T가 PatternParams인데 parameters가 배열으로 들어오는 경우 처리 (RoiList만 배열 형태로 저장된 경우)
                if (typeof(T).Name == "PatternParams" && token.Type == JTokenType.Array)
                {
                    var list = token.ToObject<List<PatternItem>>() ?? new List<PatternItem>();
                    var p = new PatternParams { RoiList = list };
                    return (T)(object)p;
                }

                // 일반적인 객체 변환
                return token.ToObject<T>() ?? new T();
            }
            catch
            {
                // 어떤 변환 실패시 안전하게 기본값 반환
                return new T();
            }


            //return Parameters.ToObject<T>() ?? new T();
        }

        // 객체 -> JSON 직렬화 : 객체를 JSON으로 저장하기 (예: info.SetParams(myPatternParams);)
        public void SetParams<T>(T paramObject)
        {
            Parameters = JToken.FromObject(paramObject);
        }


    }
}
