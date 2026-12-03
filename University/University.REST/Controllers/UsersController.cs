using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using University.Common;
using University.Infrastructure.Models;
using University.REST.Models;

namespace University.REST.Controllers
{
    /// <summary>
    /// Керування користувачами та ролями — ЛИШЕ для адміністратора.
    /// Використовує UserManager та RoleManager з ASP.NET Core Identity.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = UserRoles.Admin)]
    public class UsersController : ControllerBase
    {
        private readonly UserManager<UserModel> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ICrudServiceAsync<StudentModel> _students;

        public UsersController(UserManager<UserModel> userManager,
                               RoleManager<IdentityRole> roleManager,
                               ICrudServiceAsync<StudentModel> students)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _students = students;
        }

        // GET api/users
        [HttpGet]
        public async Task<ActionResult<IEnumerable<UserDto>>> GetAll()
        {
            var users = await _userManager.Users.OrderBy(u => u.Email).ToListAsync();
            var result = new List<UserDto>();
            foreach (var u in users) result.Add(await ToDto(u));
            return Ok(result);
        }

        // GET api/users/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<UserDto>> GetById(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();
            return Ok(await ToDto(user));
        }

        // GET api/users/roles — перелік ролей системи
        [HttpGet("roles")]
        public async Task<ActionResult<IEnumerable<string>>> GetRoles()
            => Ok(await _roleManager.Roles.Select(r => r.Name!).ToListAsync());

        // POST api/users/{id}/roles — додати роль
        [HttpPost("{id}/roles")]
        public async Task<ActionResult> AddRole(string id, [FromBody] AssignRoleDto dto)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();
            if (!await _roleManager.RoleExistsAsync(dto.Role))
                return BadRequest(new { error = $"Роль '{dto.Role}' не існує. Доступні: {string.Join(", ", UserRoles.All)}" });
            if (await _userManager.IsInRoleAsync(user, dto.Role))
                return Conflict(new { error = $"Користувач вже має роль '{dto.Role}'" });

            var result = await _userManager.AddToRoleAsync(user, dto.Role);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return Ok(await ToDto(user));
        }

        // DELETE api/users/{id}/roles/{role} — забрати роль
        [HttpDelete("{id}/roles/{role}")]
        public async Task<ActionResult> RemoveRole(string id, string role)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();
            if (!await _userManager.IsInRoleAsync(user, role)) return NotFound(new { error = $"Користувач не має ролі '{role}'" });

            var result = await _userManager.RemoveFromRoleAsync(user, role);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return NoContent();
        }

        // PUT api/users/{id}/student — прив'язати обліковий запис до студента (зв'язок 1:1)
        [HttpPut("{id}/student")]
        public async Task<ActionResult> LinkStudent(string id, [FromBody] LinkStudentDto dto)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (dto.StudentId.HasValue)
            {
                if (await _students.ReadAsync(dto.StudentId.Value) == null)
                    return BadRequest(new { error = "Студента з таким Id не існує" });
                if (await _userManager.Users.AnyAsync(u => u.StudentId == dto.StudentId && u.Id != id))
                    return Conflict(new { error = "Цей студент вже прив'язаний до іншого облікового запису" });
            }

            user.StudentId = dto.StudentId;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return NoContent();
        }

        // DELETE api/users/{id}
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();
            if (user.Id == _userManager.GetUserId(User))
                return BadRequest(new { error = "Не можна видалити власний обліковий запис адміністратора" });

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return NoContent();
        }

        private async Task<UserDto> ToDto(UserModel u) => new()
        {
            Id = u.Id,
            Email = u.Email ?? string.Empty,
            FullName = u.FullName,
            RegisteredAt = u.RegisteredAt,
            StudentId = u.StudentId,
            Roles = await _userManager.GetRolesAsync(u)
        };
    }
}
