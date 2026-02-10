using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Vision_Client.ViewModels;
using Vision_Client.Models.Domain;

namespace Vision_Client.Views.Windows
{
    /// <summary>
    /// WorkChangeView.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class WorkChangeView : Window
    {
        public WorkChangeView()
        {
            InitializeComponent();
        }

        private void RecipeDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGrid dataGrid)
            {
                if (dataGrid.SelectedItem is Recipe selectedRecipe)
                {
                    // DataGrid의 DataContext는 RecipeViewModel
                    if (dataGrid.DataContext is RecipeViewModel recipeViewModel)
                    {
                        // SelectedItem을 설정하면 OnItemSelected가 호출되어 메시지가 발송됨
                        recipeViewModel.SelectedItem = selectedRecipe;
                        
                        // 레시피 선택 완료 후 창 닫기
                        this.Close();
                    }
                }
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}

