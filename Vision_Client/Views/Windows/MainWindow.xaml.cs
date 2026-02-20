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
using Vision_Client.Services.InfraStructure;

namespace Vision_Client.Views
{
    // 새 브랜치 따서 PR 테스트
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            this.Loaded += MainWindow_Loaded;
            this.Closing += MainWindow_Closing;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // 로그인 상태 확인
            if (!LoginManager.IsLoggedIn)
            {
                // 로그인하지 않은 경우 로그인 화면으로 이동
                var loginWindow = new LOGIN();
                loginWindow.Show();
                this.Hide();
                return;
            }

            // 권한에 따른 UI 제어
            ApplyRoleBasedPermissions();

            // 현재 사용자 정보 표시 (선택사항)
            this.Title = $"Vision System - {LoginManager.CurrentUsername} ({LoginManager.CurrentRole})";
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 로그아웃 처리
            LoginManager.Logout();
        }

        /// <summary>
        /// 권한에 따른 기능 활성화/비활성화
        /// </summary>
        private void ApplyRoleBasedPermissions()
        {
            if (!LoginManager.IsLoggedIn)
                return;

            // 예시: 관리자 권한이 아닌 경우 특정 기능 비활성화
            // 실제 UI 요소에 따라 조정 필요
            bool isAdmin = LoginManager.IsAdmin;

            // 여기에 MainWindow의 UI 요소들을 제어하는 로직 추가
            // 예시:
            // btnDelete.IsEnabled = isAdmin;
            // btnEdit.IsEnabled = isAdmin;
            // menuItemSettings.IsEnabled = isAdmin;
            // menuItemUserManagement.IsEnabled = isAdmin;

            // 일반 사용자는 조회만 가능
            // 관리자는 모든 기능 사용 가능

            // 예시 로그
            System.Diagnostics.Debug.WriteLine($"권한 적용: {LoginManager.CurrentRole}, 관리자: {isAdmin}");
        }

        /// <summary>
        /// 로그아웃 버튼 클릭 핸들러 (MainWindow.xaml에 버튼 추가 시 사용)
        /// </summary>
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "로그아웃하시겠습니까?",
                "로그아웃",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                LoginManager.Logout();

                // 로그인 화면으로 이동
                var loginWindow = new LOGIN();
                loginWindow.Show();
                this.Close();
            }
        }
    }
}