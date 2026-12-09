using System.Windows;

namespace ZooMir
{
    public partial class ProductWindow : Window
    {
        private readonly Product product;
        public int Quantity { get; private set; }

        public ProductWindow(Product selectedProduct)
        {
            InitializeComponent();

            product = selectedProduct;
            DataContext = product;
            Quantity = 1;

            QuantityPanel.Visibility = Session.IsCustomer ? Visibility.Visible : Visibility.Collapsed;
            AddButton.Visibility = Session.IsCustomer ? Visibility.Visible : Visibility.Collapsed;
            AddButton.IsEnabled = Session.IsCustomer && product.IsActive && product.StockQuantity > 0;
            QuantityPanel.IsEnabled = AddButton.IsEnabled;
        }

        private void Minus_Click(object sender, RoutedEventArgs e)
        {
            if (Quantity > 1)
                Quantity--;

            QuantityBox.Text = Quantity.ToString();
        }

        private void Plus_Click(object sender, RoutedEventArgs e)
        {
            if (Quantity < product.StockQuantity)
                Quantity++;

            QuantityBox.Text = Quantity.ToString();
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (Session.IsCustomer && product.IsActive && Quantity > 0 && Quantity <= product.StockQuantity)
                DialogResult = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}