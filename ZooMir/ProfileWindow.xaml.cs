using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Mail;
using System.Windows;

namespace ZooMir
{
    public partial class ProfileWindow : Window
    {
        private readonly int userId;
        private readonly DataRow original;

        public ProfileWindow() : this(Session.UserID)
        {
        }

        public ProfileWindow(int selectedUserId)
        {
            InitializeComponent();

            if (!Session.IsAuthorized || (!Session.IsAdmin && (!Session.IsCustomer || selectedUserId != Session.UserID)))
                throw new InvalidOperationException("Недостаточно прав.");

            userId = selectedUserId;

            DataTable table = Database.Query("SELECT u.UserID, u.FullName, u.Login, u.Phone, u.Email, u.DeliveryAddress FROM dbo.KURS_Zoo_Users u INNER JOIN dbo.KURS_Zoo_Roles r ON r.RoleID = u.RoleID WHERE u.UserID = @id AND r.RoleName = N'Покупатель'", Database.P("@id", userId));

            if (table.Rows.Count != 1)
                throw new InvalidOperationException("Покупатель не найден.");

            original = table.Rows[0];

            TitleText.Text = Session.IsAdmin ? "Редактирование покупателя" : "Личный кабинет";

            FullNameBox.Text = Convert.ToString(original["FullName"]);
            LoginBox.Text = Convert.ToString(original["Login"]);
            PhoneBox.Text = Convert.ToString(original["Phone"]);
            EmailBox.Text = Convert.ToString(original["Email"]);
            AddressBox.Text = Convert.ToString(original["DeliveryAddress"]);
        }

        public static bool ValidPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone) || phone.Length > 20)
                return false;

            if (phone.Any(c => !(c >= '0' && c <= '9') && c != '+' && c != '(' && c != ')' && c != '-' && c != ' '))
                return false;

            if (phone.Count(c => c == '+') > 1 || (phone.Contains("+") && !phone.StartsWith("+")))
                return false;

            int digits = phone.Count(c => c >= '0' && c <= '9');

            return digits >= 10 && digits <= 15;
        }

        public static bool ValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Length > 100)
                return false;

            try
            {
                MailAddress address = new MailAddress(email);

                return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase) && address.Host.Contains(".");
            }
            catch
            {
                return false;
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            MessageText.Text = "";

            if (!Session.IsAuthorized || (!Session.IsAdmin && (!Session.IsCustomer || userId != Session.UserID)))
                return;

            string fullName = FullNameBox.Text.Trim();
            string phone = PhoneBox.Text.Trim();
            string email = EmailBox.Text.Trim();
            string address = AddressBox.Text.Trim();

            if (fullName.Length < 3 || fullName.Length > 150 || fullName.Any(char.IsDigit) || !fullName.Any(char.IsLetter))
            {
                MessageText.Text = "Введите корректное ФИО.";
                return;
            }

            if (!ValidPhone(phone))
            {
                MessageText.Text = "Введите корректный телефон.";
                return;
            }

            if (!ValidEmail(email))
            {
                MessageText.Text = "Введите корректную электронную почту.";
                return;
            }

            if (address.Length == 0 || address.Length > 250)
            {
                MessageText.Text = "Укажите адрес доставки.";
                return;
            }

            try
            {
                int duplicate = Convert.ToInt32(Database.Scalar("SELECT COUNT(*) FROM dbo.KURS_Zoo_Users WHERE Email = @email AND UserID <> @id", Database.P("@email", email), Database.P("@id", userId)));

                if (duplicate > 0)
                {
                    MessageText.Text = "Эта электронная почта уже используется.";
                    return;
                }

                int affected = Database.Execute("UPDATE u SET FullName = @name, Phone = @phone, Email = @email, DeliveryAddress = @address FROM dbo.KURS_Zoo_Users u INNER JOIN dbo.KURS_Zoo_Roles r ON r.RoleID = u.RoleID WHERE u.UserID = @id AND r.RoleName = N'Покупатель' AND (@admin = 1 OR u.UserID = @currentUser) AND u.FullName = @oldName AND u.Phone = @oldPhone AND u.Email = @oldEmail AND ISNULL(u.DeliveryAddress, N'') = @oldAddress", Database.P("@name", fullName), Database.P("@phone", phone), Database.P("@email", email), Database.P("@address", address), Database.P("@id", userId), Database.P("@admin", Session.IsAdmin), Database.P("@currentUser", Session.UserID), Database.P("@oldName", Convert.ToString(original["FullName"])), Database.P("@oldPhone", Convert.ToString(original["Phone"])), Database.P("@oldEmail", Convert.ToString(original["Email"])), Database.P("@oldAddress", Convert.ToString(original["DeliveryAddress"])));

                if (affected != 1)
                {
                    MessageText.Text = "Данные были изменены другим пользователем. Откройте окно повторно.";
                    return;
                }

                if (Session.UserID == userId)
                    Session.FullName = fullName;

                DialogResult = true;
            }
            catch (SqlException ex)
            {
                MessageText.Text = ex.Number == 2601 || ex.Number == 2627 ? "Электронная почта уже используется." : "Не удалось сохранить данные.";

                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (Exception ex)
            {
                MessageText.Text = "Не удалось сохранить данные.";

                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}