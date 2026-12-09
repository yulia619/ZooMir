using System;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace ZooMir
{
    public partial class MainWindow : Window
    {
        private bool isLoggingIn;

        public MainWindow()
        {
            InitializeComponent();
            LoginBox.Focus();
        }

        private async void Login_Click(
            object sender, RoutedEventArgs e)
        {
            if (isLoggingIn)
                return;

            MessageText.Text = "";

            string login = LoginBox.Text.Trim();
            string password = PasswordBox.Password;

            if (string.IsNullOrWhiteSpace(login) ||
                string.IsNullOrWhiteSpace(password))
            {
                MessageText.Text = "Введите логин и пароль.";
                return;
            }

            isLoggingIn = true;
            IsEnabled = false;

            Session.Clear();

            try
            {
                MessageText.Text = "Выполняется авторизация...";

                ApiLoginResponse response =
                    await ApiClient.LoginAsync(login, password);

                if (response == null ||
                    response.User == null ||
                    string.IsNullOrWhiteSpace(response.Token))
                {
                    MessageText.Text =
                        "Получен некорректный ответ сервера.";

                    return;
                }

                Session.UserID = response.User.UserID;
                Session.FullName = response.User.FullName;
                Session.Login = response.User.Login;
                Session.Role =
                    (response.User.RoleName ?? "").Trim();

                Session.Token = response.Token;
                Session.TokenExpiresAt =
                    response.ExpiresAt.ToUniversalTime();

                if (!Session.IsAuthorized)
                {
                    Session.Clear();

                    MessageText.Text =
                        "Не удалось создать сессию пользователя.";

                    return;
                }

                WorkWindow window = new WorkWindow();

                Application.Current.MainWindow = window;

                window.Show();

                Close();
            }
            catch (HttpRequestException ex)
            {
                Session.Clear();

                MessageText.Text =
                    "Не удалось подключиться к API. " +
                    "Проверьте запуск сервера.";

                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (TaskCanceledException ex)
            {
                Session.Clear();

                MessageText.Text =
                    "Сервер не ответил вовремя. Повторите попытку.";

                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (InvalidOperationException ex)
            {
                Session.Clear();
                MessageText.Text = ex.Message;
            }
            catch (Exception ex)
            {
                Session.Clear();

                MessageText.Text =
                    "Не удалось выполнить авторизацию.";

                System.Diagnostics.Debug.WriteLine(ex);
            }
            finally
            {
                isLoggingIn = false;
                IsEnabled = true;
            }
        }

        private void Register_Click(
            object sender, RoutedEventArgs e)
        {
            RegisterWindow window = new RegisterWindow();

            window.Owner = this;

            if (window.ShowDialog() == true)
            {
                LoginBox.Text = window.RegisteredLogin;

                PasswordBox.Clear();
                PasswordBox.Focus();

                MessageText.Text =
                    "Регистрация выполнена. Введите пароль.";
            }
        }
    }
}
