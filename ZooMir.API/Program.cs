using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using System.Threading.RateLimiting;
using ZooMir.API.Data;
using ZooMir.API.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("ZooMirConnection") ?? "";
string jwtKey = builder.Configuration["Jwt:Key"] ?? "";
string jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "";
string jwtAudience = builder.Configuration["Jwt:Audience"] ?? "";
int jwtMinutes = builder.Configuration.GetValue<int>("Jwt:ExpirationMinutes", 60);

if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Настройте ZooMirConnection в секретах пользователя.");

if (Encoding.UTF8.GetByteCount(jwtKey) < 32 || jwtKey.Contains("ЗАМЕНИТЬ"))
    throw new InvalidOperationException("Настройте случайный секретный ключ JWT длиной не менее 32 байт.");

if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience) || jwtMinutes < 1 || jwtMinutes > 1440)
    throw new InvalidOperationException("Некорректные настройки JWT.");

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddScoped<ZooRepository>();
builder.Services.AddScoped<JwtService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true,
        RequireExpirationTime = true,
        RequireSignedTokens = true,
        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "unique_name",
        RoleClaimType = "role"
    };

    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = context =>
        {
            string? subject = context.Principal?.FindFirst("sub")?.Value;
            string? tokenRole = context.Principal?.FindFirst("role")?.Value;

            if (!int.TryParse(subject, out int userId) || userId <= 0)
            {
                context.Fail("Некорректный идентификатор пользователя.");
                return Task.CompletedTask;
            }

            ZooRepository repository = context.HttpContext.RequestServices.GetRequiredService<ZooRepository>();
            string? currentRole = repository.GetUserRole(userId);

            if (currentRole == null || currentRole != tokenRole)
                context.Fail("Учётная запись или роль изменена.");

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", context =>
    {
        string ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
});

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ЗооМир API",
        Version = "v1",
        Description = "API информационной системы интернет-магазина зоотоваров."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Введите JWT-токен, полученный при авторизации."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

WebApplication app = builder.Build();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (ApiException ex)
    {
        if (context.Response.HasStarted)
            throw;

        context.Response.Clear();
        context.Response.StatusCode = ex.StatusCode;

        await context.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
    catch (SqlException ex)
    {
        if (context.Response.HasStarted)
            throw;

        app.Logger.LogError(ex, "Ошибка выполнения SQL-запроса.");

        int status = ex.Number switch
        {
            2601 or 2627 => 409,
            547 => 400,
            1205 => 409,
            -2 or 53 or 4060 or 18456 => 503,
            _ => 500
        };

        string message = status switch
        {
            409 when ex.Number == 1205 => "Данные одновременно изменяются другим пользователем. Повторите операцию.",
            409 => "Запись с такими уникальными данными уже существует.",
            400 => "Нарушены ограничения базы данных или указан несуществующий справочник.",
            503 => "База данных временно недоступна.",
            _ => "Ошибка выполнения операции с базой данных."
        };

        context.Response.Clear();
        context.Response.StatusCode = status;

        await context.Response.WriteAsJsonAsync(new { message });
    }
    catch (Exception ex)
    {
        if (context.Response.HasStarted)
            throw;

        app.Logger.LogError(ex, "Необработанная ошибка API.");

        context.Response.Clear();
        context.Response.StatusCode = 500;

        await context.Response.WriteAsJsonAsync(new { message = "Внутренняя ошибка сервера." });
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ЗооМир API v1");
        options.DocumentTitle = "ЗооМир — документация API";
    });
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();