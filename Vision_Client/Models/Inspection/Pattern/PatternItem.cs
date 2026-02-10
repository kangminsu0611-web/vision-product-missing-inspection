using CommunityToolkit.Mvvm.ComponentModel;
using Vision_Client.Models.Inspection.Common;

namespace Vision_Client.Models.Inspection.Pattern
{
    public partial class PatternItem : ObservableObject
    {
        // 기존 방식 호환성: 단일 ROI (하위 호환성 유지)
        [ObservableProperty] private RoiData _roi = new RoiData();

        // 2단계 ROI 방식: 검색 ROI (첫 번째 ROI - 제품을 찾을 영역)
        [ObservableProperty] private RoiData? _searchRoi;

        // 2단계 ROI 방식: 템플릿 ROI (두 번째 ROI - 검색 ROI 내부 상대 좌표, 제품 형상)
        [ObservableProperty] private RoiData? _templateRoi;

        // 패턴 매칭 옵션값
        [ObservableProperty] private double _minScore = 0.0;
        [ObservableProperty] private double _maxScore = 100.0;
        [ObservableProperty] private double _maxAngle = 10.0;
        [ObservableProperty] private int _maxCount = 0;

        [ObservableProperty] private bool _isGrayScale = false;
        [ObservableProperty] private bool _isBinarize = false;
        [ObservableProperty] private double _threshold = 128.0;
    }
}
