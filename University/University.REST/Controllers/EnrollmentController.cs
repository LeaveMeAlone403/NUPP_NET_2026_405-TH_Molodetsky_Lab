using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using University.Common;
using University.Infrastructure.Models;
using University.REST.Models;
using DBEnrollment = University.Infrastructure.Models.EnrollmentModel;
using RESTEnrollment = University.REST.Models.EnrollmentDto;

namespace University.REST.Controllers
{
    /// <summary>
    /// Записи студентів на курси (оцінки) — персональні дані, тому УВЕСЬ контролер вимагає автентифікації.
    ///  - Student: бачить лише свої записи, записується на курс / виписується лише від свого імені;
    ///  - Teacher: бачить усі записи та виставляє оцінки;
    ///  - Admin:   повний доступ.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EnrollmentController : ControllerBase
    {
        private readonly ICrudServiceAsync<DBEnrollment> _service;
        private readonly ICrudServiceAsync<StudentModel> _students;
        private readonly ICrudServiceAsync<CourseModel> _courses;
        private readonly UserManager<UserModel> _userManager;

        public EnrollmentController(ICrudServiceAsync<DBEnrollment> service,
                                    ICrudServiceAsync<StudentModel> students,
                                    ICrudServiceAsync<CourseModel> courses,
                                    UserManager<UserModel> userManager)
        {
            _service = service;
            _students = students;
            _courses = courses;
            _userManager = userManager;
        }

        private static RESTEnrollment ToDto(DBEnrollment e) => new()
        {
            Id = e.Id,
            StudentId = e.StudentId,
            CourseId = e.CourseId,
            Grade = e.Grade
        };

        /// <summary>Id студента, до якого прив'язано обліковий запис поточного користувача.</summary>
        private async Task<Guid?> CurrentStudentIdAsync()
            => (await _userManager.GetUserAsync(User))?.StudentId;

        private bool IsStaff => User.IsInRole(UserRoles.Admin) || User.IsInRole(UserRoles.Teacher);

        // GET api/enrollment — усі записи (лише персонал)
        [HttpGet]
        [Authorize(Roles = UserRoles.AdminOrTeacher)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<IEnumerable<RESTEnrollment>>> GetAll([FromQuery] int? page, [FromQuery] int? amount)
        {
            var items = page.HasValue && amount.HasValue
                ? await _service.ReadAllAsync(page.Value, amount.Value)
                : await _service.ReadAllAsync();
            return Ok(items.Select(ToDto));
        }

        // GET api/enrollment/my — власні записи студента
        [HttpGet("my")]
        [Authorize(Roles = UserRoles.Student)]
        public async Task<ActionResult<IEnumerable<RESTEnrollment>>> GetMy()
        {
            var studentId = await CurrentStudentIdAsync();
            if (studentId == null)
                return Problem(statusCode: StatusCodes.Status403Forbidden,
                               title: "Обліковий запис не прив'язаний до студента",
                               detail: "Зверніться до адміністратора (PUT /api/users/{id}/student).");

            var items = await _service.ReadAllAsync();
            return Ok(items.Where(e => e.StudentId == studentId).Select(ToDto));
        }

        // GET api/enrollment/{id} — персонал бачить будь-який запис, студент — лише свій
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<RESTEnrollment>> GetById(Guid id)
        {
            var e = await _service.ReadAsync(id);
            if (e == null) return NotFound();

            if (!IsStaff && e.StudentId != await CurrentStudentIdAsync())
                return Forbid(); // 403 — автентифікований, але не має прав на чужий запис

            return Ok(ToDto(e));
        }

        // POST api/enrollment — запис на курс (Student — тільки себе; Admin — будь-кого)
        [HttpPost]
        [Authorize(Roles = UserRoles.AdminOrStudent)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult> Create([FromBody] EnrollmentCreateDto dto)
        {
            Guid studentId;
            if (User.IsInRole(UserRoles.Admin))
            {
                if (dto.StudentId is not { } sid || sid == Guid.Empty)
                    return BadRequest(new { error = "Адміністратор має вказати StudentId" });
                studentId = sid;
            }
            else
            {
                var own = await CurrentStudentIdAsync();
                if (own == null)
                    return Problem(statusCode: StatusCodes.Status403Forbidden,
                                   title: "Обліковий запис не прив'язаний до студента");
                if (dto.StudentId.HasValue && dto.StudentId != own)
                    return Forbid(); // студент намагається записати іншого студента
                studentId = own.Value;
            }

            if (await _students.ReadAsync(studentId) == null) return BadRequest(new { error = "Студента не знайдено" });
            if (await _courses.ReadAsync(dto.CourseId) == null) return BadRequest(new { error = "Курс не знайдено" });

            var all = await _service.ReadAllAsync();
            if (all.Any(e => e.StudentId == studentId && e.CourseId == dto.CourseId))
                return Conflict(new { error = "Студент вже записаний на цей курс" });

            var entity = new DBEnrollment
            {
                Id = Guid.NewGuid(),
                StudentId = studentId,
                CourseId = dto.CourseId,
                Grade = null // оцінку виставляє лише викладач
            };
            if (!await _service.CreateAsync(entity)) return BadRequest();
            await _service.SaveAsync();
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, ToDto(entity));
        }

        // PUT api/enrollment/{id} — виставлення/зміна оцінки (Teacher, Admin)
        [HttpPut("{id:guid}")]
        [Authorize(Roles = UserRoles.AdminOrTeacher)]
        public async Task<ActionResult> Update(Guid id, [FromBody] RESTEnrollment dto)
        {
            var existing = await _service.ReadAsync(id);
            if (existing == null) return NotFound();
            if (dto.Grade is < 0 or > 100) return BadRequest(new { error = "Оцінка має бути в межах 0..100" });

            if (dto.StudentId != Guid.Empty) existing.StudentId = dto.StudentId;
            if (dto.CourseId != Guid.Empty) existing.CourseId = dto.CourseId;
            existing.Grade = dto.Grade;
            if (!await _service.UpdateAsync(existing)) return BadRequest();
            await _service.SaveAsync();
            return NoContent();
        }

        // DELETE api/enrollment/{id} — Admin видаляє будь-який запис, Student — лише свій (виписатися з курсу)
        [HttpDelete("{id:guid}")]
        [Authorize(Roles = UserRoles.AdminOrStudent)]
        public async Task<ActionResult> Delete(Guid id)
        {
            var existing = await _service.ReadAsync(id);
            if (existing == null) return NotFound();

            if (!User.IsInRole(UserRoles.Admin) && existing.StudentId != await CurrentStudentIdAsync())
                return Forbid();

            if (!await _service.RemoveAsync(existing)) return BadRequest();
            await _service.SaveAsync();
            return NoContent();
        }
    }
}
