namespace AstroTool;

public partial class App : Application
{
	public App()
	{
		AppLog.Info("AstroTool.App: ctor");
		InitializeComponent();
		// Always dark, whatever the phone's own setting: the pickers the web view opens as system dialogs (lists,
		// dates, times) and other system pop-ups follow the app's theme, and a white one at night spoils dark
		// adaptation. The page itself is dark in either case.
		UserAppTheme = AppTheme.Dark;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		AppLog.Info("AstroTool.App: CreateWindow start");
		try
		{
			var window = new Window(new MainPage()) { Title = "AstroTool" };
			// Record performance: write what has been gathered when the app goes to the background (before it may be closed).
			window.Stopped += (_, _) => AstroTool.Services.PerfLog.RaiseStopping();
			AppLog.Info("AstroTool.App: CreateWindow success");
			return window;
		}
		catch (Exception ex)
		{
			AppLog.Info($"AstroTool.App: CreateWindow failed: {ex.GetType().Name} {ex.Message}");
			return new Window(CreateStartupErrorPage(ex)) { Title = "AstroTool" };
		}
	}

	private static Page CreateStartupErrorPage(Exception ex)
	{
		var hresult = $"0x{ex.HResult:X8}";
		var details =
			"AstroTool could not initialize the embedded web view.\n\n" +
			"This commonly happens when required WebView runtime components are missing on the machine.\n\n" +
			"Install or repair Microsoft Edge WebView2 Runtime, then relaunch the app.\n" +
			"Download: https://go.microsoft.com/fwlink/p/?LinkId=2124703\n\n" +
			$"Error: {ex.GetType().Name} ({hresult})\n" +
			ex.Message;

		return new ContentPage
		{
			Padding = new Thickness(24),
			Content = new ScrollView
			{
				Content = new VerticalStackLayout
				{
					Spacing = 12,
					Children =
					{
						new Label
						{
							Text = "Startup Issue",
							FontSize = 24,
							FontAttributes = FontAttributes.Bold
						},
						new Label
						{
							Text = details,
							LineBreakMode = LineBreakMode.WordWrap
						}
					}
				}
			}
		};
	}
}
