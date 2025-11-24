using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _title = "VISION INSPECTION SYSTEM";

        public MainInspectionViewModel()
        {
        }
    }
}
