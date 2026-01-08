using System;

namespace Vision_Client.Models
{
    // 관심 영역(ROI) 설정 정보
    public class ROISetting
    {
        public int? RoiId { get; set; }
        public string Name { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string InspectionType { get; set; } = "Pattern"; // "Pattern" or "Brightness"
        
        // 패턴 검사용 설정
        public double? OkMin { get; set; }
        public double? OkMax { get; set; }
        public double? Threshold { get; set; }
        
        // 명암 검사용 설정
        public double? RgbMin { get; set; }
        public double? RgbMax { get; set; }
        
        public bool IsSelected { get; set; } = true;
    }
}
