// Models/UserRoles.cs
namespace University.Infrastructure.Models;

/// <summary>
/// Ролі вебдодатку (мінімум три за умовою лабораторної №5).
/// </summary>
public static class UserRoles
{
    /// <summary>Адміністратор — повний доступ: керує студентами, викладачами, кабінетами, ролями.</summary>
    public const string Admin = "Admin";

    /// <summary>Викладач — бачить студентів, редагує курси та виставляє оцінки.</summary>
    public const string Teacher = "Teacher";

    /// <summary>Студент — переглядає свої записи та записується на курси.</summary>
    public const string Student = "Student";

    // Комбінації для атрибутів [Authorize(Roles = ...)]
    public const string AdminOrTeacher = Admin + "," + Teacher;
    public const string AdminOrStudent = Admin + "," + Student;

    public static readonly string[] All = { Admin, Teacher, Student };
}
