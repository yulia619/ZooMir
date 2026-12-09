using Microsoft.Data.SqlClient;
using System.Data;
using ZooMir.API.Models;
using ZooMir.API.Services;

namespace ZooMir.API.Data;

public sealed class ApiException : Exception
{
    public int StatusCode { get; }

    public ApiException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

public sealed class ZooRepository
{
    private readonly string connectionString;

    public ZooRepository(IConfiguration configuration)
    {
        connectionString = configuration.GetConnectionString("ZooMirConnection") ?? throw new InvalidOperationException("Connection string is missing.");
    }

    private SqlConnection Connect()
    {
        SqlConnection connection = new(connectionString);
        connection.Open();
        return connection;
    }

    private static SqlParameter P(string name, object? value)
    {
        return new SqlParameter(name, value ?? DBNull.Value);
    }

    private static SqlCommand Command(SqlConnection connection, SqlTransaction? transaction, string sql, params SqlParameter[] parameters)
    {
        SqlCommand command = new(sql, connection, transaction);
        command.Parameters.AddRange(parameters);
        return command;
    }

    private static List<Dictionary<string, object?>> Read(SqlConnection connection, SqlTransaction? transaction, string sql, params SqlParameter[] parameters)
    {
        using SqlCommand command = Command(connection, transaction, sql, parameters);
        using SqlDataReader reader = command.ExecuteReader();

        List<Dictionary<string, object?>> rows = new();

        while (reader.Read())
        {
            Dictionary<string, object?> row = new();

            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);

            rows.Add(row);
        }

        return rows;
    }

    private List<Dictionary<string, object?>> Query(string sql, params SqlParameter[] parameters)
    {
        using SqlConnection connection = Connect();
        return Read(connection, null, sql, parameters);
    }

    private static object? Scalar(SqlConnection connection, SqlTransaction? transaction, string sql, params SqlParameter[] parameters)
    {
        using SqlCommand command = Command(connection, transaction, sql, parameters);
        object? value = command.ExecuteScalar();
        return value == DBNull.Value ? null : value;
    }

    private static int Execute(SqlConnection connection, SqlTransaction? transaction, string sql, params SqlParameter[] parameters)
    {
        using SqlCommand command = Command(connection, transaction, sql, parameters);
        return command.ExecuteNonQuery();
    }

    private int Execute(string sql, params SqlParameter[] parameters)
    {
        using SqlConnection connection = Connect();
        return Execute(connection, null, sql, parameters);
    }

    private T Transaction<T>(Func<SqlConnection, SqlTransaction, T> action)
    {
        using SqlConnection connection = Connect();
        using SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable);

