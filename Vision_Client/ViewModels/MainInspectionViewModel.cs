using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Views;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _title = "VISION INSPECTION SYSTEM";

        public MainInspectionViewModel()
        {
        }

        // [API 테스트 버튼 명령]
        [RelayCommand]
        private void OpenApiTestWindow()
        {
            // 새 창 생성
            var testWindow = new APITEST();

            testWindow.Show();
        }

        // [작업 변경 버튼 명령]
        [RelayCommand]
        private void OpenWorkChangeWindow()
        {
            // 작업 변경 창 생성
            var workChangeWindow = new WorkChangeView();

            workChangeWindow.Show();
        }

        [RelayCommand]
        private void OpenWorkEditWindow()
        {
            // 작업 수정 창 생성
            var workEditWindow = new WorkEditView();

            workEditWindow.Show();
        }

    }
}
