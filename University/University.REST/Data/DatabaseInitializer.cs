using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using University.Common;
using University.Infrastructure.Data;
using University.Infrastructure.Models;

namespace University.REST.Data;

/// <summary>
/// Опис демо-користувача з конфігурації (секція "SeedUsers" у appsettings.Development.json).
/// </summary>
public class SeedUserOptions
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string Role { get; set; } = UserRoles.Student;
    /// <summary>Ім'я студента з таблиці Students, до якого прив'язати обліковий запис (для ролі Student).</summary>
    public string? StudentName { get; set; }
}

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var context = sp.GetRequiredService<UniversityContext>();

        // 1. Застосовуємо всі міграції (включно з AddIdentity)
        await context.Database.MigrateAsync();

        // 2. Доменні дані з лаб. 3 — лише якщо БД порожня
        if (!await context.Students.AnyAsync())
        {
            await UniversitySeeder.SeedAsync(
                sp.GetRequiredService<ICrudServiceAsync<StudentModel>>(),
                sp.GetRequiredService<ICrudServiceAsync<CourseModel>>(),
                sp.GetRequiredService<ICrudServiceAsync<EnrollmentModel>>(),
                sp.GetRequiredService<ICrudServiceAsync<TeacherModel>>(),
                sp.GetRequiredService<ICrudServiceAsync<ClassroomModel>>(),
                clearBeforeSeed: false);
        }

        // 3. Ролі (мінімум три)
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in UserRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Створено роль {Role}", role);
            }
        }

        // 4. Демо-користувачі (адмін, викладач, студент) з конфігурації
        var userManager = sp.GetRequiredService<UserManager<UserModel>>();
        var seedUsers = configuration.GetSection("SeedUsers").Get<List<SeedUserOptions>>() ?? new();

        foreach (var seed in seedUsers.Where(s => !string.IsNullOrWhiteSpace(s.Email) && !string.IsNullOrWhiteSpace(s.Password)))
        {
            var user = await userManager.FindByEmailAsync(seed.Email);
            if (user == null)
            {
                user = new UserModel
                {
                    UserName = seed.Email,
                    Email = seed.Email,
                    EmailConfirmed = true,
                    FullName = seed.FullName
                };

                if (!string.IsNullOrWhiteSpace(seed.StudentName))
                {
                    var student = await context.Students.FirstOrDefaultAsync(s => s.Name == seed.StudentName);
                    user.StudentId = student?.Id;
                }

                var created = await userManager.CreateAsync(user, seed.Password);
                if (!created.Succeeded)
                {
                    logger.LogWarning("Не вдалося створити {Email}: {Errors}", seed.Email,
                        string.Join("; ", created.Errors.Select(e => e.Description)));
                    continue;
                }
                logger.LogInformation("Створено демо-користувача {Email} ({Role})", seed.Email, seed.Role);
            }

            if (UserRoles.All.Contains(seed.Role) && !await userManager.IsInRoleAsync(user, seed.Role))
            {
                await userManager.AddToRoleAsync(user, seed.Role);
            }
        }
    }
}
