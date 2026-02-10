using CommunityToolkit.Mvvm.ComponentModel;
using Vision_Client.Models.Inspection.Common;

namespace Vision_Client.Models.Inspection.Brightness
{
    public partial class BrightnessItem : ObservableObject
    {
        [ObservableProperty] private RoiData _roi = new RoiData();

        // 명암 검사 옵션값 (RGB 범위)
        [ObservableProperty] private double _rgbMin = 0.0;
        [ObservableProperty] private double _rgbMax = 60.0;
    }
}
