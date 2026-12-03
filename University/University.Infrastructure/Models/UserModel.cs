// Models/UserModel.cs
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace University.Infrastructure.Models;

/// <summary>
/// Користувач системи (Лабораторна №5).
/// Наслідується від IdentityUser, тому вже містить Id, UserName, Email, PasswordHash,
/// SecurityStamp, PhoneNumber, LockoutEnd тощо. Нижче — додаткові властивості нашої тематики.
/// </summary>
public class UserModel : IdentityUser
{
    // Повне ім'я користувача (ПІБ)
    [MaxLength(100)]
    public string? FullName { get; set; }

    // Дата реєстрації в системі
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    // 1:1 (необов'язковий) — обліковий запис може бути прив'язаний до студента.
    // Це дозволяє користувачу з роллю Student записуватися на курси саме від свого імені.
    public Guid? StudentId { get; set; }
    public StudentModel? Student { get; set; }
}
