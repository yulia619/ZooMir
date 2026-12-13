using System.Net;
using System.Text.Json;
using Xunit;
using ZooMir.API.Services;

namespace ZooMir.API.Tests;

public class PasswordTests
{
    [Fact]
    public void CorrectPasswordIsAccepted()
    {
        var hash = PasswordService.Hash("Test-only-password-123!");
        Assert.True(PasswordService.Verify("Test-only-password-123!", hash));
    }

    [Fact]
    public void WrongPasswordIsRejected()
    {
        var hash = PasswordService.Hash("Test-only-password-123!");
        Assert.False(PasswordService.Verify("wrong", hash));
    }

    [Fact]
    public void SaltProducesDifferentHashes()
    {
        Assert.NotEqual(PasswordService.Hash("Test-only-password-123!"),
                        PasswordService.Hash("Test-only-password-123!"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("PBKDF2$invalid")]
    public void InvalidHashIsRejected(string hash)
    {
        Assert.False(PasswordService.Verify("test", hash));
    }
}

public class HttpApiTests
{
    // Run the local API first. The certificate exception is restricted to localhost.
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = (request, cert, chain, errors) =>
            errors == System.Net.Security.SslPolicyErrors.None ||
            request.RequestUri?.IsLoopback == true
    }) { BaseAddress = new Uri("https://localhost:7180"), Timeout = TimeSpan.FromSeconds(30) };

    [Fact]
    public async Task GuestCanReadCatalog()
    {
        using var response = await Client.GetAsync("/api/products");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Array, json.RootElement.ValueKind);
    }

    [Theory]
    [InlineData("/api/cart")]
    [InlineData("/api/orders/my")]
    [InlineData("/api/auth/me")]
    [InlineData("/api/reports/sales?from=2026-11-01&to=2026-12-09")]
    public async Task ProtectedRouteRejectsGuest(string path)
    {
        using var response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InvalidCategoryReturnsBadRequest()
    {
        using var response = await Client.GetAsync("/api/products?categoryId=invalid");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
