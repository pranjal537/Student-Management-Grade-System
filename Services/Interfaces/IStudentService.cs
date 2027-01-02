using SGMS.Models;

namespace SGMS.Services.Interfaces;

public class StudentQueryResult
{
    public List<Student> Items { get; set; } = new();
    public int TotalCount { get; set; }
}

public interface IStudentService
{
    Task EnsureInitializedAsync();

    Task<StudentQueryResult> GetStudentsAsync(
        string? searchTerm = null,
        string? programmeFilter = null,
        int? semesterFilter = null,
        string statusFilter = "Active",
        int pageNumber = 1,
        int pageSize = 10);

    Task<List<string>> GetProgrammesAsync();

    Task<Student?> GetByIdAsync(int id);

    Task<(bool Success, string Message, Student? Student)> AddStudentAsync(Student student);

    Task<(bool Success, string Message)> UpdateStudentAsync(Student student);

    Task<(bool Success, string Message)> SetActiveStatusAsync(int id, bool isActive);

    Task<(bool Success, string Message)> DeletePermanentlyAsync(int id);

    Task<(bool Success, string Message, string? SavedPath)> PickAndSaveProfilePhotoAsync();

    void DeletePhotoFile(string? path);

    string? GetPhotoDataUri(string? path);
}
