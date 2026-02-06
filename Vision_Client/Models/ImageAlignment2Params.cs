using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace Vision_Client.Models
{
    /// <summary>
    /// 기준점 (Fiducial Mark) 데이터
    /// 위치보정에 사용되는 기준점 영역 정의
    /// </summary>
    public partial class FiducialMark2 : ObservableObject
    {
        [ObservableProperty]
        [property: JsonProperty("Id")]
        private string _id = "";
        
        [ObservableProperty]
        [property: JsonProperty("Name")]
        private string _name = "기준점";

        // 템플릿(기준) 이미지에서 기준점 위치
        [ObservableProperty]
        [property: JsonProperty("TemplateX")]
        private int _templateX;
        
        [ObservableProperty]
        [property: JsonProperty("TemplateY")]
        private int _templateY;
        
        [ObservableProperty]
        [property: JsonProperty("TemplateW")]
        private int _templateW;
        
        [ObservableProperty]
        [property: JsonProperty("TemplateH")]
        private int _templateH;

        // 테스트 이미지에서 검색 영역 (슬라이딩 윈도우로 찾을 범위)
        [ObservableProperty]
        [property: JsonProperty("SearchX")]
        private int _searchX;
        
        [ObservableProperty]
        [property: JsonProperty("SearchY")]
        private int _searchY;
        
        [ObservableProperty]
        [property: JsonProperty("SearchW")]
        private int _searchW;
        
        [ObservableProperty]
        [property: JsonProperty("SearchH")]
        private int _searchH;
    }

    /// <summary>
    /// 위치보정 아이템
    /// </summary>
    public partial class AlignmentItem2 : ObservableObject
    {
        [ObservableProperty] private FiducialMark _mark = new FiducialMark();
    }

    /// <summary>
    /// 위치보정 파라미터 (DB 저장용)
    /// </summary>
    public class ImageAlignment2Params
    {
        public List<FiducialMark> FiducialMarks { get; set; } = new List<FiducialMark>();
        public bool Enabled { get; set; } = true;
    }

    /// <summary>
    /// 위치보정 결과
    /// </summary>
    public class AlignmentResult2
    {
        public bool Success { get; set; }
        public double Dx { get; set; }
        public double Dy { get; set; }
        public double RotationDeg { get; set; }
        public double Confidence { get; set; }
        public List<FoundPoint> FoundPoints { get; set; } = new List<FoundPoint>();
        public string? Message { get; set; }
    }

    public class FoundPoint2
    {
        public int X { get; set; }
        public int Y { get; set; }
    }
}
