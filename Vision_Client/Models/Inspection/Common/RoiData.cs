using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models.Inspection.Common
{
    public partial class RoiData : ObservableObject
    {
        [ObservableProperty] private string _id;
        [ObservableProperty] private string _name;
        [ObservableProperty] private int _x;
        [ObservableProperty] private int _y;
        [ObservableProperty] private int _w;
        [ObservableProperty] private int _h;
    }
}
