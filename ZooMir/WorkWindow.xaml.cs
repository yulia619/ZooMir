using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace ZooMir
{
    public partial class WorkWindow : Window
    {
        private List<Product> products = new List<Product>();
        private List<CartItem> cart = new List<CartItem>();
        private DataTable report;
        private bool initializing = true;

        public WorkWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAuthorized)
            {
                ReturnToLogin();
                return;
            }

            UserText.Text = Session.FullName + " | " + Session.Role;

            Visibility customerVisibility = Session.IsCustomer ? Visibility.Visible : Visibility.Collapsed;
            Visibility adminVisibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

            CatalogTab.Visibility = customerVisibility;
            CartTab.Visibility = customerVisibility;
            MyOrdersTab.Visibility = customerVisibility;
            ProfileButton.Visibility = customerVisibility;

            AdminTab.Visibility = adminVisibility;
            DirectoriesTab.Visibility = adminVisibility;
            AdminOrdersTab.Visibility = adminVisibility;
            CustomersTab.Visibility = adminVisibility;
            ReportTab.Visibility = adminVisibility;

            MainTabs.SelectedItem = Session.IsAdmin ? AdminTab : CatalogTab;

            Run(delegate
            {
                LoadProducts();

                if (Session.IsCustomer)
                {
                    LoadCart();
                    LoadMyOrders();
                }
                else
                {
                    LoadOrderStatuses();
                    LoadAdminOrders();
                    LoadCustomers();

                    ReportFromPicker.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                    ReportToPicker.SelectedDate = DateTime.Today;

                    InvalidateReport();
                }

                StatusText.Text = "Данные загружены.";
            });

            initializing = false;

            ApplyFilters();
            UpdateProductButtons();
            UpdateCartButtons();
        }

        private void Run(Action action)
        {
            try
            {
                action();
            }
            catch (SqlException ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);

                StatusText.Text = ex.Number == 1205 ? "Данные одновременно изменяются другим пользователем. Повторите операцию." : "Ошибка работы с базой данных. Проверьте подключение и повторите операцию.";
            }
            catch (InvalidOperationException ex)
            {
                StatusText.Text = ex.Message;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                StatusText.Text = "Не удалось выполнить операцию.";
            }
        }

        private void LoadProducts()
        {
            if (!Session.IsAuthorized)
                return;

            DataTable table = Database.Query("SELECT ProductID, Article, ProductName, CategoryID, CategoryName, ManufacturerID, ManufacturerName, SupplierID, SupplierName, Description, AnimalType, Price, StockQuantity, ImagePath, IsActive FROM dbo.KURS_Zoo_ViewProducts WHERE @admin = 1 OR IsActive = 1 ORDER BY ProductName", Database.P("@admin", Session.IsAdmin));

            products = table.AsEnumerable().Select(row => new Product
            {
                ProductID = Convert.ToInt32(row["ProductID"]),
                Article = Convert.ToString(row["Article"]),
                ProductName = Convert.ToString(row["ProductName"]),
                CategoryID = Convert.ToInt32(row["CategoryID"]),
                CategoryName = Convert.ToString(row["CategoryName"]),
                ManufacturerID = Convert.ToInt32(row["ManufacturerID"]),
                ManufacturerName = Convert.ToString(row["ManufacturerName"]),
                SupplierID = Convert.ToInt32(row["SupplierID"]),
                SupplierName = Convert.ToString(row["SupplierName"]),
                Description = Convert.ToString(row["Description"]),
                AnimalType = Convert.ToString(row["AnimalType"]),
                Price = Convert.ToDecimal(row["Price"]),
                StockQuantity = Convert.ToInt32(row["StockQuantity"]),
                ImagePath = Convert.ToString(row["ImagePath"]),
                IsActive = Convert.ToBoolean(row["IsActive"])
            }).ToList();

            if (Session.IsAdmin)
            {
                AdminGrid.ItemsSource = products;
                return;
            }

            bool previousState = initializing;

            initializing = true;

            try
            {
                string category = CategoryBox.SelectedItem as string;
                string manufacturer = ManufacturerBox.SelectedItem as string;

                CategoryBox.ItemsSource = new[] { "Все категории" }.Concat(products.Select(p => p.CategoryName).Distinct().OrderBy(x => x)).ToList();
                ManufacturerBox.ItemsSource = new[] { "Все производители" }.Concat(products.Select(p => p.ManufacturerName).Distinct().OrderBy(x => x)).ToList();

                CategoryBox.SelectedItem = category;
                ManufacturerBox.SelectedItem = manufacturer;

                if (CategoryBox.SelectedIndex < 0)
                    CategoryBox.SelectedIndex = 0;

                if (ManufacturerBox.SelectedIndex < 0)
                    ManufacturerBox.SelectedIndex = 0;
            }
            finally
            {
                initializing = previousState;
            }

            ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (initializing || !Session.IsCustomer)
                return;

            string search = SearchBox.Text.Trim().ToLowerInvariant();
            string category = CategoryBox.SelectedItem as string;
            string manufacturer = ManufacturerBox.SelectedItem as string;

            IEnumerable<Product> result = products.Where(p => p.IsActive);

            if (search.Length > 0)
                result = result.Where(p => p.ProductName.ToLowerInvariant().Contains(search) || p.Article.ToLowerInvariant().Contains(search));

            if (!string.IsNullOrEmpty(category) && category != "Все категории")
                result = result.Where(p => p.CategoryName == category);

            if (!string.IsNullOrEmpty(manufacturer) && manufacturer != "Все производители")
                result = result.Where(p => p.ManufacturerName == manufacturer);

            if (SortBox.SelectedIndex == 1)
                result = result.OrderBy(p => p.Price);
            else if (SortBox.SelectedIndex == 2)
                result = result.OrderByDescending(p => p.Price);
            else
                result = result.OrderBy(p => p.ProductName);

            List<Product> filtered = result.ToList();

            ProductsList.ItemsSource = filtered;
            CountText.Text = "Найдено товаров: " + filtered.Count;

            UpdateProductButtons();
        }

        private void Search_Changed(object sender, TextChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            SearchBox.Clear();
            CategoryBox.SelectedIndex = 0;
            ManufacturerBox.SelectedIndex = 0;
            SortBox.SelectedIndex = 0;

            ApplyFilters();
        }

        private void Product_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initializing)
                UpdateProductButtons();
        }

        private void UpdateProductButtons()
        {
            if (DetailsButton == null || AddToCartButton == null || ProductsList == null)
                return;

            Product product = ProductsList.SelectedItem as Product;

            DetailsButton.IsEnabled = Session.IsCustomer && product != null;
            AddToCartButton.IsEnabled = Session.IsCustomer && product != null && product.IsActive && product.StockQuantity > 0;
        }

        private void Details_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsCustomer)
                return;

            Product product = ProductsList.SelectedItem as Product;

            if (product == null)
                return;

            Run(delegate
            {
                ProductWindow window = new ProductWindow(product) { Owner = this };

                if (window.ShowDialog() == true)
                {
                    if (window.Quantity <= 0)
                        throw new InvalidOperationException("Некорректное количество товара.");

                    ChangeCart(product.ProductID, window.Quantity);
                    LoadCart();

                    StatusText.Text = "В корзину добавлено: " + product.ProductName + ", " + window.Quantity + " шт.";
                }
            });
        }

        private void AddToCart_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsCustomer)
                return;

            Product product = ProductsList.SelectedItem as Product;

            if (product == null)
                return;

            Run(delegate
            {
                ChangeCart(product.ProductID, 1);
                LoadCart();

                StatusText.Text = "Товар добавлен в корзину.";
            });
        }

        private void ChangeCart(int productId, int delta)
        {
            if (!Session.IsCustomer || !Session.IsAuthorized)
                throw new InvalidOperationException("Необходимо авторизоваться.");

            if (productId <= 0 || delta == 0)
                throw new InvalidOperationException("Некорректные данные товара.");

            using (SqlConnection connection = Database.Connect())
            {
                connection.Open();

                using (SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    int currentQuantity = 0;

                    using (SqlCommand command = new SqlCommand("SELECT Quantity FROM dbo.KURS_Zoo_Cart WITH (UPDLOCK, HOLDLOCK) WHERE UserID = @user AND ProductID = @product", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@user", Session.UserID);
                        command.Parameters.AddWithValue("@product", productId);

                        object value = command.ExecuteScalar();

                        if (value != null && value != DBNull.Value)
                            currentQuantity = Convert.ToInt32(value);
                    }

                    int quantity = checked(currentQuantity + delta);

                    if (quantity <= 0)
                    {
                        using (SqlCommand command = new SqlCommand("DELETE FROM dbo.KURS_Zoo_Cart WHERE UserID = @user AND ProductID = @product", connection, transaction))
                        {
                            command.Parameters.AddWithValue("@user", Session.UserID);
                            command.Parameters.AddWithValue("@product", productId);
                            command.ExecuteNonQuery();
                        }

                        transaction.Commit();
                        return;
                    }

                    if (delta > 0)
                    {
                        using (SqlCommand command = new SqlCommand("SELECT StockQuantity FROM dbo.KURS_Zoo_Products WITH (UPDLOCK, HOLDLOCK) WHERE ProductID = @product AND IsActive = 1", connection, transaction))
                        {
                            command.Parameters.AddWithValue("@product", productId);

                            object value = command.ExecuteScalar();

                            if (value == null || value == DBNull.Value)
                                throw new InvalidOperationException("Товар недоступен для продажи.");

                            if (quantity > Convert.ToInt32(value))
                                throw new InvalidOperationException("Недостаточно товара на складе.");
                        }
                    }

                    string sql = currentQuantity == 0 ? "INSERT INTO dbo.KURS_Zoo_Cart (UserID, ProductID, Quantity) VALUES (@user, @product, @quantity)" : "UPDATE dbo.KURS_Zoo_Cart SET Quantity = @quantity WHERE UserID = @user AND ProductID = @product";

                    using (SqlCommand command = new SqlCommand(sql, connection, transaction))
                    {
                        command.Parameters.AddWithValue("@user", Session.UserID);
                        command.Parameters.AddWithValue("@product", productId);
                        command.Parameters.AddWithValue("@quantity", quantity);

                        if (command.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("Не удалось изменить корзину.");
                    }

                    transaction.Commit();
                }
            }
        }

        private void LoadCart()
        {
            if (!Session.IsCustomer)
                return;

            CheckoutButton.IsEnabled = false;

            DataTable table = Database.Query("SELECT CartID, ProductID, UserID, ProductName, Quantity, Price, StockQuantity, ImagePath, IsActive FROM dbo.KURS_Zoo_ViewCart WHERE UserID = @user ORDER BY ProductName", Database.P("@user", Session.UserID));

            cart = table.AsEnumerable().Select(row => new CartItem
            {
                CartID = Convert.ToInt32(row["CartID"]),
                ProductID = Convert.ToInt32(row["ProductID"]),
                UserID = Convert.ToInt32(row["UserID"]),
                ProductName = Convert.ToString(row["ProductName"]),
                Quantity = Convert.ToInt32(row["Quantity"]),
                Price = Convert.ToDecimal(row["Price"]),
                StockQuantity = Convert.ToInt32(row["StockQuantity"]),
                ImagePath = Convert.ToString(row["ImagePath"]),
                IsActive = Convert.ToBoolean(row["IsActive"])
            }).ToList();

            CartGrid.ItemsSource = cart;
            TotalText.Text = "Итого: " + cart.Sum(x => x.Total).ToString("N2") + " руб.";
            CartTab.Header = "Корзина (" + cart.Sum(x => x.Quantity) + ")";

            CheckoutButton.IsEnabled = cart.Count > 0 && cart.All(x => x.IsActive && x.Quantity > 0 && x.Quantity <= x.StockQuantity);

            UpdateCartButtons();
        }

        private void Cart_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initializing)
                UpdateCartButtons();
        }

        private void UpdateCartButtons()
        {
            if (CartGrid == null || PlusButton == null || MinusButton == null || RemoveButton == null)
                return;

            CartItem item = CartGrid.SelectedItem as CartItem;

            MinusButton.IsEnabled = Session.IsCustomer && item != null;
            RemoveButton.IsEnabled = Session.IsCustomer && item != null;
            PlusButton.IsEnabled = Session.IsCustomer && item != null && item.IsActive && item.Quantity < item.StockQuantity;
        }

        private void Plus_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCart(1);
        }

        private void Minus_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCart(-1);
        }

        private void UpdateSelectedCart(int delta)
        {
            if (!Session.IsCustomer)
                return;

            CartItem item = CartGrid.SelectedItem as CartItem;

            if (item == null)
                return;

            Run(delegate
            {
                ChangeCart(item.ProductID, delta);
                LoadCart();

                StatusText.Text = "Корзина обновлена.";
            });
        }

        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsCustomer)
                return;

            CartItem item = CartGrid.SelectedItem as CartItem;

            if (item == null)
                return;

            Run(delegate
            {
                Database.Execute("DELETE FROM dbo.KURS_Zoo_Cart WHERE CartID = @id AND UserID = @user", Database.P("@id", item.CartID), Database.P("@user", Session.UserID));

                LoadCart();

                StatusText.Text = "Товар удалён из корзины.";
            });
        }

        private void RefreshCart_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsCustomer)
                return;

            Run(delegate
            {
                LoadCart();
                LoadProducts();

                StatusText.Text = "Корзина обновлена.";
            });
        }

        private void Checkout_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsCustomer)
                return;

            Run(delegate
            {
                LoadCart();

                if (!CheckoutButton.IsEnabled)
                    throw new InvalidOperationException("Проверьте наличие товаров и количество в корзине.");

                CheckoutWindow window = new CheckoutWindow { Owner = this };

                bool? result = window.ShowDialog();

                LoadCart();
                LoadProducts();
                LoadMyOrders();

                if (result == true)
                {
                    MainTabs.SelectedItem = MyOrdersTab;
                    StatusText.Text = "Заказ успешно оформлен.";
                }
            });
        }

        private void Profile_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsCustomer)
                return;

            Run(delegate
            {
                ProfileWindow window = new ProfileWindow(Session.UserID) { Owner = this };

                if (window.ShowDialog() == true)
                {
                    UserText.Text = Session.FullName + " | " + Session.Role;
                    StatusText.Text = "Личные данные сохранены.";
                }
            });
        }

        private void LoadMyOrders()
        {
            if (!Session.IsCustomer)
                return;

            MyOrdersGrid.ItemsSource = Database.Query("SELECT OrderID, OrderDate, StatusName, DeliveryMethod, DeliveryAddress, PaymentMethod, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE UserID = @user ORDER BY OrderDate DESC, OrderID DESC", Database.P("@user", Session.UserID)).DefaultView;
        }

        private void RefreshMyOrders_Click(object sender, RoutedEventArgs e)
        {
            Run(LoadMyOrders);
        }

        private void MyOrderDetails_Click(object sender, RoutedEventArgs e)
        {
            if (Session.IsCustomer)
                Run(delegate { ShowOrderDetails(MyOrdersGrid); });
        }

        private void AdminOrderDetails_Click(object sender, RoutedEventArgs e)
        {
            if (Session.IsAdmin)
                Run(delegate { ShowOrderDetails(AdminOrdersGrid); });
        }

        private void ShowOrderDetails(DataGrid source)
        {
            if (!Session.IsAuthorized)
                return;

            DataRowView selected = source.SelectedItem as DataRowView;

            if (selected == null)
                throw new InvalidOperationException("Выберите заказ.");

            int id = Convert.ToInt32(selected["OrderID"]);

            DataTable order = Database.Query("SELECT OrderID, FullName, OrderDate, StatusName, DeliveryMethod, DeliveryAddress, PaymentMethod, Comment, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE OrderID = @id AND (@admin = 1 OR UserID = @user)", Database.P("@id", id), Database.P("@admin", Session.IsAdmin), Database.P("@user", Session.UserID));

            if (order.Rows.Count != 1)
                throw new InvalidOperationException("Заказ не найден или недоступен.");

            DataTable items = Database.Query("SELECT p.Article, p.ProductName, i.Quantity, i.UnitPrice, i.Quantity * i.UnitPrice AS Total FROM dbo.KURS_Zoo_OrderItems i INNER JOIN dbo.KURS_Zoo_Products p ON p.ProductID = i.ProductID INNER JOIN dbo.KURS_Zoo_Orders o ON o.OrderID = i.OrderID WHERE i.OrderID = @id AND (@admin = 1 OR o.UserID = @user)", Database.P("@id", id), Database.P("@admin", Session.IsAdmin), Database.P("@user", Session.UserID));

            DataRow row = order.Rows[0];

            Window window = new Window { Title = "ЗооМир — Заказ №" + id, Width = 850, Height = 620, MinWidth = 650, MinHeight = 450, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };

            window.SetResourceReference(Window.BackgroundProperty, "PageBackground");
            window.SetResourceReference(Window.ForegroundProperty, "TextColor");

            DockPanel panel = new DockPanel();

            Border header = new Border { Padding = new Thickness(18) };
            header.SetResourceReference(Border.BackgroundProperty, "MainGreen");

            header.Child = new TextBlock { Text = "Заказ №" + id, FontSize = 25, Foreground = System.Windows.Media.Brushes.White };

            DockPanel.SetDock(header, Dock.Top);
            panel.Children.Add(header);

            Border information = new Border { Padding = new Thickness(15), Margin = new Thickness(15, 15, 15, 10) };
            information.SetResourceReference(Border.BackgroundProperty, "LightGreen");

            information.Child = new TextBlock { Text = "Покупатель: " + row["FullName"] + "\nДата: " + Convert.ToDateTime(row["OrderDate"]).ToString("dd.MM.yyyy HH:mm") + "\nСтатус: " + row["StatusName"] + "\nДоставка: " + row["DeliveryMethod"] + "\nАдрес: " + row["DeliveryAddress"] + "\nОплата: " + row["PaymentMethod"] + "\nКомментарий: " + row["Comment"], TextWrapping = TextWrapping.Wrap };

            DockPanel.SetDock(information, Dock.Top);
            panel.Children.Add(information);

            DockPanel footer = new DockPanel { Margin = new Thickness(15) };

            Button closeButton = new Button { Content = "Закрыть", Width = 120 };
            closeButton.Click += delegate { window.Close(); };

            DockPanel.SetDock(closeButton, Dock.Right);
            footer.Children.Add(closeButton);

            TextBlock total = new TextBlock { Text = "Итого: " + Convert.ToDecimal(row["TotalAmount"]).ToString("N2") + " руб.", FontSize = 21, VerticalAlignment = VerticalAlignment.Center };

            total.SetResourceReference(TextBlock.ForegroundProperty, "MainGreen");

            footer.Children.Add(total);

            DockPanel.SetDock(footer, Dock.Bottom);
            panel.Children.Add(footer);

            DataGrid grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, ItemsSource = items.DefaultView, Margin = new Thickness(15, 0, 15, 0) };

            grid.Columns.Add(new DataGridTextColumn { Header = "Артикул", Binding = new Binding("Article"), Width = 100 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Товар", Binding = new Binding("ProductName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            grid.Columns.Add(new DataGridTextColumn { Header = "Количество", Binding = new Binding("Quantity"), Width = 100 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Цена", Binding = new Binding("UnitPrice") { StringFormat = "N2" }, Width = 110 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Сумма", Binding = new Binding("Total") { StringFormat = "N2" }, Width = 120 });

            panel.Children.Add(grid);

            window.Content = panel;
            window.ShowDialog();
        }

        private void AddProduct_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            Run(delegate
            {
                ProductEditWindow window = new ProductEditWindow { Owner = this };

                if (window.ShowDialog() == true)
                {
                    LoadProducts();
                    StatusText.Text = "Товар добавлен.";
                }
            });
        }

        private void EditProduct_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            Product product = AdminGrid.SelectedItem as Product;

            if (product == null)
            {
                StatusText.Text = "Выберите товар.";
                return;
            }

            Run(delegate
            {
                ProductEditWindow window = new ProductEditWindow(product) { Owner = this };

                if (window.ShowDialog() == true)
                {
                    LoadProducts();
                    StatusText.Text = "Данные товара сохранены.";
                }
            });
        }

        private void RefreshProducts_Click(object sender, RoutedEventArgs e)
        {
            Run(delegate
            {
                LoadProducts();

                if (Session.IsCustomer)
                    LoadCart();

                StatusText.Text = "Каталог обновлён.";
            });
        }

        private void Directories_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            Button button = sender as Button;

            if (button == null)
                return;

            string type = Convert.ToString(button.Tag);

            if (type != "Categories" && type != "Manufacturers" && type != "Suppliers")
                return;

            Run(delegate
            {
                DirectoryWindow window = new DirectoryWindow(type) { Owner = this };

                window.ShowDialog();

                LoadProducts();

                StatusText.Text = "Справочники обновлены.";
            });
        }

        private void LoadOrderStatuses()
        {
            if (!Session.IsAdmin)
                return;

            OrderFilterBox.ItemsSource = new[] { "Все статусы" }.Concat(Database.Query("SELECT StatusName FROM dbo.KURS_Zoo_OrderStatuses ORDER BY StatusID").AsEnumerable().Select(row => Convert.ToString(row["StatusName"]))).ToList();

            OrderFilterBox.SelectedIndex = 0;
        }

        private void LoadAdminOrders()
        {
            if (!Session.IsAdmin)
                return;

            string search = OrderSearchBox.Text.Trim();
            string status = OrderFilterBox.SelectedItem as string ?? "Все статусы";

            OrderStatusBox.ItemsSource = null;
            ChangeStatusButton.IsEnabled = false;

            AdminOrdersGrid.ItemsSource = Database.Query("SELECT OrderID, UserID, FullName, OrderDate, StatusName, DeliveryMethod, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE (@status = N'Все статусы' OR StatusName = @status) AND (@search = N'' OR CHARINDEX(@search, FullName) > 0 OR CONVERT(NVARCHAR(20), OrderID) = @search) ORDER BY OrderDate DESC, OrderID DESC", Database.P("@status", status), Database.P("@search", search)).DefaultView;
        }

        private void OrderFilter_Changed(object sender, RoutedEventArgs e)
        {
            if (!initializing && Session.IsAdmin)
                Run(LoadAdminOrders);
        }

        private void RefreshAdminOrders_Click(object sender, RoutedEventArgs e)
        {
            Run(delegate
            {
                LoadAdminOrders();
                InvalidateReport();

                StatusText.Text = "Заказы обновлены.";
            });
        }

        private static bool CanChangeStatus(string oldStatus, string newStatus, string delivery)
        {
            if (oldStatus == "Новый")
                return newStatus == "В обработке" || newStatus == "Отменён";

            if (oldStatus == "В обработке")
                return newStatus == "Отменён" || (delivery == "Курьер" && newStatus == "Передан в доставку") || (delivery == "Самовывоз" && newStatus == "Выполнен");

            if (oldStatus == "Передан в доставку")
                return newStatus == "Выполнен" || newStatus == "Отменён";

            return false;
        }

        private static bool IsOriginalDemoOrder(int orderId, DateTime orderDate)
        {
            return (orderId == 2 && orderDate == new DateTime(2026, 11, 20, 14, 15, 0)) || (orderId == 3 && orderDate == new DateTime(2026, 11, 22, 10, 20, 0)) || (orderId == 4 && orderDate == new DateTime(2026, 11, 24, 11, 0, 0));
        }

        private void AdminOrder_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (initializing || !Session.IsAdmin)
                return;

            OrderStatusBox.ItemsSource = null;
            ChangeStatusButton.IsEnabled = false;

            DataRowView selected = AdminOrdersGrid.SelectedItem as DataRowView;

            if (selected == null)
                return;

            Run(delegate
            {
                int orderId = Convert.ToInt32(selected["OrderID"]);
                DateTime orderDate = Convert.ToDateTime(selected["OrderDate"]);

                string oldStatus = Convert.ToString(selected["StatusName"]);
                string delivery = Convert.ToString(selected["DeliveryMethod"]);

                DataTable statuses = Database.Query("SELECT StatusID, StatusName FROM dbo.KURS_Zoo_OrderStatuses ORDER BY StatusID");

                foreach (DataRow row in statuses.Rows.Cast<DataRow>().ToList())
                {
                    string newStatus = Convert.ToString(row["StatusName"]);

                    if (!CanChangeStatus(oldStatus, newStatus, delivery) || (newStatus == "Отменён" && IsOriginalDemoOrder(orderId, orderDate)))
                        statuses.Rows.Remove(row);
                }

                OrderStatusBox.ItemsSource = statuses.DefaultView;
                OrderStatusBox.SelectedIndex = -1;
                OrderStatusBox.IsEnabled = statuses.Rows.Count > 0;
            });
        }

        private void Status_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (initializing || ChangeStatusButton == null || OrderStatusBox == null || AdminOrdersGrid == null)
                return;

            ChangeStatusButton.IsEnabled = Session.IsAdmin && AdminOrdersGrid.SelectedItem != null && OrderStatusBox.SelectedItem != null;
        }

        private void ChangeOrderStatus_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            DataRowView selected = AdminOrdersGrid.SelectedItem as DataRowView;
            DataRowView newStatus = OrderStatusBox.SelectedItem as DataRowView;

            if (selected == null || newStatus == null)
                return;

            Run(delegate
            {
                UpdateOrderStatus(Convert.ToInt32(selected["OrderID"]), Convert.ToInt32(newStatus["StatusID"]));

                InvalidateReport();
                LoadAdminOrders();
                LoadProducts();

                StatusText.Text = "Статус заказа изменён.";
            });
        }

        private void UpdateOrderStatus(int orderId, int newStatusId)
        {
            if (!Session.IsAdmin)
                throw new InvalidOperationException("Недостаточно прав.");

            using (SqlConnection connection = Database.Connect())
            {
                connection.Open();

                using (SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    string oldStatus;
                    string delivery;
                    DateTime orderDate;

                    using (SqlCommand command = new SqlCommand("SELECT s.StatusName, o.DeliveryMethod, o.OrderDate FROM dbo.KURS_Zoo_Orders o WITH (UPDLOCK, HOLDLOCK) INNER JOIN dbo.KURS_Zoo_OrderStatuses s ON s.StatusID = o.StatusID WHERE o.OrderID = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", orderId);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            if (!reader.Read())
                                throw new InvalidOperationException("Заказ не найден.");

                            oldStatus = Convert.ToString(reader["StatusName"]);
                            delivery = Convert.ToString(reader["DeliveryMethod"]);
                            orderDate = Convert.ToDateTime(reader["OrderDate"]);
                        }
                    }

                    string newStatus;

                    using (SqlCommand command = new SqlCommand("SELECT StatusName FROM dbo.KURS_Zoo_OrderStatuses WHERE StatusID = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", newStatusId);

                        newStatus = Convert.ToString(command.ExecuteScalar());
                    }

                    if (!CanChangeStatus(oldStatus, newStatus, delivery))
                        throw new InvalidOperationException("Недопустимый переход между статусами.");

                    if (newStatus == "Отменён")
                    {
                        if (IsOriginalDemoOrder(orderId, orderDate))
                            throw new InvalidOperationException("Перед отменой исходного демонстрационного заказа необходимо сверить складские остатки.");

                        using (SqlCommand command = new SqlCommand("UPDATE p SET p.StockQuantity = p.StockQuantity + i.Quantity FROM dbo.KURS_Zoo_Products p INNER JOIN dbo.KURS_Zoo_OrderItems i ON i.ProductID = p.ProductID WHERE i.OrderID = @id", connection, transaction))
                        {
                            command.Parameters.AddWithValue("@id", orderId);

                            if (command.ExecuteNonQuery() <= 0)
                                throw new InvalidOperationException("Не удалось восстановить остатки товаров.");
                        }
                    }

                    using (SqlCommand command = new SqlCommand("UPDATE dbo.KURS_Zoo_Orders SET StatusID = @status, CompletedDate = CASE WHEN @name = N'Выполнен' THEN SYSDATETIME() ELSE NULL END WHERE OrderID = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@status", newStatusId);
                        command.Parameters.AddWithValue("@name", newStatus);
                        command.Parameters.AddWithValue("@id", orderId);

                        if (command.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("Не удалось изменить заказ.");
                    }

                    transaction.Commit();
                }
            }
        }

        private void LoadCustomers()
        {
            if (!Session.IsAdmin)
                return;

            string search = CustomerSearchBox.Text.Trim();

            CustomersGrid.ItemsSource = Database.Query("SELECT u.UserID, u.FullName, u.Login, u.Phone, u.Email, u.DeliveryAddress, u.RegistrationDate FROM dbo.KURS_Zoo_Users u INNER JOIN dbo.KURS_Zoo_Roles r ON r.RoleID = u.RoleID WHERE r.RoleName = N'Покупатель' AND (@search = N'' OR CHARINDEX(@search, u.FullName) > 0 OR CHARINDEX(@search, u.Login) > 0 OR CHARINDEX(@search, u.Phone) > 0 OR CHARINDEX(@search, u.Email) > 0) ORDER BY u.FullName", Database.P("@search", search)).DefaultView;
        }

        private void CustomerSearch_Changed(object sender, TextChangedEventArgs e)
        {
            if (!initializing && Session.IsAdmin)
                Run(LoadCustomers);
        }

        private void RefreshCustomers_Click(object sender, RoutedEventArgs e)
        {
            Run(LoadCustomers);
        }

        private void EditCustomer_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            DataRowView selected = CustomersGrid.SelectedItem as DataRowView;

            if (selected == null)
            {
                StatusText.Text = "Выберите покупателя.";
                return;
            }

            Run(delegate
            {
                ProfileWindow window = new ProfileWindow(Convert.ToInt32(selected["UserID"])) { Owner = this };

                if (window.ShowDialog() == true)
                {
                    InvalidateReport();
                    LoadCustomers();
                    LoadAdminOrders();

                    StatusText.Text = "Данные покупателя обновлены.";
                }
            });
        }

        private void ReportDate_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!initializing && Session.IsAdmin)
                InvalidateReport();
        }

        private void InvalidateReport()
        {
            report = null;

            if (ReportGrid == null || ExportButton == null || ReportCountText == null || ReportRevenueText == null)
                return;

            ReportGrid.ItemsSource = null;
            ExportButton.IsEnabled = false;

            ReportCountText.Text = "Выполнено заказов: —";
            ReportRevenueText.Text = "Сформируйте отчёт за выбранный период.";
        }

        private void GenerateReport_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            InvalidateReport();

            Run(delegate
            {
                if (!ReportFromPicker.SelectedDate.HasValue || !ReportToPicker.SelectedDate.HasValue)
                    throw new InvalidOperationException("Укажите период отчёта.");

                DateTime from = ReportFromPicker.SelectedDate.Value.Date;
                DateTime to = ReportToPicker.SelectedDate.Value.Date;

                if (from > to || to == DateTime.MaxValue.Date)
                    throw new InvalidOperationException("Укажите корректный период.");

                report = Database.Query("SELECT OrderID, FullName, CompletedDate, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE StatusName = N'Выполнен' AND CompletedDate >= @from AND CompletedDate < @to ORDER BY CompletedDate, OrderID", Database.P("@from", from), Database.P("@to", to.AddDays(1)));

                ReportGrid.ItemsSource = report.DefaultView;

                decimal revenue = report.AsEnumerable().Sum(row => Convert.ToDecimal(row["TotalAmount"]));

                ReportCountText.Text = "Выполнено заказов: " + report.Rows.Count;
                ReportRevenueText.Text = "Выручка: " + revenue.ToString("N2") + " руб.";

                ExportButton.IsEnabled = report.Rows.Count > 0;

                StatusText.Text = "Отчёт сформирован за период " + from.ToString("dd.MM.yyyy") + " — " + to.ToString("dd.MM.yyyy") + ".";
            });
        }

        private static string CsvValue(string value)
        {
            value = value ?? "";

            string trimmed = value.TrimStart();

            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))
                value = "'" + value;

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private void ExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin || report == null || report.Rows.Count == 0)
                return;

            Run(delegate
            {
                SaveFileDialog dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "Отчёт о продажах.csv", DefaultExt = ".csv", AddExtension = true };

                if (dialog.ShowDialog() != true)
                    return;

                StringBuilder csv = new StringBuilder();

                csv.AppendLine("Номер заказа;Покупатель;Дата завершения;Сумма");

                foreach (DataRow row in report.Rows)
                    csv.AppendLine(row["OrderID"] + ";" + CsvValue(Convert.ToString(row["FullName"])) + ";" + Convert.ToDateTime(row["CompletedDate"]).ToString("dd.MM.yyyy HH:mm") + ";" + Convert.ToDecimal(row["TotalAmount"]).ToString("0.00", CultureInfo.GetCultureInfo("ru-RU")));

                File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));

                StatusText.Text = "Отчёт сохранён.";
            });
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            ReturnToLogin();
        }

        private void ReturnToLogin()
        {
            Session.Clear();

            MainWindow window = new MainWindow();

            Application.Current.MainWindow = window;

            window.Show();

            Close();
        }
    }
}