using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Input;

namespace Vision_Client.Helpers.Testing
{
    /// <summary>
    /// 테스트 실행 기능을 지원하는 ViewModel 공통 인터페이스
    /// </summary>
    public interface ITestExecutionViewModel
    {
        bool IsResultViewMode { get; set; }                                             // 결과 뷰 모드 여부
        ObservableCollection<TestExecutionHelper.ImageItem> ImageList { get; }          // 테스트 이미지 리스트
        TestExecutionHelper.ImageItem? SelectedImageItem { get; set; }                  // 선택된 이미지
        BitmapSource? CurrentDisplayImage { get; set; }                                 // 현재 표시 이미지
        bool IsInspectionRunning { get; set; }                                          // 검사 실행 중 여부
        ObservableCollection<BitmapSource> ResultImages { get; }                        // 결과 이미지 리스트
        int CurrentResultImageIndex { get; set; }                                       // 현재 결과 이미지 인덱스

        IRelayCommand BackToSettingsCommand { get; }                                    // 설정 모드로 복귀
        IRelayCommand PreviousResultImageCommand { get; }                               // 이전 결과 이미지
        IRelayCommand NextResultImageCommand { get; }                                   // 다음 결과 이미지
        IAsyncRelayCommand RunInspectionCommand { get; }                                // 검사 실행
    }
}
