using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.Views;
using VisionSystem.Services.Interfaces;
using VisionSystem.Services.Implementations;

namespace Vision_Client.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        // 카메라 서비스 싱글톤 (전체 앱에서 공유)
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

        public MainInspectionViewModel MainInspectionVM { get; }

        [ObservableProperty]
        private object _currentView;

        public MainViewModel()
        {
            // 카메라 서비스를 공유하여 MainInspectionViewModel 생성
            MainInspectionVM = new MainInspectionViewModel(SharedCameraService);
            CurrentView = MainInspectionVM;
        }


        public void CleanupAll()
        {
            // 자식들 하나하나 청소 시키기
            ProductVM.Cleanup();
            RecipeVM.Cleanup();
            PartVM.Cleanup();
            InfoVM.Cleanup();
        }

        // 작업 수정 뷰모델
        public WorkEditViewModel WorkEditVM { get; } = new WorkEditViewModel();

        public ProductViewModel ProductVM { get; } = new ProductViewModel();
        public RecipeViewModel RecipeVM { get; } = new RecipeViewModel();
        public PartViewModel PartVM { get; } = new PartViewModel();
        public InfoViewModel InfoVM { get; } = new InfoViewModel();

    }
}
