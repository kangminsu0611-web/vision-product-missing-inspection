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


        public ProductViewModel ProductVM { get; } = new ProductViewModel();
        public RecipeViewModel RecipeVM { get; } = new RecipeViewModel();
        public PartViewModel PartVM { get; } = new PartViewModel();
        //public InfoViewModel InfoVM { get; } = new InfoViewModel();

    }
}
