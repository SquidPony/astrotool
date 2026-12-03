using Microsoft.UI.Xaml;

namespace AstroTool.WinUI;

public partial class App : MauiWinUIApplication
{
    static App()
    {
        AppLog.Info("WinUI App: static ctor");
    }

    public App()
    {
        AppLog.Info("WinUI App: ctor start");
        this.InitializeComponent();
        AppLog.Info("WinUI App: ctor end");
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
