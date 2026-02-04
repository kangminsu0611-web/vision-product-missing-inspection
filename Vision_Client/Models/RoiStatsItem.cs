using CommunityToolkit.Mvvm.ComponentModel;

namespace Vision_Client.Models
{
    /// <summary>
    /// 메인 화면 ROI 통계 행: ROI명, 검사방식, OK 구간, NG 카운트
    /// </summary>
    public partial class RoiStatsItem : ObservableObject
    {
        [ObservableProperty]
        private string _roiName = "";

        /// <summary>검사 방식 표시: 패턴 / 명암 / 슬라이딩</summary>
        [ObservableProperty]
        private string _inspectionTypeDisplay = "";

        [ObservableProperty]
        private string _okRangeText = "";

        [ObservableProperty]
        private int _ngCount;

        /// <summary>API 매칭용: inspection_id</summary>
        public int InspectionId { get; set; }
    }
}
