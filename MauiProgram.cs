using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SGMS.Data;
using SGMS.Services;
using SGMS.Services.Interfaces;

namespace SGMS;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
			});

		builder.Services.AddMauiBlazorWebView();

		// Local SQLite database inside the app's persistent data directory
		string dbPath = Path.Combine(FileSystem.AppDataDirectory, "sgms.db");
		builder.Services.AddDbContextFactory<AppDbContext>(options =>
			options.UseSqlite($"Data Source={dbPath}"));

		// Register application services
		builder.Services.AddSingleton<IAuthService, AuthService>();
		builder.Services.AddSingleton<IStudentService, StudentService>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
