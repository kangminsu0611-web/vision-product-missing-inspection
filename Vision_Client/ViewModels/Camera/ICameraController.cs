using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Vision_Client.ViewModels.Camera
{
    /// <summary>
    /// 카메라 제어 및 이미지 관리를 담당하는 컨트롤러 인터페이스
    /// </summary>
    public interface ICameraController
    {
        /// <summary>실시간 스트리밍 이미지 소스</summary>
        BitmapSource? LiveImageSource { get; }

        /// <summary>캡처된 스냅샷 이미지</summary>
        BitmapSource? SnapShotImage { get; }

        /// <summary>파일에서 로드한 테스트 이미지</summary>
        BitmapImage? TestImageDisplay { get; }

        /// <summary>스트리밍 중 여부</summary>
        bool IsStreaming { get; }

        /// <summary>스트리밍 버튼 텍스트</summary>
        string StreamButtonText { get; }

        /// <summary>카메라 연결 여부</summary>
        bool IsConnected { get; }

        /// <summary>라이브 이미지 표시 여부</summary>
        bool ShowLive { get; }

        /// <summary>스냅샷 이미지 표시 여부</summary>
        bool ShowSnapshot { get; }

        /// <summary>테스트 이미지 표시 여부</summary>
        bool ShowTestImage { get; }

        /// <summary>신호 없음 표시 여부</summary>
        bool ShowNoSignal { get; }

        /// <summary>
        /// 사진 촬영 (카메라 또는 파일 선택)
        /// </summary>
        Task CapturePhotoAsync();

        /// <summary>
        /// 카메라 스트리밍 토글 (시작/중지)
        /// </summary>
        Task ToggleStreamingAsync();

        /// <summary>
        /// 현재 표시 중인 이미지 가져오기 (검사 실행용)
        /// </summary>
        /// <returns>촬영/선택된 이미지의 로컬 파일 경로</returns>
        string? GetCurrentImagePath();

        /// <summary>
        /// 현재 표시 중인 이미지의 BitmapSource 가져오기
        /// </summary>
        BitmapSource? GetCurrentImageSource();

        /// <summary>
        /// 모든 이미지 초기화
        /// </summary>
        void ClearImages();

        /// <summary>
        /// 캡처된 이미지만 초기화 (스트리밍 이미지는 유지)
        /// </summary>
        void ClearCapturedImages();
    }
}
