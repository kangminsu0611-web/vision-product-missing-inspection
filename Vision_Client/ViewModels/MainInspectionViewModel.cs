using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Vision_Client.Common;
using Vision_Client.Views;
using Vision_Client.Views.Windows;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _title = "VISION INSPECTION SYSTEM";

        [ObservableProperty]
        private string _modelName = "";

        [ObservableProperty]
        private string _recipeName = "";

        [ObservableProperty]
        private string _currentDateTime = "";

        [ObservableProperty]
        private bool _isAutoMode = true; // 기본값은 자동 모드

        [ObservableProperty]
        private bool _isManualMode = false;

        private DispatcherTimer? _timer;

        public MainInspectionViewModel()
        {
            // 초기 시간 설정
            UpdateDateTime();
            
            // 실시간 시간 업데이트 타이머 시작
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (s, e) => UpdateDateTime();
            _timer.Start();

            // 레시피 선택 메시지 수신 등록
            WeakReferenceMessenger.Default.Register<RecipeSelectedMessage>(this, (r, m) =>
            {
                if (m.Value != null)
                {
                    RecipeName = m.Value.Name;
                    
                    // 모델명 설정
                    if (m.Model != null)
                    {
                        ModelName = m.Model.Name;
                    }
                }
            });
        }

        private void UpdateDateTime()
        {
            CurrentDateTime = DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        }

        // 자동 모드가 변경될 때 수동 모드를 해제
        partial void OnIsAutoModeChanged(bool value)
        {
            if (value)
            {
                IsManualMode = false;
            }
        }

        // 수동 모드가 변경될 때 자동 모드를 해제
        partial void OnIsManualModeChanged(bool value)
        {
            if (value)
            {
                IsAutoMode = false;
            }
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
