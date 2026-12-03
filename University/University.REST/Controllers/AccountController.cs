using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using University.Infrastructure.Models;
using University.REST.Models;

namespace University.REST.Controllers
{
    /// <summary>
    /// Власний обліковий запис. Доступно будь-якому автентифікованому користувачу (будь-яка роль).
    /// Реєстрація/логін — вбудовані endpoints Identity: /api/auth/register, /api/auth/login.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AccountController : ControllerBase
    {
        private readonly UserManager<UserModel> _userManager;

        public AccountController(UserManager<UserModel> userManager) => _userManager = userManager;

        // GET api/account/me — хто я і які в мене ролі
        [HttpGet("me")]
        [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<UserDto>> Me()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            return Ok(new UserDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName,
                RegisteredAt = user.RegisteredAt,
                StudentId = user.StudentId,
                Roles = await _userManager.GetRolesAsync(user)
            });
        }

        // PUT api/account/me — оновлення власного профілю
        [HttpPut("me")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult> UpdateMe([FromBody] UpdateProfileDto dto)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            user.FullName = dto.FullName;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded) return BadRequest(result.Errors);
            return NoContent();
        }
    }
}
