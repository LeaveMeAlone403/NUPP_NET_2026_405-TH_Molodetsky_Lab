namespace University.REST.Models
{
    /// <summary>Інформація про поточного (або будь-якого) користувача — без хешу пароля та службових полів.</summary>
    public class UserDto
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public DateTime RegisteredAt { get; set; }
        public Guid? StudentId { get; set; }
        public IList<string> Roles { get; set; } = new List<string>();
    }

    /// <summary>Оновлення власного профілю.</summary>
    public class UpdateProfileDto
    {
        public string? FullName { get; set; }
    }

    /// <summary>Призначення ролі користувачу (лише Admin).</summary>
    public class AssignRoleDto
    {
        public string Role { get; set; } = string.Empty;
    }

    /// <summary>Прив'язка облікового запису до студента (лише Admin). null — відв'язати.</summary>
    public class LinkStudentDto
    {
        public Guid? StudentId { get; set; }
    }
}