        try
        {
            T result = action(connection, transaction);
            transaction.Commit();
            return result;
        }
        catch
        {
            try
            {
                transaction.Rollback();
            }
            catch
            {
            }

            throw;
        }
    }

    private static int Int(Dictionary<string, object?> row, string name)
    {
        return Convert.ToInt32(row[name]);
    }

    private static decimal Money(Dictionary<string, object?> row, string name)
    {
        return Convert.ToDecimal(row[name]);
    }

    private static string Text(Dictionary<string, object?> row, string name)
    {
        return Convert.ToString(row[name]) ?? "";
    }

    private static Dictionary<string, object?> RequireRow(List<Dictionary<string, object?>> rows, string message)
    {
        return rows.FirstOrDefault() ?? throw new ApiException(404, message);
    }

    public UserAccount? FindUser(string login)
    {
        var row = Query("SELECT u.UserID, u.FullName, u.Login, u.PasswordHash, r.RoleName FROM dbo.KURS_Zoo_Users u INNER JOIN dbo.KURS_Zoo_Roles r ON r.RoleID = u.RoleID WHERE u.Login = @login", P("@login", login.Trim())).FirstOrDefault();

        if (row == null)
            return null;

        return new UserAccount(Int(row, "UserID"), Text(row, "FullName"), Text(row, "Login"), Text(row, "RoleName"), Text(row, "PasswordHash"));
    }

    public string? GetUserRole(int userId)
    {
        var row = Query("SELECT r.RoleName FROM dbo.KURS_Zoo_Users u INNER JOIN dbo.KURS_Zoo_Roles r ON r.RoleID = u.RoleID WHERE u.UserID = @id", P("@id", userId)).FirstOrDefault();

        return row == null ? null : Text(row, "RoleName");
    }

    private static void ValidateProfile(string fullName, string phone)
    {
        if (fullName.Trim().Length < 3 || fullName.Any(char.IsDigit) || !fullName.Any(char.IsLetter))
            throw new ApiException(400, "Введите корректное ФИО.");

        int digits = phone.Count(c => c >= '0' && c <= '9');

        if (digits < 10 || digits > 15)
            throw new ApiException(400, "Введите корректный телефон.");
    }

    public int Register(RegisterRequest request)
    {
        ValidateProfile(request.FullName, request.Phone);

        string hash = PasswordService.Hash(request.Password);

        return Transaction((connection, transaction) =>
        {
            int duplicate = Convert.ToInt32(Scalar(connection, transaction, "SELECT COUNT(*) FROM dbo.KURS_Zoo_Users WITH (UPDLOCK, HOLDLOCK) WHERE Login = @login OR Email = @email", P("@login", request.Login.Trim()), P("@email", request.Email.Trim())));

            if (duplicate > 0)
                throw new ApiException(409, "Логин или электронная почта уже используются.");

            object? role = Scalar(connection, transaction, "SELECT RoleID FROM dbo.KURS_Zoo_Roles WHERE RoleName = N'Покупатель'");

            if (role == null)
                throw new ApiException(500, "Роль покупателя не настроена.");

            return Convert.ToInt32(Scalar(connection, transaction, "INSERT INTO dbo.KURS_Zoo_Users (RoleID, FullName, Login, PasswordHash, Phone, Email, DeliveryAddress) OUTPUT INSERTED.UserID VALUES (@role, @name, @login, @hash, @phone, @email, @address)", P("@role", role), P("@name", request.FullName.Trim()), P("@login", request.Login.Trim()), P("@hash", hash), P("@phone", request.Phone.Trim()), P("@email", request.Email.Trim()), P("@address", request.DeliveryAddress.Trim())));
        });
    }

    public object GetProfile(int userId)
    {
        return RequireRow(Query("SELECT u.UserID, u.FullName, u.Login, u.Phone, u.Email, u.DeliveryAddress, u.RegistrationDate, r.RoleName FROM dbo.KURS_Zoo_Users u INNER JOIN dbo.KURS_Zoo_Roles r ON r.RoleID = u.RoleID WHERE u.UserID = @id", P("@id", userId)), "Пользователь не найден.");
    }

    public void UpdateProfile(int userId, ProfileRequest request)
    {
        ValidateProfile(request.FullName, request.Phone);

        int affected = Execute("UPDATE dbo.KURS_Zoo_Users SET FullName = @name, Phone = @phone, Email = @email, DeliveryAddress = @address WHERE UserID = @id", P("@name", request.FullName.Trim()), P("@phone", request.Phone.Trim()), P("@email", request.Email.Trim()), P("@address", request.DeliveryAddress.Trim()), P("@id", userId));

        if (affected != 1)
            throw new ApiException(404, "Пользователь не найден.");
    }

    public object GetProducts(string? search, int? categoryId, int? manufacturerId, decimal? minPrice, decimal? maxPrice, string? sort, bool admin)
    {
        if (minPrice < 0 || maxPrice < 0 || minPrice.HasValue && maxPrice.HasValue && minPrice.Value > maxPrice.Value)
            throw new ApiException(400, "Некорректный диапазон цен.");

        if (categoryId <= 0 || manufacturerId <= 0)
            throw new ApiException(400, "Некорректный идентификатор справочника.");

        string order = sort switch
        {
            "price_asc" => "Price ASC, ProductID ASC",
            "price_desc" => "Price DESC, ProductID ASC",
            null or "" or "name" => "ProductName ASC, ProductID ASC",
            _ => throw new ApiException(400, "Некорректная сортировка.")
        };

        string sql = "SELECT ProductID, Article, ProductName, CategoryID, CategoryName, ManufacturerID, ManufacturerName, SupplierID, SupplierName, AnimalType, Description, Price, StockQuantity, ImagePath, IsActive FROM dbo.KURS_Zoo_ViewProducts WHERE (@admin = 1 OR IsActive = 1) AND (@search = N'' OR CHARINDEX(@search, ProductName) > 0 OR CHARINDEX(@search, Article) > 0) AND (@category IS NULL OR CategoryID = @category) AND (@manufacturer IS NULL OR ManufacturerID = @manufacturer) AND (@min IS NULL OR Price >= @min) AND (@max IS NULL OR Price <= @max) ORDER BY " + order;

        return Query(sql, P("@admin", admin), P("@search", search?.Trim() ?? ""), P("@category", categoryId), P("@manufacturer", manufacturerId), P("@min", minPrice), P("@max", maxPrice));
    }

    public object GetProduct(int id, bool admin)
    {
        return RequireRow(Query("SELECT ProductID, Article, ProductName, CategoryID, CategoryName, ManufacturerID, ManufacturerName, SupplierID, SupplierName, AnimalType, Description, Price, StockQuantity, ImagePath, IsActive FROM dbo.KURS_Zoo_ViewProducts WHERE ProductID = @id AND (@admin = 1 OR IsActive = 1)", P("@id", id), P("@admin", admin)), "Товар не найден.");
    }

    public object GetDirectories()
    {
        return new
        {
            categories = Query("SELECT CategoryID, CategoryName FROM dbo.KURS_Zoo_Categories ORDER BY CategoryName"),
            manufacturers = Query("SELECT ManufacturerID, ManufacturerName FROM dbo.KURS_Zoo_Manufacturers ORDER BY ManufacturerName"),
            suppliers = Query("SELECT SupplierID, SupplierName FROM dbo.KURS_Zoo_Suppliers ORDER BY SupplierName")
        };
    }

    private static SqlParameter[] ProductParameters(ProductRequest request)
    {
        if (decimal.Round(request.Price, 2) != request.Price)
            throw new ApiException(400, "Цена должна содержать не более двух знаков после запятой.");

        string? path = request.ImagePath?.Trim().Replace('\\', '/');

        if (!string.IsNullOrEmpty(path) && !System.Text.RegularExpressions.Regex.IsMatch(path, @"^Images/[a-zA-Z0-9_.-]+\.(jpg|jpeg|png)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new ApiException(400, "Укажите путь к фотографии в папке Images.");

        SqlParameter price = new("@price", SqlDbType.Decimal)
        {
            Precision = 10,
            Scale = 2,
            Value = request.Price
        };

        return new[]
        {
            P("@category", request.CategoryID),
            P("@manufacturer", request.ManufacturerID),
            P("@supplier", request.SupplierID),
            P("@article", request.Article.Trim()),
            P("@name", request.ProductName.Trim()),
            P("@description", request.Description?.Trim()),
            P("@animal", request.AnimalType.Trim()),
            price,
            P("@stock", request.StockQuantity),
            P("@image", string.IsNullOrEmpty(path) ? null : path),
            P("@active", request.IsActive)
        };
    }

    public int CreateProduct(ProductRequest request)
    {
        using SqlConnection connection = Connect();

        return Convert.ToInt32(Scalar(connection, null, "INSERT INTO dbo.KURS_Zoo_Products (CategoryID, ManufacturerID, SupplierID, Article, ProductName, Description, AnimalType, Price, StockQuantity, ImagePath, IsActive) OUTPUT INSERTED.ProductID VALUES (@category, @manufacturer, @supplier, @article, @name, @description, @animal, @price, @stock, @image, @active)", ProductParameters(request)));
    }

    public void UpdateProduct(int id, ProductRequest request)
    {
        SqlParameter[] parameters = ProductParameters(request).Append(P("@id", id)).ToArray();

        int affected = Execute("UPDATE dbo.KURS_Zoo_Products SET CategoryID = @category, ManufacturerID = @manufacturer, SupplierID = @supplier, Article = @article, ProductName = @name, Description = @description, AnimalType = @animal, Price = @price, StockQuantity = @stock, ImagePath = @image, IsActive = @active WHERE ProductID = @id", parameters);

        if (affected != 1)
            throw new ApiException(404, "Товар не найден.");
    }

    public void DeactivateProduct(int id)
    {
        int affected = Execute("UPDATE dbo.KURS_Zoo_Products SET IsActive = 0 WHERE ProductID = @id", P("@id", id));

        if (affected != 1)
            throw new ApiException(404, "Товар не найден.");
    }

    public object GetCart(int userId)
    {
        var items = Query("SELECT CartID, ProductID, ProductName, Price, Quantity, StockQuantity, IsActive, ImagePath, TotalAmount FROM dbo.KURS_Zoo_ViewCart WHERE UserID = @user ORDER BY ProductName", P("@user", userId));

        return new
        {
            items,
            quantity = items.Sum(row => (long)Int(row, "Quantity")),
            totalAmount = items.Sum(row => Money(row, "TotalAmount")),
            canCheckout = items.Count > 0 && items.All(row => Convert.ToBoolean(row["IsActive"]) && Int(row, "Quantity") > 0 && Int(row, "Quantity") <= Int(row, "StockQuantity"))
        };
    }

    public void ChangeCart(int userId, int productId, int quantity, bool add)
    {
        if (quantity <= 0)
            throw new ApiException(400, "Количество должно быть больше нуля.");

        Transaction((connection, transaction) =>
        {
            object? current = Scalar(connection, transaction, "SELECT Quantity FROM dbo.KURS_Zoo_Cart WITH (UPDLOCK, HOLDLOCK) WHERE UserID = @user AND ProductID = @product", P("@user", userId), P("@product", productId));

            if (!add && current == null)
                throw new ApiException(404, "Товар отсутствует в корзине.");

            long target = add ? (long)Convert.ToInt32(current) + quantity : quantity;

            var product = RequireRow(Read(connection, transaction, "SELECT StockQuantity, IsActive FROM dbo.KURS_Zoo_Products WITH (UPDLOCK, HOLDLOCK) WHERE ProductID = @id", P("@id", productId)), "Товар не найден.");

            if (!Convert.ToBoolean(product["IsActive"]))
                throw new ApiException(409, "Товар снят с продажи.");

            if (target > Int(product, "StockQuantity"))
                throw new ApiException(409, "Недостаточно товара на складе.");

            string sql = current == null ? "INSERT INTO dbo.KURS_Zoo_Cart (UserID, ProductID, Quantity) VALUES (@user, @product, @quantity)" : "UPDATE dbo.KURS_Zoo_Cart SET Quantity = @quantity WHERE UserID = @user AND ProductID = @product";

            Execute(connection, transaction, sql, P("@user", userId), P("@product", productId), P("@quantity", (int)target));

            return true;
        });
    }

    public void RemoveCartItem(int userId, int productId)
    {
        int affected = Execute("DELETE FROM dbo.KURS_Zoo_Cart WHERE UserID = @user AND ProductID = @product", P("@user", userId), P("@product", productId));

        if (affected == 0)
            throw new ApiException(404, "Товар отсутствует в корзине.");
    }

    public void ClearCart(int userId)
    {
        Execute("DELETE FROM dbo.KURS_Zoo_Cart WHERE UserID = @user", P("@user", userId));
    }

    public int CreateOrder(int userId, OrderRequest request)
    {
        string address = request.DeliveryMethod == "Самовывоз" ? "Пункт выдачи магазина" : request.DeliveryAddress?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(address))
            throw new ApiException(400, "Укажите адрес доставки.");

        return Transaction((connection, transaction) =>
        {
            var items = Read(connection, transaction, "SELECT c.ProductID, c.Quantity, p.Price, p.StockQuantity, p.IsActive FROM dbo.KURS_Zoo_Cart c WITH (UPDLOCK, HOLDLOCK) INNER JOIN dbo.KURS_Zoo_Products p WITH (UPDLOCK, HOLDLOCK) ON p.ProductID = c.ProductID WHERE c.UserID = @user ORDER BY c.ProductID", P("@user", userId));

            if (items.Count == 0)
                throw new ApiException(409, "Корзина пуста.");

            foreach (var item in items)
            {
                if (!Convert.ToBoolean(item["IsActive"]))
                    throw new ApiException(409, "Один из товаров снят с продажи.");

                if (Int(item, "Quantity") <= 0 || Int(item, "Quantity") > Int(item, "StockQuantity"))
                    throw new ApiException(409, "Недостаточно товара на складе.");

                if (Money(item, "Price") <= 0)
                    throw new ApiException(409, "Некорректная цена товара.");
            }

            object? status = Scalar(connection, transaction, "SELECT StatusID FROM dbo.KURS_Zoo_OrderStatuses WHERE StatusName = N'Новый'");

            if (status == null)
                throw new ApiException(500, "Начальный статус заказа не настроен.");

            int orderId = Convert.ToInt32(Scalar(connection, transaction, "INSERT INTO dbo.KURS_Zoo_Orders (UserID, StatusID, OrderDate, DeliveryAddress, DeliveryMethod, PaymentMethod, Comment) OUTPUT INSERTED.OrderID VALUES (@user, @status, SYSDATETIME(), @address, @delivery, @payment, @comment)", P("@user", userId), P("@status", status), P("@address", address), P("@delivery", request.DeliveryMethod), P("@payment", request.PaymentMethod), P("@comment", request.Comment?.Trim())));

            foreach (var item in items)
            {
                int productId = Int(item, "ProductID");
                int quantity = Int(item, "Quantity");

                int affected = Execute(connection, transaction, "UPDATE dbo.KURS_Zoo_Products SET StockQuantity = StockQuantity - @quantity WHERE ProductID = @product AND IsActive = 1 AND StockQuantity >= @quantity", P("@quantity", quantity), P("@product", productId));

                if (affected != 1)
                    throw new ApiException(409, "Остаток товара изменился.");

                SqlParameter price = new("@price", SqlDbType.Decimal)
                {
                    Precision = 10,
                    Scale = 2,
                    Value = Money(item, "Price")
                };

                Execute(connection, transaction, "INSERT INTO dbo.KURS_Zoo_OrderItems (OrderID, ProductID, Quantity, UnitPrice) VALUES (@order, @product, @quantity, @price)", P("@order", orderId), P("@product", productId), P("@quantity", quantity), price);
            }

            Execute(connection, transaction, "DELETE FROM dbo.KURS_Zoo_Cart WHERE UserID = @user", P("@user", userId));

            return orderId;
        });
    }

    public object GetMyOrders(int userId)
    {
        return Query("SELECT OrderID, OrderDate, CompletedDate, StatusID, StatusName, DeliveryAddress, DeliveryMethod, PaymentMethod, Comment, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE UserID = @user ORDER BY OrderDate DESC, OrderID DESC", P("@user", userId));
    }

    public object GetAllOrders(string? search, int? statusId)
    {
        return Query("SELECT OrderID, UserID, FullName, StatusID, StatusName, OrderDate, CompletedDate, DeliveryAddress, DeliveryMethod, PaymentMethod, Comment, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE (@status IS NULL OR StatusID = @status) AND (@search = N'' OR CHARINDEX(@search, FullName) > 0 OR CONVERT(NVARCHAR(20), OrderID) = @search) ORDER BY OrderDate DESC, OrderID DESC", P("@status", statusId), P("@search", search?.Trim() ?? ""));
    }

    public object GetOrder(int orderId, int userId, bool admin)
    {
        return Transaction((connection, transaction) =>
        {
            var order = RequireRow(Read(connection, transaction, "SELECT OrderID, UserID, FullName, StatusID, StatusName, OrderDate, CompletedDate, DeliveryAddress, DeliveryMethod, PaymentMethod, Comment, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE OrderID = @id AND (@admin = 1 OR UserID = @user)", P("@id", orderId), P("@admin", admin), P("@user", userId)), "Заказ не найден.");

            var items = Read(connection, transaction, "SELECT i.ProductID, p.Article, p.ProductName, i.Quantity, i.UnitPrice, i.Quantity * i.UnitPrice AS TotalAmount FROM dbo.KURS_Zoo_OrderItems i INNER JOIN dbo.KURS_Zoo_Products p ON p.ProductID = i.ProductID INNER JOIN dbo.KURS_Zoo_Orders o ON o.OrderID = i.OrderID WHERE i.OrderID = @id AND (@admin = 1 OR o.UserID = @user) ORDER BY i.OrderItemID", P("@id", orderId), P("@admin", admin), P("@user", userId));

            return new { order, items };
        });
    }

    public object GetStatuses()
    {
        return Query("SELECT StatusID, StatusName FROM dbo.KURS_Zoo_OrderStatuses ORDER BY StatusID");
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

    public void UpdateOrderStatus(int orderId, int statusId)
    {
        Transaction((connection, transaction) =>
        {
            var order = RequireRow(Read(connection, transaction, "SELECT s.StatusName, o.DeliveryMethod, o.OrderDate FROM dbo.KURS_Zoo_Orders o WITH (UPDLOCK, HOLDLOCK) INNER JOIN dbo.KURS_Zoo_OrderStatuses s ON s.StatusID = o.StatusID WHERE o.OrderID = @id", P("@id", orderId)), "Заказ не найден.");

            object? status = Scalar(connection, transaction, "SELECT StatusName FROM dbo.KURS_Zoo_OrderStatuses WHERE StatusID = @status", P("@status", statusId));

            if (status == null)
                throw new ApiException(400, "Указанный статус не существует.");

            string oldStatus = Text(order, "StatusName");
            string newStatus = Convert.ToString(status) ?? "";
            string delivery = Text(order, "DeliveryMethod");

            if (!CanChangeStatus(oldStatus, newStatus, delivery))
                throw new ApiException(409, "Недопустимый переход между статусами.");

            if (newStatus == "Отменён")
            {
                if (IsOriginalDemoOrder(orderId, Convert.ToDateTime(order["OrderDate"])))
                    throw new ApiException(409, "Перед отменой демонстрационного заказа необходимо сверить остатки.");

                int affected = Execute(connection, transaction, "UPDATE p SET p.StockQuantity = p.StockQuantity + i.Quantity FROM dbo.KURS_Zoo_Products p INNER JOIN dbo.KURS_Zoo_OrderItems i ON i.ProductID = p.ProductID WHERE i.OrderID = @id", P("@id", orderId));

                if (affected == 0)
                    throw new ApiException(409, "Не удалось восстановить остатки.");
            }

            Execute(connection, transaction, "UPDATE dbo.KURS_Zoo_Orders SET StatusID = @status, CompletedDate = CASE WHEN @name = N'Выполнен' THEN SYSDATETIME() ELSE NULL END WHERE OrderID = @id", P("@status", statusId), P("@name", newStatus), P("@id", orderId));

            return true;
        });
    }

    public object GetSales(DateTime from, DateTime to)
    {
        from = from.Date;
        to = to.Date;

        if (from > to || to == DateTime.MaxValue.Date)
            throw new ApiException(400, "Некорректный период отчёта.");

        var orders = Query("SELECT OrderID, FullName, CompletedDate, TotalAmount FROM dbo.KURS_Zoo_ViewOrders WHERE StatusName = N'Выполнен' AND CompletedDate >= @from AND CompletedDate < @to ORDER BY CompletedDate, OrderID", P("@from", from), P("@to", to.AddDays(1)));

        return new
        {
            from = from.ToString("yyyy-MM-dd"),
            to = to.ToString("yyyy-MM-dd"),
            orderCount = orders.Count,
            revenue = orders.Sum(row => Money(row, "TotalAmount")),
            orders
        };
    }
}