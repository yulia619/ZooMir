using Microsoft.Win32;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Windows;

namespace ZooMir
{
    public partial class ProductEditWindow : Window
    {
        private readonly int productId;
        private readonly DataRow original;
        private string selectedImageFile;

        public ProductEditWindow() : this(null)
        {
        }

        public ProductEditWindow(Product product)
        {
            InitializeComponent();

            if (!Session.IsAuthorized || !Session.IsAdmin)
                throw new InvalidOperationException("Недостаточно прав.");

            LoadDirectories();

            if (product == null)
            {
                StockBox.Text = "0";
                ActiveBox.IsChecked = true;
                return;
            }

            productId = product.ProductID;

            DataTable table = Database.Query("SELECT ProductID, Article, ProductName, CategoryID, ManufacturerID, SupplierID, AnimalType, Description, Price, StockQuantity, ImagePath, IsActive FROM dbo.KURS_Zoo_Products WHERE ProductID = @id", Database.P("@id", productId));

            if (table.Rows.Count != 1)
                throw new InvalidOperationException("Товар не найден.");

            original = table.Rows[0];

            WindowTitle.Text = "Редактирование товара";
            ArticleBox.Text = Convert.ToString(original["Article"]);
            ProductNameBox.Text = Convert.ToString(original["ProductName"]);
            CategoryBox.SelectedValue = Convert.ToInt32(original["CategoryID"]);
            ManufacturerBox.SelectedValue = Convert.ToInt32(original["ManufacturerID"]);
            SupplierBox.SelectedValue = Convert.ToInt32(original["SupplierID"]);
            AnimalTypeBox.Text = Convert.ToString(original["AnimalType"]);
            DescriptionBox.Text = Convert.ToString(original["Description"]);
            PriceBox.Text = Convert.ToDecimal(original["Price"]).ToString("0.00", CultureInfo.InvariantCulture);
            StockBox.Text = Convert.ToString(original["StockQuantity"]);
            ImagePathBox.Text = Convert.ToString(original["ImagePath"]);
            ActiveBox.IsChecked = Convert.ToBoolean(original["IsActive"]);

            try
            {
                PreviewImage.Source = ImageStorage.LoadBitmap(ImageStorage.Resolve(ImagePathBox.Text));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                MessageText.Text = "Фотография товара недоступна.";
            }
        }

        private void LoadDirectories()
        {
            CategoryBox.ItemsSource = Database.Query("SELECT CategoryID AS ID, CategoryName AS Name FROM dbo.KURS_Zoo_Categories ORDER BY CategoryName").DefaultView;
            ManufacturerBox.ItemsSource = Database.Query("SELECT ManufacturerID AS ID, ManufacturerName AS Name FROM dbo.KURS_Zoo_Manufacturers ORDER BY ManufacturerName").DefaultView;
            SupplierBox.ItemsSource = Database.Query("SELECT SupplierID AS ID, SupplierName AS Name FROM dbo.KURS_Zoo_Suppliers ORDER BY SupplierName").DefaultView;

            CategoryBox.SelectedIndex = 0;
            ManufacturerBox.SelectedIndex = 0;
            SupplierBox.SelectedIndex = 0;
        }

        private string GetImagesDirectory()
        {
            DirectoryInfo directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);

            for (int i = 0; i < 5 && directory != null; i++)
            {
                string imagesPath = Path.Combine(directory.FullName, "Images");

                if (Directory.Exists(imagesPath))
                    return imagesPath;

                directory = directory.Parent;
            }

            string picturesPath = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

