using System.ComponentModel.DataAnnotations;

namespace SGMS.Models;

public class UserAccount
{
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    public string PinHash { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string SecurityQuestion { get; set; } = string.Empty;

    [Required]
    public string SecurityAnswerHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}