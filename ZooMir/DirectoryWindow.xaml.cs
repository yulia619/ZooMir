using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace ZooMir
{
    public partial class DirectoryWindow : Window
    {
        private readonly string tableName;
        private readonly string idColumn;
        private readonly string nameColumn;
        private readonly bool isSupplier;
        private int selectedId;
        private bool loaded;

        public DirectoryWindow(string type)
        {
            InitializeComponent();

            if (!Session.IsAdmin)
                throw new InvalidOperationException("Недостаточно прав.");

            switch (type)
            {
                case "Categories":
                    tableName = "dbo.KURS_Zoo_Categories";
                    idColumn = "CategoryID";
                    nameColumn = "CategoryName";
                    TitleText.Text = "Категории товаров";
                    break;

                case "Manufacturers":
                    tableName = "dbo.KURS_Zoo_Manufacturers";
                    idColumn = "ManufacturerID";
                    nameColumn = "ManufacturerName";
                    TitleText.Text = "Производители";
                    break;

                case "Suppliers":
                    tableName = "dbo.KURS_Zoo_Suppliers";
                    idColumn = "SupplierID";
                    nameColumn = "SupplierName";
                    TitleText.Text = "Поставщики";
                    isSupplier = true;
                    break;

                default:
                    throw new ArgumentException("Неизвестный справочник.");
            }

            SupplierPanel.Visibility = isSupplier ? Visibility.Visible : Visibility.Collapsed;
            PhoneColumn.Visibility = isSupplier ? Visibility.Visible : Visibility.Collapsed;
            ContactColumn.Visibility = isSupplier ? Visibility.Visible : Visibility.Collapsed;
            NameBox.MaxLength = isSupplier ? 150 : 100;

            loaded = true;
            LoadData();
        }

        private void LoadData()
        {
            string sql = "SELECT " + idColumn + " AS ID, " + nameColumn + " AS Name" + (isSupplier ? ", Phone, ContactPerson" : "") + " FROM " + tableName + " ORDER BY " + nameColumn;

            DataTable table = Database.Query(sql);

            DirectoryGrid.ItemsSource = table.DefaultView;
            CountText.Text = "Количество записей: " + table.Rows.Count;

            ClearFields();
        }

        private void ClearFields()
        {
            selectedId = 0;
            DirectoryGrid.SelectedItem = null;
            NameBox.Clear();
            PhoneBox.Clear();
            ContactBox.Clear();
            EditTitleText.Text = "Добавление записи";
            DeleteButton.IsEnabled = false;
        }

        private void Directory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!loaded)
                return;

            DataRowView row = DirectoryGrid.SelectedItem as DataRowView;

            if (row == null)
            {
                selectedId = 0;
                NameBox.Clear();
                PhoneBox.Clear();
                ContactBox.Clear();
                EditTitleText.Text = "Добавление записи";
                DeleteButton.IsEnabled = false;
                return;
            }

            selectedId = Convert.ToInt32(row["ID"]);
            NameBox.Text = Convert.ToString(row["Name"]);

            if (isSupplier)
            {
                PhoneBox.Text = Convert.ToString(row["Phone"]);
                ContactBox.Text = Convert.ToString(row["ContactPerson"]);
            }

            EditTitleText.Text = "Редактирование записи";
            DeleteButton.IsEnabled = true;
            MessageText.Text = "";
        }

        private void New_Click(object sender, RoutedEventArgs e)
        {
            ClearFields();
            MessageText.Text = "";
            NameBox.Focus();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            MessageText.Text = "";

            string name = NameBox.Text.Trim();
            string phone = PhoneBox.Text.Trim();
            string contact = ContactBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageText.Text = "Введите наименование.";
                return;
            }

            if (isSupplier && (string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(contact)))
            {
                MessageText.Text = "Заполните телефон и контактное лицо.";
                return;
            }

            if (isSupplier && (!Regex.IsMatch(phone, @"^\+?[0-9 ()-]+$") || phone.Count(char.IsDigit) < 10 || phone.Count(char.IsDigit) > 15))
            {
                MessageText.Text = "Введите корректный телефон.";
                return;
            }

            try
            {
                int count = Convert.ToInt32(Database.Scalar("SELECT COUNT(*) FROM " + tableName + " WHERE " + nameColumn + " = @name AND " + idColumn + " <> @id", Database.P("@name", name), Database.P("@id", selectedId)));

                if (count > 0)
                {
                    MessageText.Text = "Запись с таким наименованием уже существует.";
                    return;
                }

                string sql;

                if (selectedId == 0)
                {
                    if (isSupplier)
                        sql = "INSERT INTO " + tableName + " (" + nameColumn + ", Phone, ContactPerson) VALUES (@name, @phone, @contact)";
                    else
                        sql = "INSERT INTO " + tableName + " (" + nameColumn + ") VALUES (@name)";
                }
                else
                {
                    if (isSupplier)
                        sql = "UPDATE " + tableName + " SET " + nameColumn + " = @name, Phone = @phone, ContactPerson = @contact WHERE " + idColumn + " = @id";
                    else
                        sql = "UPDATE " + tableName + " SET " + nameColumn + " = @name WHERE " + idColumn + " = @id";
                }

                int affected = Database.Execute(sql, Database.P("@name", name), Database.P("@phone", phone), Database.P("@contact", contact), Database.P("@id", selectedId));

                if (affected != 1)
                {
                    LoadData();
                    MessageText.Text = "Запись не найдена. Список обновлён.";
                    return;
                }

                LoadData();
                MessageText.Text = "Запись сохранена.";
            }
            catch (SqlException ex)
            {
                MessageText.Text = ex.Number == 2601 || ex.Number == 2627 ? "Такая запись уже существует." : "Не удалось сохранить запись.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (Exception ex)
            {
                MessageText.Text = "Не удалось сохранить запись.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin || selectedId <= 0)
                return;

            try
            {
                int count = Convert.ToInt32(Database.Scalar("SELECT COUNT(*) FROM dbo.KURS_Zoo_Products WHERE " + idColumn + " = @id", Database.P("@id", selectedId)));

                if (count > 0)
                {
                    MessageText.Text = "Нельзя удалить запись, связанную с товарами.";
                    return;
                }

                int affected = Database.Execute("DELETE FROM " + tableName + " WHERE " + idColumn + " = @id", Database.P("@id", selectedId));

                LoadData();
                MessageText.Text = affected == 1 ? "Запись удалена." : "Запись не найдена.";
            }
            catch (SqlException ex)
            {
                MessageText.Text = ex.Number == 547 ? "Запись используется в других таблицах." : "Не удалось удалить запись.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (Exception ex)
            {
                MessageText.Text = "Не удалось удалить запись.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}