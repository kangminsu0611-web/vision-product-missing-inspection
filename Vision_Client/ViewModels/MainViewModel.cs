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

namespace Vision_Client.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {

        public MainInspectionViewModel MainInspectionVM { get; } = new MainInspectionViewModel();

        [ObservableProperty]
        private object _currentView;

        public MainViewModel()
        {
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
