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

namespace Vision_Client.Views
{
    /// <summary>
    /// API_TEST.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class APITEST : Window
    {
        public APITEST()
        {
            InitializeComponent();
        }

        // 창이 닫힐 때(Closed) 발생하는 이벤트 오버라이드
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            // DataContext(MainViewModel)를 꺼내서 청소 시킴
            if (this.DataContext is MainViewModel vm)
            {
                vm.CleanupAll();
            }
        }

    }
}
