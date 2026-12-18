using AstroTool.Core.Services;
using AstroTool.Services;
using Microsoft.Extensions.Logging;

namespace AstroTool;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		AppLog.Info("MauiProgram.CreateMauiApp: start");
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
			});

		AppLog.Info("MauiProgram.CreateMauiApp: adding blazor webview");
		builder.Services.AddMauiBlazorWebView();

		// Register astronomy services
		builder.Services.AddSingleton<AstronomyService>();
		builder.Services.AddSingleton<LocationService>();
		builder.Services.AddSingleton<SensorService>();
		builder.Services.AddSingleton<SkySettings>();
		builder.Services.AddSingleton<AlertService>();
		builder.Services.AddSingleton<MeasurementStore>();
		builder.Services.AddSingleton<SightlinePhotoService>();
		builder.Services.AddSingleton<BackupService>();
		builder.Services.AddSingleton<TerrainService>();
		builder.Services.AddSingleton<SurveyService>();
		builder.Services.AddSingleton<DeepLookService>();
		builder.Services.AddScoped<UiActions>();   // scoped: uses the web view's NavigationManager
		builder.Services.AddScoped<TourService>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		SkySettings.RestoreDeltaTModel(); // process-wide; before anything computes a position
		AstroTool.Core.Sky.SkyEngine.DeferSlowPluto = true; // first frame before year 0 doesn't wait for Pluto's integration
		var app = builder.Build();
		AppLog.Info("MauiProgram.CreateMauiApp: built");
		AstroTool.Services.PerfLog.Mark("mauiBuilt");
		return app;
	}
}
