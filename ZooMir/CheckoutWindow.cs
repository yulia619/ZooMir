using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZooMir
{
    public class CheckoutWindow : Window
    {
        private TextBox addressBox;
        private ComboBox deliveryBox;
        private ComboBox paymentBox;
        private TextBox commentBox;

        public CheckoutWindow()
        {
            Title = "Оформление заказа";
            Width = 480;
            Height = 530;
            MinWidth = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(
                Color.FromRgb(246, 251, 246)
            );

            BuildInterface();
            LoadAddress();
        }

        private void BuildInterface()
        {
            StackPanel panel = new StackPanel
            {
                Margin = new Thickness(25)
            };

            panel.Children.Add(new TextBlock
            {
                Text = "Оформление заказа",
                FontSize = 25,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(46, 125, 50)
                ),
                Margin = new Thickness(0, 0, 0, 18)
            });

            panel.Children.Add(Label("Адрес доставки"));

            addressBox = new TextBox
            {
                Height = 34,
                Margin = new Thickness(0, 5, 0, 12)
            };
            panel.Children.Add(addressBox);

            panel.Children.Add(Label("Способ доставки"));

            deliveryBox = new ComboBox
            {
                Height = 34,
                Margin = new Thickness(0, 5, 0, 12),
                ItemsSource = new string[]
                {
                    "Курьер",
                    "Самовывоз"
                },
                SelectedIndex = 0
            };
            deliveryBox.SelectionChanged += Delivery_Changed;
            panel.Children.Add(deliveryBox);

            panel.Children.Add(Label("Способ оплаты"));

            paymentBox = new ComboBox
            {
                Height = 34,
                Margin = new Thickness(0, 5, 0, 12),
                ItemsSource = new string[]
                {
                    "Картой при получении",
                    "Наличными при получении"
                },
                SelectedIndex = 0
            };
            panel.Children.Add(paymentBox);

            panel.Children.Add(Label("Комментарий к заказу"));

            commentBox = new TextBox
            {
                Height = 75,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 15)
            };
            panel.Children.Add(commentBox);

            Button confirm = new Button
            {
                Content = "Подтвердить заказ",
                Height = 42,
                Background = new SolidColorBrush(
                    Color.FromRgb(76, 175, 80)
                ),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 10, 0, 5)
            };

            confirm.Click += Confirm_Click;
            panel.Children.Add(confirm);

            Button cancel = new Button
            {
                Content = "Отмена",
                Height = 35,
                Margin = new Thickness(0, 5, 0, 0)
            };

            cancel.Click += delegate { Close(); };
            panel.Children.Add(cancel);

            Content = panel;
        }

        private TextBlock Label(string value)
        {
            return new TextBlock
            {
                Text = value,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(38, 53, 42)
                )
            };
        }

        private void LoadAddress()
        {
            DataTable table = Database.Query(
                "SELECT DeliveryAddress FROM dbo.KURS_Zoo_Users WHERE UserID=@id",
                Database.P("@id", Session.UserID)
            );

            if (table.Rows.Count > 0 &&
                table.Rows[0]["DeliveryAddress"] != DBNull.Value)
            {
                addressBox.Text = Convert.ToString(
                    table.Rows[0]["DeliveryAddress"]
                );
            }
        }

        private void Delivery_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (addressBox == null || deliveryBox.SelectedItem == null)
                return;

            if (Convert.ToString(deliveryBox.SelectedItem) == "Самовывоз")
            {
                addressBox.Text = "Пункт выдачи магазина";
                addressBox.IsReadOnly = true;
            }
            else
            {
                addressBox.IsReadOnly = false;
            }
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            string address = addressBox.Text.Trim();
            string delivery = Convert.ToString(deliveryBox.SelectedItem);
            string payment = Convert.ToString(paymentBox.SelectedItem);
            string comment = commentBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(address) ||
                address.Length > 250 ||
                string.IsNullOrWhiteSpace(delivery) ||
                string.IsNullOrWhiteSpace(payment) ||
                comment.Length > 250)
            {
                MessageBox.Show(
                    "Проверьте заполнение полей.",
                    "ЗооМир",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
                return;
            }

            if (Session.UserID <= 0 || !Session.IsCustomer)
                return;

            try
            {
                using (SqlConnection connection = Database.Connect())
                {
                    connection.Open();

                    using (SqlTransaction transaction =
                        connection.BeginTransaction(IsolationLevel.Serializable))
                    {
                        try
                        {
                            int statusId;

                            using (SqlCommand command = new SqlCommand(
                                @"SELECT StatusID
                                  FROM dbo.KURS_Zoo_OrderStatuses
                                  WHERE StatusName=N'Новый'",
                                connection, transaction))
                            {
                                object value = command.ExecuteScalar();

                                if (value == null || value == DBNull.Value)
                                    throw new Exception("Не найден статус «Новый».");

                                statusId = Convert.ToInt32(value);
                            }

                            DataTable items = new DataTable();

                            using (SqlCommand command = new SqlCommand(
                                @"SELECT c.ProductID,
                                         c.Quantity,
                                         p.Price,
                                         p.StockQuantity,
                                         p.IsActive,
                                         p.ProductName
                                  FROM dbo.KURS_Zoo_Cart c WITH (UPDLOCK, HOLDLOCK)
                                  INNER JOIN dbo.KURS_Zoo_Products p
                                    WITH (UPDLOCK, HOLDLOCK)
                                    ON p.ProductID=c.ProductID
                                  WHERE c.UserID=@user",
                                connection, transaction))
                            {
                                command.Parameters.AddWithValue(
                                    "@user", Session.UserID
                                );

                                using (SqlDataAdapter adapter =
                                    new SqlDataAdapter(command))
                                {
                                    adapter.Fill(items);
                                }
                            }

                            if (items.Rows.Count == 0)
                                throw new Exception("Корзина пуста.");

                            foreach (DataRow item in items.Rows)
                            {
                                int quantity = Convert.ToInt32(item["Quantity"]);
                                int stock = Convert.ToInt32(item["StockQuantity"]);
                                bool active = Convert.ToBoolean(item["IsActive"]);

                                if (!active || quantity > stock)
                                {
                                    throw new Exception(
                                        "Недостаточно товара: " +
                                        Convert.ToString(item["ProductName"])
                                    );
                                }
                            }

                            int orderId;

                            using (SqlCommand command = new SqlCommand(
                                @"INSERT INTO dbo.KURS_Zoo_Orders
                                  (UserID, StatusID, DeliveryAddress,
                                   DeliveryMethod, PaymentMethod, Comment)
                                  VALUES
                                  (@user, @status, @address,
                                   @delivery, @payment, @comment);

                                  SELECT CAST(SCOPE_IDENTITY() AS INT);",
                                connection, transaction))
                            {
                                command.Parameters.AddWithValue(
                                    "@user", Session.UserID
                                );
                                command.Parameters.AddWithValue(
                                    "@status", statusId
                                );
                                command.Parameters.AddWithValue(
                                    "@address", address
                                );
                                command.Parameters.AddWithValue(
                                    "@delivery", delivery
                                );
                                command.Parameters.AddWithValue(
                                    "@payment", payment
                                );
                                command.Parameters.AddWithValue(
                                    "@comment",
                                    string.IsNullOrEmpty(comment)
                                        ? (object)DBNull.Value
                                        : comment
                                );

                                orderId = Convert.ToInt32(
                                    command.ExecuteScalar()
                                );
                            }

                            foreach (DataRow item in items.Rows)
                            {
                                int productId = Convert.ToInt32(item["ProductID"]);
                                int quantity = Convert.ToInt32(item["Quantity"]);
                                decimal price = Convert.ToDecimal(item["Price"]);

                                using (SqlCommand command = new SqlCommand(
                                    @"UPDATE dbo.KURS_Zoo_Products
                                      SET StockQuantity=StockQuantity-@quantity
                                      WHERE ProductID=@product
                                        AND IsActive=1
                                        AND StockQuantity>=@quantity",
                                    connection, transaction))
                                {
                                    command.Parameters.AddWithValue(
                                        "@quantity", quantity
                                    );
                                    command.Parameters.AddWithValue(
                                        "@product", productId
                                    );

                                    if (command.ExecuteNonQuery() != 1)
                                        throw new Exception(
                                            "Остаток товара изменился. Повторите заказ."
                                        );
                                }

                                using (SqlCommand command = new SqlCommand(
                                    @"INSERT INTO dbo.KURS_Zoo_OrderItems
                                      (OrderID, ProductID, Quantity, UnitPrice)
                                      VALUES
                                      (@order, @product, @quantity, @price)",
                                    connection, transaction))
                                {
                                    command.Parameters.AddWithValue(
                                        "@order", orderId
                                    );
                                    command.Parameters.AddWithValue(
                                        "@product", productId
                                    );
                                    command.Parameters.AddWithValue(
                                        "@quantity", quantity
                                    );
                                    command.Parameters.AddWithValue(
                                        "@price", price
                                    );

                                    command.ExecuteNonQuery();
                                }
                            }

                            using (SqlCommand command = new SqlCommand(
                                "DELETE FROM dbo.KURS_Zoo_Cart WHERE UserID=@user",
                                connection, transaction))
                            {
                                command.Parameters.AddWithValue(
                                    "@user", Session.UserID
                                );
                                command.ExecuteNonQuery();
                            }

                            transaction.Commit();

                            MessageBox.Show(
                                "Заказ №" + orderId +
                                " успешно оформлен.",
                                "ЗооМир",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information
                            );

                            DialogResult = true;
                            Close();
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Ошибка оформления заказа",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
        }
    }
}
