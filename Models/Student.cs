using System.ComponentModel.DataAnnotations;

namespace SGMS.Models;

public class Student
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string StudentCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(30)]
    public string PhoneNumber { get; set; } = string.Empty;

    public DateTime? DateOfBirth { get; set; }

    [MaxLength(20)]
    public string Gender { get; set; } = string.Empty;

    [MaxLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string Programme { get; set; } = string.Empty;

    [Range(1, 8)]
    public int Semester { get; set; } = 1;

    public DateTime EnrollmentDate { get; set; } = DateTime.Today;

    [MaxLength(500)]
    public string? ProfilePicturePath { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
