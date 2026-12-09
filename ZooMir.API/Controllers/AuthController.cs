using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ZooMir.API.Data;
using ZooMir.API.Models;
using ZooMir.API.Services;

namespace ZooMir.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly ZooRepository repository;
    private readonly JwtService jwt;

    private static readonly string DummyHash = PasswordService.Hash(Guid.NewGuid().ToString());

    public AuthController(ZooRepository repository, JwtService jwt)
    {
        this.repository = repository;
        this.jwt = jwt;
    }

    private int UserID => int.Parse(User.FindFirst("sub")!.Value);

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public IActionResult Register([FromBody] RegisterRequest request)
    {
        int id = repository.Register(request);

        return StatusCode(201, new
        {
            userID = id,
            message = "Пользователь успешно зарегистрирован."
        });
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        UserAccount? user = repository.FindUser(request.Login);

        bool valid = PasswordService.Verify(request.Password, user?.PasswordHash ?? DummyHash);

        if (user == null || !valid)
            return Unauthorized(new { message = "Неверный логин или пароль." });

        if (user.RoleName != "Администратор" && user.RoleName != "Покупатель")
            return Forbid();

        return Ok(jwt.Create(user));
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(repository.GetProfile(UserID));
    }

    [Authorize(Roles = "Покупатель")]
    [HttpPut("me")]
    public IActionResult UpdateProfile([FromBody] ProfileRequest request)
    {
        repository.UpdateProfile(UserID, request);

        return Ok(repository.GetProfile(UserID));
    }
}