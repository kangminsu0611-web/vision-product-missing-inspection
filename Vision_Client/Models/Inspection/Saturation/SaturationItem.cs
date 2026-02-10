using CommunityToolkit.Mvvm.ComponentModel;
using Vision_Client.Models.Inspection.Common;

namespace Vision_Client.Models.Inspection.Saturation
{
    public partial class SaturationItem : ObservableObject
    {
        [ObservableProperty] private RoiData _roi = new RoiData();

        // 채도 검사 옵션값 (SAT 범위)
        [ObservableProperty] private double _SatMin = 0.0;
        [ObservableProperty] private double _SatMax = 60.0;
    }
}
