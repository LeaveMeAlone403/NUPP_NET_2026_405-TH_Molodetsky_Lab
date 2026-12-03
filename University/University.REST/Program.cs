using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using University.Common;
using University.Infrastructure.Data;
using University.Infrastructure.Models;
using University.Infrastructure.Repositories;
using University.Infrastructure.Services;
using University.REST.Data;

var builder = WebApplication.CreateBuilder(args);

// 1. Додаємо контролери
builder.Services.AddControllers();

// 2. Swagger / OpenAPI + підтримка Bearer-токена у Swagger UI (кнопка "Authorize")
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "University REST API",
        Version = "v1",
        Description = "Лабораторна робота №5: ASP.NET Core Identity, Bearer-токени, ролі Admin / Teacher / Student."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Вставте accessToken, отриманий з POST /api/auth/login (без слова Bearer)."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// 3. Реєструємо контекст бази даних (SQLite)
builder.Services.AddDbContext<UniversityContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")
                      ?? "Data Source=university.db"));

// 4. Налаштовуємо ASP.NET Core Identity:
//    - AddIdentityApiEndpoints реєструє UserManager, SignInManager та схему Bearer-токенів;
//    - AddRoles<IdentityRole> додає RoleManager і включає ролі у claims токена;
//    - AddEntityFrameworkStores зберігає користувачів і ролі в UniversityContext.
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityApiEndpoints<UserModel>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<UniversityContext>();

builder.Services.Configure<Microsoft.AspNetCore.Authentication.BearerToken.BearerTokenOptions>(
    IdentityConstants.BearerScheme,
    o => o.BearerTokenExpiration = TimeSpan.FromHours(1));

// 5. Реєструємо загальний репозиторій та CRUD-сервіси (з лаб. 3–4)
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<ICrudServiceAsync<CourseModel>, CrudServiceAsync<CourseModel>>();
builder.Services.AddScoped<ICrudServiceAsync<EnrollmentModel>, CrudServiceAsync<EnrollmentModel>>();
builder.Services.AddScoped<ICrudServiceAsync<StudentModel>, CrudServiceAsync<StudentModel>>();
builder.Services.AddScoped<ICrudServiceAsync<TeacherModel>, CrudServiceAsync<TeacherModel>>();
builder.Services.AddScoped<ICrudServiceAsync<ClassroomModel>, CrudServiceAsync<ClassroomModel>>();

var app = builder.Build();

// 6. Застосування міграцій та ініціалізація початкових даних (ролі, демо-користувачі, сутності)
await DatabaseInitializer.InitializeAsync(app.Services, app.Configuration, app.Logger);

// 7. HTTP-конвеєр
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.DocumentTitle = "University REST API");
}

app.UseHttpsRedirection();

// Автентифікація має виконуватися ПЕРЕД авторизацією
app.UseAuthentication();
app.UseAuthorization();

// 8. Вбудовані кінцеві точки ASP.NET Core Identity:
//    POST /api/auth/register, POST /api/auth/login, POST /api/auth/refresh,
//    GET/POST /api/auth/manage/info тощо (login повертає Bearer accessToken та refreshToken)
var authGroup = app.MapGroup("/api/auth").WithTags("Auth");

// Після успішної реєстрації автоматично призначаємо базову роль Student
authGroup.AddEndpointFilter(async (context, next) =>
{
    var result = await next(context);

    var isRegister = context.HttpContext.Request.Path.Value?.EndsWith("/register", StringComparison.OrdinalIgnoreCase) == true;
    var inner = result is INestedHttpResult nested ? nested.Result : result;
    var succeeded = inner is IStatusCodeHttpResult { StatusCode: StatusCodes.Status200OK };

    if (isRegister && succeeded && context.Arguments.OfType<RegisterRequest>().FirstOrDefault() is { } request)
    {
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<UserModel>>();
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user != null && !await userManager.IsInRoleAsync(user, UserRoles.Student))
        {
            await userManager.AddToRoleAsync(user, UserRoles.Student);
        }
    }

    return result;
});
authGroup.MapIdentityApi<UserModel>();

app.MapControllers();

app.Run();
