using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SGMS.Data;
using SGMS.Models;
using SGMS.Services.Interfaces;

namespace SGMS.Services;

public class StudentService : IStudentService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly string _photosFolder;
    private bool _isInitialized;

    public static readonly string[] DefaultProgrammes =
    [
        "BSc Computing",
        "BIT",
        "BBA",
        "BSc Cyber Security",
        "BSc Data Science"
    ];

    public StudentService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
        _photosFolder = Path.Combine(FileSystem.AppDataDirectory, "StudentPhotos");
    }

    public async Task EnsureInitializedAsync()
    {
        if (_isInitialized) return;

        using var db = await _dbFactory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();

        // Safely add Students table for existing sgms.db files created before Feature 2
        const string createTableSql = """
            CREATE TABLE IF NOT EXISTS "Students" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Students" PRIMARY KEY AUTOINCREMENT,
                "StudentCode" TEXT NOT NULL,
                "FullName" TEXT NOT NULL,
                "Email" TEXT NOT NULL,
                "PhoneNumber" TEXT NOT NULL DEFAULT '',
                "DateOfBirth" TEXT NULL,
                "Gender" TEXT NOT NULL DEFAULT '',
                "Address" TEXT NOT NULL DEFAULT '',
                "Programme" TEXT NOT NULL,
                "Semester" INTEGER NOT NULL,
                "EnrollmentDate" TEXT NOT NULL,
                "ProfilePicturePath" TEXT NULL,
                "IsActive" INTEGER NOT NULL DEFAULT 1,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Students_StudentCode" ON "Students" ("StudentCode");
            """;

        await db.Database.ExecuteSqlRawAsync(createTableSql);

        if (!Directory.Exists(_photosFolder))
        {
            Directory.CreateDirectory(_photosFolder);
        }

        _isInitialized = true;
    }

    public async Task<StudentQueryResult> GetStudentsAsync(
        string? searchTerm = null,
        string? programmeFilter = null,
        int? semesterFilter = null,
        string statusFilter = "Active",
        int pageNumber = 1,
        int pageSize = 10)
    {
        try
        {
            await EnsureInitializedAsync();

            using var db = await _dbFactory.CreateDbContextAsync();
            var query = db.Students.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                string term = searchTerm.Trim().ToLower();
                query = query.Where(s =>
                    s.FullName.ToLower().Contains(term) ||
                    s.StudentCode.ToLower().Contains(term) ||
                    s.Email.ToLower().Contains(term) ||
                    s.Programme.ToLower().Contains(term));
            }

            if (!string.IsNullOrWhiteSpace(programmeFilter) && programmeFilter != "All")
            {
                query = query.Where(s => s.Programme == programmeFilter);
            }

            if (semesterFilter.HasValue && semesterFilter.Value is >= 1 and <= 8)
            {
                query = query.Where(s => s.Semester == semesterFilter.Value);
            }

            if (statusFilter == "Active")
            {
                query = query.Where(s => s.IsActive);
            }
            else if (statusFilter == "Inactive")
            {
                query = query.Where(s => !s.IsActive);
            }

            int totalCount = await query.CountAsync();

            int safePageSize = pageSize < 1 ? 10 : pageSize;
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
            int safePage = Math.Clamp(pageNumber, 1, totalPages);

            var items = await query
                .OrderByDescending(s => s.IsActive)
                .ThenBy(s => s.FullName)
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .ToListAsync();

            return new StudentQueryResult
            {
                Items = items,
                TotalCount = totalCount
            };
        }
        catch
        {
            return new StudentQueryResult();
        }
    }

    public async Task<List<string>> GetProgrammesAsync()
    {
        try
        {
            await EnsureInitializedAsync();
            using var db = await _dbFactory.CreateDbContextAsync();

            var dbProgrammes = await db.Students
                .AsNoTracking()
                .Select(s => s.Programme)
                .Distinct()
                .ToListAsync();

            return DefaultProgrammes
                .Union(dbProgrammes.Where(p => !string.IsNullOrWhiteSpace(p)), StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p)
                .ToList();
        }
        catch
        {
            return DefaultProgrammes.ToList();
        }
    }

    public async Task<Student?> GetByIdAsync(int id)
    {
        try
        {
            await EnsureInitializedAsync();
            using var db = await _dbFactory.CreateDbContextAsync();
            return await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        }
        catch
        {
            return null;
        }
    }

    public async Task<(bool Success, string Message, Student? Student)> AddStudentAsync(Student student)
    {
        try
        {
            await EnsureInitializedAsync();

            NormalizeStudent(student);
            var validationError = ValidateStudent(student);
            if (validationError is not null)
                return (false, validationError, null);

            using var db = await _dbFactory.CreateDbContextAsync();

            bool duplicate = await db.Students
                .AnyAsync(s => s.StudentCode.ToLower() == student.StudentCode.ToLower());

            if (duplicate)
                return (false, $"Student ID \"{student.StudentCode}\" already exists.", null);

            student.Id = 0;
            student.IsActive = true;
            student.CreatedAt = DateTime.UtcNow;
            student.UpdatedAt = DateTime.UtcNow;

            db.Students.Add(student);
            await db.SaveChangesAsync();

            return (true, "Student added successfully.", student);
        }
        catch (DbUpdateException)
        {
            return (false, $"Student ID \"{student.StudentCode}\" is already in use.", null);
        }
        catch (Exception ex)
        {
            return (false, $"Could not add student: {ex.Message}", null);
        }
    }

    public async Task<(bool Success, string Message)> UpdateStudentAsync(Student student)
    {
        try
        {
            await EnsureInitializedAsync();

            NormalizeStudent(student);
            var validationError = ValidateStudent(student);
            if (validationError is not null)
                return (false, validationError);

            using var db = await _dbFactory.CreateDbContextAsync();

            var existing = await db.Students.FirstOrDefaultAsync(s => s.Id == student.Id);
            if (existing is null)
                return (false, "Student record was not found.");

            bool duplicate = await db.Students
                .AnyAsync(s => s.Id != student.Id && s.StudentCode.ToLower() == student.StudentCode.ToLower());

            if (duplicate)
                return (false, $"Student ID \"{student.StudentCode}\" already exists.");

            string? oldPhotoPath = existing.ProfilePicturePath;

            existing.StudentCode = student.StudentCode;
            existing.FullName = student.FullName;
            existing.Email = student.Email;
            existing.PhoneNumber = student.PhoneNumber;
            existing.DateOfBirth = student.DateOfBirth;
            existing.Gender = student.Gender;
            existing.Address = student.Address;
            existing.Programme = student.Programme;
            existing.Semester = student.Semester;
            existing.EnrollmentDate = student.EnrollmentDate;
            existing.ProfilePicturePath = student.ProfilePicturePath;
            existing.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();

            if (!string.IsNullOrEmpty(oldPhotoPath) &&
                !string.Equals(oldPhotoPath, student.ProfilePicturePath, StringComparison.OrdinalIgnoreCase))
            {
                DeletePhotoFile(oldPhotoPath);
            }

            return (true, "Student updated successfully.");
        }
        catch (DbUpdateException)
        {
            return (false, $"Student ID \"{student.StudentCode}\" is already in use.");
        }
        catch (Exception ex)
        {
            return (false, $"Could not update student: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> SetActiveStatusAsync(int id, bool isActive)
    {
        try
        {
            await EnsureInitializedAsync();
            using var db = await _dbFactory.CreateDbContextAsync();

            var existing = await db.Students.FirstOrDefaultAsync(s => s.Id == id);
            if (existing is null)
                return (false, "Student record was not found.");

            existing.IsActive = isActive;
            existing.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            return (true, isActive ? "Student reactivated." : "Student deactivated.");
        }
        catch (Exception ex)
        {
            return (false, $"Could not update student status: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> DeletePermanentlyAsync(int id)
    {
        try
        {
            await EnsureInitializedAsync();
            using var db = await _dbFactory.CreateDbContextAsync();

            var existing = await db.Students.FirstOrDefaultAsync(s => s.Id == id);
            if (existing is null)
                return (false, "Student record was not found.");

            string? photoPath = existing.ProfilePicturePath;

            db.Students.Remove(existing);
            await db.SaveChangesAsync();

            DeletePhotoFile(photoPath);
            return (true, "Student deleted permanently.");
        }
        catch (Exception ex)
        {
            return (false, $"Could not delete student: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message, string? SavedPath)> PickAndSaveProfilePhotoAsync()
    {
        try
        {
            await EnsureInitializedAsync();

            var imageFileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, new[] { ".jpg", ".jpeg", ".png", ".webp" } },
                { DevicePlatform.macOS, new[] { "jpg", "jpeg", "png", "webp" } },
                { DevicePlatform.Android, new[] { "image/jpeg", "image/png", "image/webp" } },
                { DevicePlatform.iOS, new[] { "public.jpeg", "public.png", "org.webmproject.webp" } }
            });

            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select Student Photo",
                FileTypes = imageFileTypes
            });

            if (result is null)
                return (false, string.Empty, null);

            string ext = Path.GetExtension(result.FileName).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
                return (false, "Please choose a JPG, PNG, or WEBP image.", null);

            if (!Directory.Exists(_photosFolder))
            {
                Directory.CreateDirectory(_photosFolder);
            }

            string fileName = $"student_{Guid.NewGuid():N}{ext}";
            string destPath = Path.Combine(_photosFolder, fileName);

            await using var sourceStream = await result.OpenReadAsync();
            await using var destStream = File.Create(destPath);
            await sourceStream.CopyToAsync(destStream);

            return (true, "Photo uploaded.", destPath);
        }
        catch (Exception ex)
        {
            return (false, $"Could not upload photo: {ex.Message}", null);
        }
    }

    public void DeletePhotoFile(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (!File.Exists(path)) return;

            // Only delete files managed inside the app's StudentPhotos folder
            string fullPhotosDir = Path.GetFullPath(_photosFolder);
            string fullTarget = Path.GetFullPath(path);
            if (fullTarget.StartsWith(fullPhotosDir, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(fullTarget);
            }
        }
        catch
        {
            // Non-fatal cleanup error
        }
    }

    public string? GetPhotoDataUri(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            string ext = Path.GetExtension(path).ToLowerInvariant();
            string mimeType = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };

            byte[] bytes = File.ReadAllBytes(path);
            return $"data:{mimeType};base64,{Convert.ToBase64String(bytes)}";
        }
        catch
        {
            return null;
        }
    }

    private static void NormalizeStudent(Student s)
    {
        s.StudentCode = s.StudentCode?.Trim() ?? string.Empty;
        s.FullName = s.FullName?.Trim() ?? string.Empty;
        s.Email = s.Email?.Trim() ?? string.Empty;
        s.PhoneNumber = s.PhoneNumber?.Trim() ?? string.Empty;
        s.Gender = s.Gender?.Trim() ?? string.Empty;
        s.Address = s.Address?.Trim() ?? string.Empty;
        s.Programme = s.Programme?.Trim() ?? string.Empty;
    }

    private static string? ValidateStudent(Student s)
    {
        if (string.IsNullOrWhiteSpace(s.StudentCode))
            return "Student ID is required.";

        if (string.IsNullOrWhiteSpace(s.FullName))
            return "Full name is required.";

        if (string.IsNullOrWhiteSpace(s.Email))
            return "Email address is required.";

        var emailAttr = new EmailAddressAttribute();
        if (!emailAttr.IsValid(s.Email))
            return "Please enter a valid email address.";

        if (string.IsNullOrWhiteSpace(s.Programme))
            return "Programme is required.";

        if (s.Semester is < 1 or > 8)
            return "Semester must be between 1 and 8.";

        return null;
    }
}
