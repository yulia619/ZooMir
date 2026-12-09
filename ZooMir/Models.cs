using System;

namespace ZooMir
{
    public class Product
    {
        public int ProductID { get; set; }
        public int CategoryID { get; set; }
        public int ManufacturerID { get; set; }
        public int SupplierID { get; set; }
        public string Article { get; set; }
        public string ProductName { get; set; }
        public string CategoryName { get; set; }
        public string ManufacturerName { get; set; }
        public string SupplierName { get; set; }
        public string Description { get; set; }
        public string AnimalType { get; set; }
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public string ImagePath { get; set; }
        public bool IsActive { get; set; }

        public string PriceText
        {
            get { return Price.ToString("N2") + " руб."; }
        }

        public string StockText
        {
            get { return StockQuantity > 0 ? "В наличии: " + StockQuantity + " шт." : "Нет в наличии"; }
        }

        public string ActiveText
        {
            get { return IsActive ? "Доступен для продажи" : "Снят с продажи"; }
        }

        public bool Available
        {
            get { return IsActive && StockQuantity > 0; }
        }
    }

    public class CartItem
    {
        public int CartID { get; set; }
        public int ProductID { get; set; }
        public int UserID { get; set; }
        public string Article { get; set; }
        public string ProductName { get; set; }
        public string ImagePath { get; set; }
        public int Quantity { get; set; }
        public int StockQuantity { get; set; }
        public decimal Price { get; set; }
        public bool IsActive { get; set; }

        public decimal Total
        {
            get { return Quantity * Price; }
        }

        public decimal TotalAmount
        {
            get { return Total; }
        }

        public string PriceText
        {
            get { return Price.ToString("N2") + " руб."; }
        }

        public string TotalText
        {
            get { return Total.ToString("N2") + " руб."; }
        }
    }

    public class DirectoryItem
    {
        public int ID { get; set; }
        public string Name { get; set; }

        public override string ToString()
        {
            return Name;
        }
    }

    public class Order
    {
        public int OrderID { get; set; }
        public int UserID { get; set; }
        public int StatusID { get; set; }
        public string OrderNumber { get; set; }
        public string FullName { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public string StatusName { get; set; }
        public string DeliveryMethod { get; set; }
        public string DeliveryAddress { get; set; }
        public string PaymentMethod { get; set; }
        public string Comment { get; set; }
        public decimal TotalAmount { get; set; }

        public string TotalText
        {
            get { return TotalAmount.ToString("N2") + " руб."; }
        }
    }

    public class OrderItem
    {
        public int OrderItemID { get; set; }
        public int ProductID { get; set; }
        public string Article { get; set; }
        public string ProductName { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }

        public decimal Total
        {
            get { return Quantity * UnitPrice; }
        }

        public decimal TotalAmount
        {
            get { return Total; }
        }
    }

    public class Customer
    {
        public int UserID { get; set; }
        public string FullName { get; set; }
        public string Login { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string DeliveryAddress { get; set; }
        public DateTime RegistrationDate { get; set; }
        public int OrdersCount { get; set; }
    }
}