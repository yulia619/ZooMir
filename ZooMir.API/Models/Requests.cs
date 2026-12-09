using System.ComponentModel.DataAnnotations;

namespace ZooMir.API.Models;

public sealed class RegisterRequest
{
    [Required, StringLength(150, MinimumLength = 3)]
    public string FullName { get; set; } = "";

    [Required, StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[\p{L}\p{N}_.-]+$")]
    public string Login { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = "";

    [Required, StringLength(20)]
    [RegularExpression(@"^\+?[0-9 ()-]{10,20}$")]
    public string Phone { get; set; } = "";

    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";

    [Required, StringLength(250)]
    public string DeliveryAddress { get; set; } = "";
}

public sealed class LoginRequest
{
    [Required, StringLength(50)]
    public string Login { get; set; } = "";

    [Required, StringLength(100)]
    public string Password { get; set; } = "";
}

public sealed class ProductRequest
{
    [Range(1, int.MaxValue)]
    public int CategoryID { get; set; }

    [Range(1, int.MaxValue)]
    public int ManufacturerID { get; set; }

    [Range(1, int.MaxValue)]
    public int SupplierID { get; set; }

    [Required, StringLength(30)]
    public string Article { get; set; } = "";

    [Required, StringLength(200)]
    public string ProductName { get; set; } = "";

    [StringLength(500)]
    public string? Description { get; set; }

    [Required, StringLength(50)]
    public string AnimalType { get; set; } = "";

    [Range(typeof(decimal), "0.01", "99999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    [StringLength(255)]
    public string? ImagePath { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class CartRequest
{
    [Range(1, int.MaxValue)]
    public int ProductID { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public sealed class QuantityRequest
{
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public sealed class OrderRequest
{
    [Required, RegularExpression("^(Курьер|Самовывоз)$")]
    public string DeliveryMethod { get; set; } = "";

    [StringLength(250)]
    public string? DeliveryAddress { get; set; }

    [Required, RegularExpression("^(Картой при получении|Наличными при получении)$")]
    public string PaymentMethod { get; set; } = "";

    [StringLength(250)]
    public string? Comment { get; set; }
}

public sealed class StatusRequest
{
    [Range(1, int.MaxValue)]
    public int StatusID { get; set; }
}

public sealed class ProfileRequest
{
    [Required, StringLength(150, MinimumLength = 3)]
    public string FullName { get; set; } = "";

    [Required, StringLength(20)]
    [RegularExpression(@"^\+?[0-9 ()-]{10,20}$")]
    public string Phone { get; set; } = "";

    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";

    [Required, StringLength(250)]
    public string DeliveryAddress { get; set; } = "";
}

public sealed record UserAccount(int UserID, string FullName, string Login, string RoleName, string PasswordHash);