            if (Directory.Exists(picturesPath))
                return picturesPath;

            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private void SelectImage_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdmin)
                return;

            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Выберите фотографию товара",
                Filter = "Изображения (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",
                Multiselect = false,
                CheckFileExists = true,
                CheckPathExists = true,
                InitialDirectory = GetImagesDirectory(),
                RestoreDirectory = true
            };

            if (dialog.ShowDialog(this) != true)
                return;

            try
            {
                FileInfo file = new FileInfo(dialog.FileName);

                if (file.Length <= 0 || file.Length > 10 * 1024 * 1024)
                    throw new InvalidOperationException("Размер изображения должен быть не более 10 МБ.");

                var image = ImageStorage.LoadBitmap(dialog.FileName);

                if (image == null)
                    throw new InvalidOperationException("Не удалось открыть изображение.");

                string relativePath = ImageStorage.CreateRelativePath(dialog.FileName);

                PreviewImage.Source = image;
                selectedImageFile = dialog.FileName;
                ImagePathBox.Text = relativePath;
                MessageText.Text = "";
            }
            catch (Exception ex)
            {
                MessageText.Text = "Не удалось открыть изображение.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAuthorized || !Session.IsAdmin)
                return;

            MessageText.Text = "";

            string article = ArticleBox.Text.Trim();
            string name = ProductNameBox.Text.Trim();
            string animal = AnimalTypeBox.Text.Trim();
            string description = DescriptionBox.Text.Trim();
            string imagePath = ImagePathBox.Text.Trim();

            if (article.Length == 0 || name.Length == 0 || animal.Length == 0)
            {
                MessageText.Text = "Заполните обязательные поля.";
                return;
            }

            if (article.Length > 30 || name.Length > 200 || animal.Length > 50 || description.Length > 500 || imagePath.Length > 255)
            {
                MessageText.Text = "Превышена допустимая длина поля.";
                return;
            }

            if (CategoryBox.SelectedValue == null || ManufacturerBox.SelectedValue == null || SupplierBox.SelectedValue == null)
            {
                MessageText.Text = "Выберите категорию, производителя и поставщика.";
                return;
            }

            decimal price;
            int stock;

            if (!decimal.TryParse(PriceBox.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price) || price <= 0 || price > 99999999.99m || decimal.Round(price, 2) != price)
            {
                MessageText.Text = "Введите корректную цену с точностью до двух знаков.";
                return;
            }

            if (!int.TryParse(StockBox.Text.Trim(), out stock) || stock < 0)
            {
                MessageText.Text = "Введите неотрицательное целое количество.";
                return;
            }

            if (original == null && string.IsNullOrWhiteSpace(selectedImageFile))
            {
                MessageText.Text = "Выберите фотографию товара.";
                return;
            }

            int category = Convert.ToInt32(CategoryBox.SelectedValue);
            int manufacturer = Convert.ToInt32(ManufacturerBox.SelectedValue);
            int supplier = Convert.ToInt32(SupplierBox.SelectedValue);

            string copiedFile = null;
            bool writeStarted = false;
            bool saved = false;

            try
            {
                int duplicate = Convert.ToInt32(Database.Scalar("SELECT COUNT(*) FROM dbo.KURS_Zoo_Products WHERE Article = @article AND ProductID <> @id", Database.P("@article", article), Database.P("@id", productId)));

                if (duplicate > 0)
                {
                    MessageText.Text = "Товар с таким артикулом уже существует.";
                    return;
                }

                if (!string.IsNullOrWhiteSpace(selectedImageFile))
                    copiedFile = ImageStorage.Save(selectedImageFile, imagePath);

                SqlParameter priceParameter = new SqlParameter("@price", SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = price };

                int affected;

                writeStarted = true;

                if (original == null)
                {
                    affected = Database.Execute("INSERT INTO dbo.KURS_Zoo_Products (Article, ProductName, CategoryID, ManufacturerID, SupplierID, AnimalType, Description, Price, StockQuantity, ImagePath, IsActive) VALUES (@article, @name, @category, @manufacturer, @supplier, @animal, @description, @price, @stock, @image, @active)", Database.P("@article", article), Database.P("@name", name), Database.P("@category", category), Database.P("@manufacturer", manufacturer), Database.P("@supplier", supplier), Database.P("@animal", animal), Database.P("@description", description), priceParameter, Database.P("@stock", stock), Database.P("@image", imagePath), Database.P("@active", ActiveBox.IsChecked == true));
                }
                else
                {
                    affected = Database.Execute("UPDATE dbo.KURS_Zoo_Products SET Article = @article, ProductName = @name, CategoryID = @category, ManufacturerID = @manufacturer, SupplierID = @supplier, AnimalType = @animal, Description = @description, Price = @price, StockQuantity = @stock, ImagePath = @image, IsActive = @active WHERE ProductID = @id AND Article = @oldArticle AND ProductName = @oldName AND CategoryID = @oldCategory AND ManufacturerID = @oldManufacturer AND SupplierID = @oldSupplier AND AnimalType = @oldAnimal AND ISNULL(Description, N'') = @oldDescription AND Price = @oldPrice AND StockQuantity = @oldStock AND ISNULL(ImagePath, N'') = @oldImage AND IsActive = @oldActive", Database.P("@article", article), Database.P("@name", name), Database.P("@category", category), Database.P("@manufacturer", manufacturer), Database.P("@supplier", supplier), Database.P("@animal", animal), Database.P("@description", description), priceParameter, Database.P("@stock", stock), Database.P("@image", imagePath), Database.P("@active", ActiveBox.IsChecked == true), Database.P("@id", productId), Database.P("@oldArticle", original["Article"]), Database.P("@oldName", original["ProductName"]), Database.P("@oldCategory", original["CategoryID"]), Database.P("@oldManufacturer", original["ManufacturerID"]), Database.P("@oldSupplier", original["SupplierID"]), Database.P("@oldAnimal", original["AnimalType"]), Database.P("@oldDescription", Convert.ToString(original["Description"])), Database.P("@oldPrice", original["Price"]), Database.P("@oldStock", original["StockQuantity"]), Database.P("@oldImage", Convert.ToString(original["ImagePath"])), Database.P("@oldActive", original["IsActive"]));
                }

                if (affected != 1)
                {
                    writeStarted = false;
                    throw new InvalidOperationException("Данные товара изменились. Откройте карточку повторно.");
                }

                saved = true;
                DialogResult = true;
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2601 || ex.Number == 2627)
                {
                    writeStarted = false;
                    MessageText.Text = "Товар с таким артикулом уже существует.";
                }
                else
                {
                    MessageText.Text = "Не удалось подтвердить сохранение. Проверьте каталог.";
                }

                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (Exception ex)
            {
                MessageText.Text = ex is InvalidOperationException ? ex.Message : "Не удалось сохранить товар.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            finally
            {
                if (!saved && !writeStarted && copiedFile != null)
                {
                    try
                    {
                        ImageStorage.DeleteCreatedFile(copiedFile);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}