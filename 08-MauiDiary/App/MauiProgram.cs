namespace Daybook;
public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}
public class App : Application
{
    protected override Window CreateWindow(IActivationState? state) {
        var page=Preview.Start(new MainPage()); var window=new Window(page); Preview.Attach(window,page); return window;
    }
}
