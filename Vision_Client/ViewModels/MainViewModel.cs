using CommunityToolkit.Mvvm.ComponentModel;
using VisionSystem.Models;
using Vision_Client.ViewModels.Domain;
using Vision_Client.Services.Cameras;
using Vision_Client.ViewModels.Camera;
using Vision_Client.ViewModels.Statistics;

namespace Vision_Client.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        // ⭐ 카메라 서비스 싱글톤 (하위 호환성 유지 - ReferenceImageViewModel 등에서 사용)
        private static ICameraService? _sharedCameraService;
        
        public static ICameraService SharedCameraService
        {
            get
            {
                if (_sharedCameraService == null)
                {
                    _sharedCameraService = new BaslerCameraService();
                }
                return _sharedCameraService;
            }
        }

        // ⭐ 카메라 컨트롤러 싱글톤 (SharedCameraService를 감싸서 사용)
        private static ICameraController? _sharedCameraController;
        
        public static ICameraController SharedCameraController
        {
            get
            {
                if (_sharedCameraController == null)
                {
                    _sharedCameraController = new CameraControlViewModel(SharedCameraService);
                }
                return _sharedCameraController;
            }
        }

        // ⭐ 통계 매니저 싱글톤
        private static IStatisticsManager? _sharedStatisticsManager;
        
        public static IStatisticsManager SharedStatisticsManager
        {
            get
            {
                if (_sharedStatisticsManager == null)
                {
                    _sharedStatisticsManager = new InspectionStatisticsViewModel();
                }
                return _sharedStatisticsManager;
            }
        }

        public MainInspectionViewModel MainInspectionVM { get; }

        [ObservableProperty]
        private object _currentView;

        public MainViewModel()
        {
            // ✅ 카메라 컨트롤러와 통계 매니저 주입
            MainInspectionVM = new MainInspectionViewModel(
                SharedCameraController,
                SharedStatisticsManager);
            CurrentView = MainInspectionVM;
        }

        public void CleanupAll()
        {
            ProductVM.Cleanup();
            RecipeVM.Cleanup();
            PartVM.Cleanup();
        }

        public ProductViewModel ProductVM { get; } = new ProductViewModel();
        public RecipeViewModel RecipeVM { get; } = new RecipeViewModel();
        public PartViewModel PartVM { get; } = new PartViewModel();
    }
}
