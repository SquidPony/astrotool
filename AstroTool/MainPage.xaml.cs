namespace AstroTool;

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
		SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);
		BackgroundColor = Color.FromArgb("#070d1a");

		try
		{
			AppLog.Info("MainPage: creating BlazorWebView");
			var blazorWebView = new BlazorWebView
			{
				HostPage = "wwwroot/index.html"
			};

#if ANDROID
			// The live sky's camera view: let the page open the back camera (after the Android permission is granted).
			blazorWebView.BlazorWebViewInitialized += (_, e) => CameraSupport.Attach(e.WebView);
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
}
