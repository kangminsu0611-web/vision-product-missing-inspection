using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Views;
using Vision_Client.Views.Windows;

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
        private async Task OpenWorkChangeWindow()
        {
            try
            {
                var workChangeVM = new WorkChangeViewModel();

                await workChangeVM.ProductVM.LoadDataAsync();

                // 작업 변경 창 생성
                var workChangeWindow = new WorkChangeView();
                workChangeWindow.DataContext = workChangeVM; // 뷰모델 주입

                workChangeWindow.Show();
            }
            catch (Exception ex)
            {
                // 예외 처리
                MessageBox.Show($"작업 변경 창을 여는 중 오류가 발생했습니다: {ex.Message}");
            }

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
