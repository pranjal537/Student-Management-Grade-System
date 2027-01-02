using Microsoft.EntityFrameworkCore;
using SGMS.Data;
using SGMS.Models;
using SGMS.Services.Interfaces;
using SGMS.Utilities;

namespace SGMS.Services;

public class AuthService : IAuthService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private bool _isInitialized;

    public bool IsAuthenticated { get; private set; }
    public bool IsLocked { get; private set; }
    public string CurrentUsername { get; private set; } = string.Empty;

    public event Action? OnAuthStateChanged;

    public AuthService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task EnsureInitializedAsync()
    {
        if (_isInitialized) return;

        using var db = await _dbFactory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();

        // Create default teacher account on first launch
        if (!await db.Users.AnyAsync())
        {
            var defaultTeacher = new UserAccount
            {
                Username = "teacher",
                PasswordHash = PasswordHasher.Hash("Admin@123"),
                PinHash = PasswordHasher.Hash("1234"),
                SecurityQuestion = "What is the name of your college?",
                SecurityAnswerHash = PasswordHasher.Hash("itahari"),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            db.Users.Add(defaultTeacher);
            await db.SaveChangesAsync();
        }

        _isInitialized = true;
    }

    public async Task<(bool Success, string Message)> LoginWithPasswordAsync(string username, string password)
    {
        try
        {
            await EnsureInitializedAsync();

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return (false, "Please enter both username and password.");

            using var db = await _dbFactory.CreateDbContextAsync();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());

            if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
                return (false, "Invalid username or password.");

            IsAuthenticated = true;
            IsLocked = false;
            CurrentUsername = user.Username;
            NotifyStateChanged();

            return (true, "Login successful.");
        }
        catch (Exception ex)
        {
            return (false, $"Login error: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> LoginWithPinAsync(string pin)
    {
        try
        {
            await EnsureInitializedAsync();

            if (string.IsNullOrWhiteSpace(pin))
                return (false, "Please enter your PIN.");

            using var db = await _dbFactory.CreateDbContextAsync();
            var user = await db.Users.FirstOrDefaultAsync();

            if (user is null || !PasswordHasher.Verify(pin.Trim(), user.PinHash))
                return (false, "Incorrect PIN.");

            IsAuthenticated = true;
            IsLocked = false;
            CurrentUsername = user.Username;
            NotifyStateChanged();

            return (true, "Unlocked with PIN.");
        }
        catch (Exception ex)
        {
            return (false, $"PIN login error: {ex.Message}");
        }
    }

    public void LockApp()
    {
        if (!IsAuthenticated) return;
        IsLocked = true;
        NotifyStateChanged();
    }

    public async Task<(bool Success, string Message)> UnlockWithPinAsync(string pin)
    {
        try
        {
            if (!IsAuthenticated)
                return (false, "No active session.");

            using var db = await _dbFactory.CreateDbContextAsync();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == CurrentUsername);

            if (user is null || !PasswordHasher.Verify(pin.Trim(), user.PinHash))
                return (false, "Incorrect PIN. Please try again.");

            IsLocked = false;
            NotifyStateChanged();
            return (true, "Session resumed.");
        }
        catch (Exception ex)
        {
            return (false, $"Unlock error: {ex.Message}");
        }
    }

    public void Logout()
    {
        IsAuthenticated = false;
        IsLocked = false;
        CurrentUsername = string.Empty;
        NotifyStateChanged();
    }

    public async Task<string> GetSecurityQuestionAsync(string username)
    {
        await EnsureInitializedAsync();
        using var db = await _dbFactory.CreateDbContextAsync();

        var user = string.IsNullOrWhiteSpace(username)
            ? await db.Users.FirstOrDefaultAsync()
            : await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());

        return user?.SecurityQuestion ?? "What is the name of your college?";
    }

    public async Task<(bool Success, string Message)> RecoverAndResetAsync(
        string username,
        string securityAnswer,
        string newPassword,
        string newPin)
    {
        try
        {
            await EnsureInitializedAsync();

            if (string.IsNullOrWhiteSpace(securityAnswer))
                return (false, "Please enter your recovery answer.");

            if (newPassword.Length < 6)
                return (false, "New password must be at least 6 characters.");

            if (newPin.Length < 4 || newPin.Length > 6 || !newPin.All(char.IsDigit))
                return (false, "PIN must be 4 to 6 digits.");

            using var db = await _dbFactory.CreateDbContextAsync();
            var user = string.IsNullOrWhiteSpace(username)
                ? await db.Users.FirstOrDefaultAsync()
                : await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());

            if (user is null)
                return (false, "Account not found.");

            string normalizedAnswer = securityAnswer.Trim().ToLowerInvariant();
            if (!PasswordHasher.Verify(normalizedAnswer, user.SecurityAnswerHash))
                return (false, "Security answer does not match.");

            user.PasswordHash = PasswordHasher.Hash(newPassword);
            user.PinHash = PasswordHasher.Hash(newPin);
            user.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
            return (true, "Password and PIN reset successfully. You can now sign in.");
        }
        catch (Exception ex)
        {
            return (false, $"Recovery failed: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> ChangeCredentialsAsync(
        string currentPassword,
        string newPassword,
        string newPin)
    {
        try
        {
            if (!IsAuthenticated)
                return (false, "You must be logged in.");

            if (newPassword.Length < 6)
                return (false, "New password must be at least 6 characters.");

            if (newPin.Length < 4 || newPin.Length > 6 || !newPin.All(char.IsDigit))
                return (false, "PIN must be 4 to 6 digits.");

            using var db = await _dbFactory.CreateDbContextAsync();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == CurrentUsername);

            if (user is null || !PasswordHasher.Verify(currentPassword, user.PasswordHash))
                return (false, "Current password is incorrect.");

            user.PasswordHash = PasswordHasher.Hash(newPassword);
            user.PinHash = PasswordHasher.Hash(newPin);
            user.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
            return (true, "Password and PIN updated successfully.");
        }
        catch (Exception ex)
        {
            return (false, $"Update failed: {ex.Message}");
        }
    }

    private void NotifyStateChanged() => OnAuthStateChanged?.Invoke();
}