namespace SnakeCourse;
public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}
public class App : Application
{
    protected override Window CreateWindow(IActivationState? state)
    {
        var page = new MainPage();
        var window = new Window(page);
        window.Stopped += (_, _) => page.Suspend();
        Preview.Attach(window, page);
        return window;
    }
}
