namespace University.REST.Models
{
    public class EnrollmentDto
    {
        public Guid Id { get; set; }
        public Guid StudentId { get; set; }
        public Guid CourseId { get; set; }
        public int? Grade { get; set; }
    }

    /// <summary>
    /// Модель для запису на курс (POST). Без Id та Grade — їх задає сервер/викладач.
    /// StudentId обов'язковий лише для Admin; для Student береться з токена.
    /// </summary>
    public class EnrollmentCreateDto
    {
        public Guid? StudentId { get; set; }
        public Guid CourseId { get; set; }
    }
}
