using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Input;

namespace Vision_Client.Helpers
{
    /// <summary>
    /// 테스트 실행 기능을 지원하는 ViewModel 공통 인터페이스
    /// </summary>
    public interface ITestExecutionViewModel
    {
        bool IsResultViewMode { get; set; }
        ObservableCollection<TestExecutionHelper.ImageItem> ImageList { get; }
        TestExecutionHelper.ImageItem? SelectedImageItem { get; set; }
        BitmapSource? CurrentDisplayImage { get; set; }
        bool IsInspectionRunning { get; set; }
        ObservableCollection<BitmapSource> ResultImages { get; }
        int CurrentResultImageIndex { get; set; }

        IRelayCommand BackToSettingsCommand { get; }
        IRelayCommand PreviousResultImageCommand { get; }
        IRelayCommand NextResultImageCommand { get; }
        IAsyncRelayCommand RunInspectionCommand { get; }
    }
}
