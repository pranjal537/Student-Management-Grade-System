namespace SGMS.Services.Interfaces;

public interface IAuthService
{
    bool IsAuthenticated { get; }
    bool IsLocked { get; }
    string CurrentUsername { get; }

    event Action? OnAuthStateChanged;

    Task EnsureInitializedAsync();
    Task<(bool Success, string Message)> LoginWithPasswordAsync(string username, string password);
    Task<(bool Success, string Message)> LoginWithPinAsync(string pin);
    void LockApp();
    Task<(bool Success, string Message)> UnlockWithPinAsync(string pin);
    void Logout();
    Task<string> GetSecurityQuestionAsync(string username);
    Task<(bool Success, string Message)> RecoverAndResetAsync(
        string username,
        string securityAnswer,
        string newPassword,
        string newPin);
    Task<(bool Success, string Message)> ChangeCredentialsAsync(
        string currentPassword,
        string newPassword,
        string newPin);
}