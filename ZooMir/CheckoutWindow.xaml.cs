using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ZooMir
{
    public partial class CheckoutWindow : Window
    {
        private readonly int userId;
        private string courierAddress = "";
        private bool pickupSelected;
        private bool submitting;
        private DataTable snapshot;

        public CheckoutWindow()
        {
            InitializeComponent();

            if (!Session.IsAuthorized || !Session.IsCustomer)
                throw new InvalidOperationException("Оформление заказа доступно только покупателю.");

            userId = Session.UserID;

            LoadCustomerData();

            DeliveryBox.SelectedIndex = 0;
            PaymentBox.SelectedIndex = 0;

            LoadOrderTotal();
        }

        private void LoadCustomerData()
        {
            DataTable table = Database.Query("SELECT FullName, Phone, DeliveryAddress FROM dbo.KURS_Zoo_Users WHERE UserID = @id", Database.P("@id", userId));

            if (table.Rows.Count != 1)
                throw new InvalidOperationException("Покупатель не найден.");

            DataRow row = table.Rows[0];

            CustomerBox.Text = Convert.ToString(row["FullName"]);
            PhoneBox.Text = Convert.ToString(row["Phone"]);
            CustomerBox.IsReadOnly = true;
            PhoneBox.IsReadOnly = true;

            courierAddress = Convert.ToString(row["DeliveryAddress"]);
            AddressBox.Text = courierAddress;
        }

        private void LoadOrderTotal()
        {
            snapshot = Database.Query("SELECT ProductID, ProductName, Quantity, Price, TotalAmount, StockQuantity, IsActive FROM dbo.KURS_Zoo_ViewCart WHERE UserID = @user ORDER BY ProductID", Database.P("@user", userId));

            OrderGrid.ItemsSource = snapshot.DefaultView;
            OrderGrid.IsReadOnly = true;
            OrderGrid.AutoGenerateColumns = false;
            OrderGrid.CanUserAddRows = false;

            int quantity = snapshot.AsEnumerable().Sum(row => Convert.ToInt32(row["Quantity"]));
            decimal total = snapshot.AsEnumerable().Sum(row => Convert.ToDecimal(row["TotalAmount"]));

            QuantityText.Text = "Количество товаров: " + quantity + " шт.";
            TotalText.Text = "Итого: " + total.ToString("N2") + " руб.";

            ConfirmButton.IsEnabled = !submitting && CartAvailable();
        }

        private bool CartAvailable()
        {
            return snapshot != null && snapshot.Rows.Count > 0 && snapshot.AsEnumerable().All(row => Convert.ToBoolean(row["IsActive"]) && Convert.ToInt32(row["Quantity"]) > 0 && Convert.ToInt32(row["Quantity"]) <= Convert.ToInt32(row["StockQuantity"]));
        }

        private void Delivery_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (AddressBox == null || DeliveryBox == null)
                return;

            ComboBoxItem selected = DeliveryBox.SelectedItem as ComboBoxItem;

            if (selected == null)
                return;

            bool pickup = Convert.ToString(selected.Content) == "Самовывоз";

            if (pickup && !pickupSelected)
                courierAddress = AddressBox.Text;

            if (pickup)
                AddressBox.Text = "Пункт выдачи магазина";
            else if (pickupSelected)
                AddressBox.Text = courierAddress;

            AddressBox.IsEnabled = !pickup;
            pickupSelected = pickup;
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            if (submitting)
                return;

            MessageText.Text = "";

            if (!Session.IsCustomer || Session.UserID != userId)
            {
                MessageText.Text = "Сессия пользователя недействительна.";
                return;
            }

            if (!CartAvailable())
            {
                MessageText.Text = "Проверьте наличие товаров в корзине.";
                return;
            }

            ComboBoxItem delivery = DeliveryBox.SelectedItem as ComboBoxItem;
            ComboBoxItem payment = PaymentBox.SelectedItem as ComboBoxItem;

            if (delivery == null || payment == null)
            {
                MessageText.Text = "Выберите доставку и способ оплаты.";
                return;
            }

            string deliveryMethod = Convert.ToString(delivery.Content);
            string paymentMethod = Convert.ToString(payment.Content);
            string address = deliveryMethod == "Самовывоз" ? "Пункт выдачи магазина" : AddressBox.Text.Trim();
            string comment = CommentBox.Text.Trim();

            if (deliveryMethod != "Курьер" && deliveryMethod != "Самовывоз")
            {
                MessageText.Text = "Некорректный способ доставки.";
                return;
            }

            if (paymentMethod != "Картой при получении" && paymentMethod != "Наличными при получении")
            {
                MessageText.Text = "Некорректный способ оплаты.";
                return;
            }

            if (string.IsNullOrWhiteSpace(address) || address.Length > 250 || comment.Length > 250)
            {
                MessageText.Text = "Укажите корректный адрес. Адрес и комментарий — до 250 символов.";
                return;
            }

            submitting = true;
            ConfirmButton.IsEnabled = false;

            bool allowRetry = true;

            try
            {
                CreateOrder(deliveryMethod, address, paymentMethod, comment);
                allowRetry = false;
                DialogResult = true;
            }
            catch (InvalidOperationException ex)
            {
                MessageText.Text = ex.Message;

                try
                {
                    LoadOrderTotal();
                }
                catch (Exception refreshError)
                {
                    snapshot = null;
                    System.Diagnostics.Debug.WriteLine(refreshError);
                }
            }
            catch (Exception ex)
            {
                allowRetry = false;
                MessageText.Text = "Не удалось подтвердить оформление. Закройте окно и проверьте историю заказов.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            finally
            {
                submitting = false;
                ConfirmButton.IsEnabled = allowRetry && CartAvailable();
            }
        }

        private int CreateOrder(string delivery, string address, string payment, string comment)
        {
            using (SqlConnection connection = Database.Connect())
            {
                connection.Open();

                using (SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    DataTable items = new DataTable();

                    using (SqlCommand command = new SqlCommand("SELECT c.ProductID, c.Quantity, p.Price, p.StockQuantity, p.IsActive FROM dbo.KURS_Zoo_Cart c WITH (UPDLOCK, HOLDLOCK) INNER JOIN dbo.KURS_Zoo_Products p WITH (UPDLOCK, HOLDLOCK) ON p.ProductID = c.ProductID WHERE c.UserID = @user ORDER BY c.ProductID", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@user", userId);

                        using (SqlDataAdapter adapter = new SqlDataAdapter(command))
                            adapter.Fill(items);
                    }

                    if (items.Rows.Count == 0)
                        throw new InvalidOperationException("Корзина пуста.");

                    if (snapshot == null || snapshot.Rows.Count != items.Rows.Count)
                        throw new InvalidOperationException("Состав корзины изменился. Проверьте новую сумму и повторите оформление.");

                    foreach (DataRow item in items.Rows)
                    {
                        int productId = Convert.ToInt32(item["ProductID"]);
                        int quantity = Convert.ToInt32(item["Quantity"]);
                        int stock = Convert.ToInt32(item["StockQuantity"]);
                        decimal price = Convert.ToDecimal(item["Price"]);

                        if (!Convert.ToBoolean(item["IsActive"]) || quantity <= 0 || quantity > stock || price <= 0)
                            throw new InvalidOperationException("Один из товаров недоступен или его недостаточно на складе.");

                        DataRow previous = snapshot.AsEnumerable().FirstOrDefault(row => Convert.ToInt32(row["ProductID"]) == productId);

                        if (previous == null || Convert.ToInt32(previous["Quantity"]) != quantity || Convert.ToDecimal(previous["Price"]) != price)
                            throw new InvalidOperationException("Цена или количество изменились. Проверьте новую сумму и повторите оформление.");
                    }

                    int orderId;

                    using (SqlCommand command = new SqlCommand("INSERT INTO dbo.KURS_Zoo_Orders (UserID, StatusID, OrderDate, DeliveryAddress, DeliveryMethod, PaymentMethod, Comment) OUTPUT INSERTED.OrderID VALUES (@user, (SELECT StatusID FROM dbo.KURS_Zoo_OrderStatuses WHERE StatusName = N'Новый'), SYSDATETIME(), @address, @delivery, @payment, @comment)", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@user", userId);
                        command.Parameters.AddWithValue("@address", address);
                        command.Parameters.AddWithValue("@delivery", delivery);
                        command.Parameters.AddWithValue("@payment", payment);
                        command.Parameters.AddWithValue("@comment", string.IsNullOrWhiteSpace(comment) ? (object)DBNull.Value : comment);

                        orderId = Convert.ToInt32(command.ExecuteScalar());
                    }

                    foreach (DataRow item in items.Rows)
                    {
                        int productId = Convert.ToInt32(item["ProductID"]);
                        int quantity = Convert.ToInt32(item["Quantity"]);
                        decimal price = Convert.ToDecimal(item["Price"]);

                        using (SqlCommand command = new SqlCommand("UPDATE dbo.KURS_Zoo_Products SET StockQuantity = StockQuantity - @quantity WHERE ProductID = @product AND IsActive = 1 AND StockQuantity >= @quantity", connection, transaction))
                        {
                            command.Parameters.AddWithValue("@quantity", quantity);
                            command.Parameters.AddWithValue("@product", productId);

                            if (command.ExecuteNonQuery() != 1)
                                throw new InvalidOperationException("Не удалось списать товар со склада.");
                        }

                        using (SqlCommand command = new SqlCommand("INSERT INTO dbo.KURS_Zoo_OrderItems (OrderID, ProductID, Quantity, UnitPrice) VALUES (@order, @product, @quantity, @price)", connection, transaction))
                        {
                            command.Parameters.AddWithValue("@order", orderId);
                            command.Parameters.AddWithValue("@product", productId);
                            command.Parameters.AddWithValue("@quantity", quantity);

                            SqlParameter parameter = command.Parameters.Add("@price", SqlDbType.Decimal);
                            parameter.Precision = 10;
                            parameter.Scale = 2;
                            parameter.Value = price;

                            command.ExecuteNonQuery();
                        }
                    }

                    using (SqlCommand command = new SqlCommand("DELETE FROM dbo.KURS_Zoo_Cart WHERE UserID = @user", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@user", userId);
                        command.ExecuteNonQuery();
                    }

                    transaction.Commit();

                    return orderId;
                }
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (!submitting)
                DialogResult = false;
        }
    }
}