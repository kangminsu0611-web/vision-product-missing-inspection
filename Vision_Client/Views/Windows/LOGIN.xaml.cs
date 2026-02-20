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
using Vision_Client.Views;

namespace Vision_Client
{
    /// <summary>
    /// LOGIN.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class LOGIN : Window
    {
        public LOGIN()
        {
            InitializeComponent();
            this.Loaded += LOGIN_Loaded;
        }

        private void LOGIN_Loaded(object sender, RoutedEventArgs e)
        {
            // 초기 포커스 설정
            txtUsername.Focus();
        }

        private void TextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.TextBox)
            {
                borderUsername.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6C5CE7"));
                lblUsernameError.Visibility = Visibility.Collapsed;
                lblLoginError.Visibility = Visibility.Collapsed;
            }
        }

        private void TextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.TextBox)
            {
                borderUsername.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DFE6E9"));
            }
        }

        private void PasswordBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.PasswordBox)
            {
                borderPassword.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6C5CE7"));
                lblPasswordError.Visibility = Visibility.Collapsed;
                lblLoginError.Visibility = Visibility.Collapsed;
            }
        }

        private void PasswordBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.PasswordBox)
            {
                borderPassword.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DFE6E9"));
            }
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                txtPassword.Focus();
            }
        }

        private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnLogin_Click(sender, e);
            }
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            // 에러 메시지 초기화
            lblUsernameError.Visibility = Visibility.Collapsed;
            lblPasswordError.Visibility = Visibility.Collapsed;
            lblLoginError.Visibility = Visibility.Collapsed;

            // 입력 값 가져오기
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Password;

            // 아이디와 비밀번호가 모두 비어있으면 user로 자동 로그인
            if (string.IsNullOrWhiteSpace(username) && string.IsNullOrWhiteSpace(password))
            {
                LoginManager.Login("user", UserRole.User);

                // MainWindow 표시
                var mainWindow = Application.Current.MainWindow;
                if (mainWindow == null)
                {
                    mainWindow = new MainWindow();
                    Application.Current.MainWindow = mainWindow;
                }

                mainWindow.Show();
                this.Close();
                return;
            }

            // 유효성 검사 (하나만 비어있는 경우)
            bool isValid = true;

            if (string.IsNullOrWhiteSpace(username))
            {
                lblUsernameError.Visibility = Visibility.Visible;
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                lblPasswordError.Visibility = Visibility.Visible;
                isValid = false;
            }

            if (!isValid)
            {
                return;
            }

            // 로그인 검증
            var role = AuthConfig.VerifyLogin(username, password);

            if (role.HasValue)
            {
                // 로그인 성공
                LoginManager.Login(username, role.Value);

                // MainWindow 표시
                var mainWindow = Application.Current.MainWindow;
                if (mainWindow == null)
                {
                    mainWindow = new MainWindow();
                    Application.Current.MainWindow = mainWindow;
                }

                mainWindow.Show();
                this.Close();
            }
            else
            {
                // 로그인 실패
                lblLoginError.Visibility = Visibility.Visible;
                txtPassword.Password = "";
                txtPassword.Focus();
            }
        }

        private void txtUsername_TextChanged(object sender, TextChangedEventArgs e)
        {

        }
    }
}
