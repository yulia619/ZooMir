using System;
using System.Data.SqlClient;
using System.Linq;
using System.Windows;

namespace ZooMir
{
    public partial class RegisterWindow : Window
    {
        public string RegisteredLogin { get; private set; }

        public RegisterWindow()
        {
            InitializeComponent();
            FullNameBox.Focus();
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            MessageText.Text = "";

            string fullName = FullNameBox.Text.Trim();
            string login = LoginBox.Text.Trim();
            string password = PasswordBox.Password;
            string repeat = RepeatPasswordBox.Password;
            string phone = PhoneBox.Text.Trim();
            string email = EmailBox.Text.Trim();
            string address = AddressBox.Text.Trim();

            if (new[] { fullName, login, password, repeat, phone, email, address }.Any(string.IsNullOrWhiteSpace))
            {
                MessageText.Text = "Заполните все поля.";
                return;
            }

            if (fullName.Length < 3 || fullName.Length > 150 || fullName.Any(char.IsDigit) || !fullName.Any(char.IsLetter))
            {
                MessageText.Text = "Введите корректное ФИО.";
                return;
            }

            if (login.Length < 3 || login.Length > 50 || login.Any(c => !char.IsLetterOrDigit(c) && c != '_' && c != '-' && c != '.'))
            {
                MessageText.Text = "Логин должен содержать от 3 до 50 допустимых символов.";
                return;
            }

            if (password.Length < 8 || password.Length > 100)
            {
                MessageText.Text = "Пароль должен содержать от 8 до 100 символов.";
                return;
            }

            if (password != repeat)
            {
                MessageText.Text = "Пароли не совпадают.";
                return;
            }

            if (!ProfileWindow.ValidPhone(phone))
            {
                MessageText.Text = "Введите корректный телефон.";
                return;
            }

            if (!ProfileWindow.ValidEmail(email))
            {
                MessageText.Text = "Введите корректную электронную почту.";
                return;
            }

            if (address.Length > 250)
            {
                MessageText.Text = "Адрес не должен превышать 250 символов.";
                return;
            }

            try
            {
                int duplicate = Convert.ToInt32(Database.Scalar("SELECT COUNT(*) FROM dbo.KURS_Zoo_Users WHERE Login = @login OR Email = @email", Database.P("@login", login), Database.P("@email", email)));

                if (duplicate > 0)
                {
                    MessageText.Text = "Логин или электронная почта уже используются.";
                    return;
                }

                object role = Database.Scalar("SELECT RoleID FROM dbo.KURS_Zoo_Roles WHERE RoleName = N'Покупатель'");

                if (role == null || role == DBNull.Value)
                {
                    MessageText.Text = "Роль покупателя отсутствует в базе данных.";
                    return;
                }

                string passwordHash = Security.HashPassword(password);

                int affected = Database.Execute("INSERT INTO dbo.KURS_Zoo_Users (RoleID, FullName, Login, PasswordHash, Phone, Email, DeliveryAddress) VALUES (@role, @name, @login, @hash, @phone, @email, @address)", Database.P("@role", Convert.ToInt32(role)), Database.P("@name", fullName), Database.P("@login", login), Database.P("@hash", passwordHash), Database.P("@phone", phone), Database.P("@email", email), Database.P("@address", address));

                if (affected != 1)
                {
                    MessageText.Text = "Не удалось зарегистрировать пользователя.";
                    return;
                }

                RegisteredLogin = login;
                DialogResult = true;
            }
            catch (SqlException ex)
            {
                MessageText.Text = ex.Number == 2601 || ex.Number == 2627 ? "Логин или электронная почта уже используются." : "Ошибка регистрации. Проверьте подключение к базе данных.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (Exception ex)
            {
                MessageText.Text = "Не удалось зарегистрировать пользователя.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}