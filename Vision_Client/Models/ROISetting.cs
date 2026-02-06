using System;

namespace Vision_Client.Models
{
    // 관심 영역(ROI) 설정 정보
    public class ROISetting
    {
        public int? RoiId { get; set; }
        public string Name { get; set; } = "";
        public int? X { get; set; }
        public int? Y { get; set; }
        public int? Width { get; set; }
        public int? Height { get; set; }
        public string InspectionType { get; set; } = "Pattern"; // "Pattern" or "Brightness"
        
        // 2단계 ROI 방식: 검색 ROI (첫 번째 ROI - 제품을 찾을 영역)
        public int? SearchRoiX { get; set; }
        public int? SearchRoiY { get; set; }
        public int? SearchRoiWidth { get; set; }
        public int? SearchRoiHeight { get; set; }
        
        // 2단계 ROI 방식: 템플릿 ROI (두 번째 ROI - 검색 ROI 내부 상대 좌표)
        public int? TemplateRoiX { get; set; }
        public int? TemplateRoiY { get; set; }
        public int? TemplateRoiWidth { get; set; }
        public int? TemplateRoiHeight { get; set; }
        
        // 패턴 검사용 설정
        public double? OkMin { get; set; }
        public double? OkMax { get; set; }
        public double? Threshold { get; set; }
        
        // 명암 검사용 설정
        public double? RgbMin { get; set; }
        public double? RgbMax { get; set; }

        // 채도 검사용 설정
        public double? SatMin { get; set; }
        public double? SatMax { get; set; }

        public bool IsSelected { get; set; } = true;
    }
}
