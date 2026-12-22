namespace AstroTool;

using AstroTool.Services;
using Microsoft.AspNetCore.Components.WebView.Maui;

public partial class MainPage : ContentPage
{
	public MainPage()
	{
		AppLog.Info("MainPage: ctor start");
		InitializeComponent();
		// Android 15+ draws apps edge to edge and MAUI 10 pages default to that: the web view ran under the status
		// and navigation bars, hiding the bottom tabs behind the back/home buttons. Keep the page inside the bars
		// (and the notch); the keyboard is left to the web view as before. The padding shows the nav bar colour.
		// In full screen (bars hidden) the page runs edge to edge instead, so the sky is drawn under the camera cutout
		// too; the page keeps its controls clear of the cutout itself (ScreenSettings.Insets).
		ApplyScreen();
		ScreenSettings.Changed += () => MainThread.BeginInvokeOnMainThread(ApplyScreen);
		NightVision.Changed += () => MainThread.BeginInvokeOnMainThread(ApplyScreen);
#if WINDOWS
		// No white flash while the web view starts: its own background before the page has drawn anything.
		Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", "FF000510");
#endif

		try
		{
			AppLog.Info("MainPage: creating BlazorWebView");
			var blazorWebView = new BlazorWebView
			{
				HostPage = "wwwroot/index.html"
			};

#if ANDROID
			// The live sky's camera view: let the page open the back camera (after the Android permission is granted).
			blazorWebView.BlazorWebViewInitialized += (_, e) =>
			{
				CameraSupport.Attach(e.WebView);
				// No white flash while the page loads: the web view's own background, before any CSS has arrived.
				e.WebView.SetBackgroundColor(Android.Graphics.Color.Black);
			};
#endif
			blazorWebView.RootComponents.Add(new RootComponent
			{
				Selector = "#app",
				ComponentType = typeof(Components.Routes)
			});

			Content = blazorWebView;
			AppLog.Info("MainPage: content assigned");
		}
		catch (Exception ex)
		{
			AppLog.Info($"MainPage: failed {ex.GetType().Name} {ex.Message}");
			var hresult = $"0x{ex.HResult:X8}";
			Content = new ScrollView
			{
				Content = new VerticalStackLayout
				{
					Padding = new Thickness(24),
					Spacing = 12,
					Children =
					{
						new Label
						{
							Text = "Unable to initialize embedded web view",
							FontSize = 22,
							FontAttributes = FontAttributes.Bold
						},
						new Label
						{
							Text =
								"Install or repair Microsoft Edge WebView2 Runtime and relaunch AstroTool.\n" +
								"Download: https://go.microsoft.com/fwlink/p/?LinkId=2124703\n\n" +
								$"Error: {ex.GetType().Name} ({hresult})\n{ex.Message}",
							LineBreakMode = LineBreakMode.WordWrap
						}
					}
				}
			};
		}
	}

	/// <summary>Edge to edge while full screen (Android), inside the bars and the cutout otherwise; a black page
	/// behind the bars in night vision, the app's dark blue otherwise.</summary>
	private void ApplyScreen()
	{
		SafeAreaEdges = new SafeAreaEdges(ScreenSettings.EdgeToEdge ? SafeAreaRegions.None : SafeAreaRegions.Container);
		BackgroundColor = NightVision.Enabled ? Colors.Black : Color.FromArgb("#070d1a");
	}
}
