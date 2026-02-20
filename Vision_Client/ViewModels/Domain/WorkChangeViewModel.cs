using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.ViewModels.Domain
{
    public class WorkChangeViewModel : ObservableObject
    {
        public ProductViewModel ProductVM { get; } = new ProductViewModel();
        public RecipeViewModel RecipeVM { get; } = new RecipeViewModel();
    }
}
