using SnakeCourse.Logic;
using Cell=SnakeCourse.Logic.Cell;

namespace SnakeCourse;
// Windows-only controlled test harness. It is inactive unless SNAKE_COURSE_QA_DIR is configured.
internal static class Preview
{
#if WINDOWS
    internal static string? Dir=>Environment.GetEnvironmentVariable("SNAKE_COURSE_QA_DIR");
    internal static void Attach(Window window,MainPage page)
    {
        if(string.IsNullOrWhiteSpace(Dir))return;
        window.Width=472;window.Height=818;window.X=-12000;window.Y=-12000;
        page.Loaded+=async(_,_)=>{
            string log=System.IO.Path.Combine(Dir!,"windows-smoke.txt");
            void Check(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText(log,"PASS "+name+Environment.NewLine);}
            async Task Click(string id)
            {
                if(page.Actions[id] is not {IsEnabled:true,IsVisible:true} b || b.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Button native)
                    throw new Exception("Unavailable native button "+id);
                var peer=new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(native);
                var invoke=(Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke);
                invoke.Invoke();await Task.Delay(60);
            }
            async Task Step(int n)
            {
                var watch=System.Diagnostics.Stopwatch.StartNew();
                while(page.Current.Steps<n&&watch.ElapsedMilliseconds<3100)await Task.Delay(20);
                if(page.Current.Steps!=n)throw new Exception($"Expected timer step {n}, observed {page.Current.Steps}");
            }
            try
            {
                await Task.Delay(750);
                File.WriteAllText(log,"Windows x64: WinUI native actions + real dispatcher timer"+Environment.NewLine);
                Check(!page.Running&&page.Current.Body.Count==3,"ready screen not moving before Start");await Capture(page,"01-ready.png");
                var watch=System.Diagnostics.Stopwatch.StartNew();
                await Click("start");Check(page.Running&&page.Interval==TimeSpan.FromSeconds(1)&&page.Current.Steps==0,"native Start enables a one-second timer but no immediate movement");
                await Step(1);Check(watch.ElapsedMilliseconds>=850&&watch.ElapsedMilliseconds<2800&&page.Current.Head==new Cell(8,6),"real timer moves one cell after approximately one second");
                Check(page.Current.Score==10&&page.Current.Body.Count==4,"fruit increases length and score");
                await Click("Left");Check(page.Current.Chosen==Direction.Right&&page.Status.Contains("180"),"native Left cannot reverse the previous Right step");
                await Step(2);Check(page.Current.Head==new Cell(9,6),"direction persists without pressing the button again");
                await Click("Up");await Click("Left");
                Check(page.Current.Chosen==Direction.Up,"quick second key cannot sneak in a reverse move");
                await Step(3);Check(page.Current.Head==new Cell(9,5),"native Up changes the next timed move");
                await Step(4);Check(page.Current.Head==new Cell(9,4),"Up remains selected on the following timed move");
                await Click("Left");await Step(5);Check(page.Current.Head==new Cell(8,4),"native Left makes a legal turn from Up");
                await Step(6);await Click("Down");await Step(7);Check(page.Current.Head==new Cell(7,5),"native Down makes a legal turn from Left");
                await Click("Right");await Step(8);Check(page.Current.Head==new Cell(8,5),"native Right makes a legal turn from Down");
                await Capture(page,"02-playing.png");
                await Click("pause");int step=page.Current.Steps;await Task.Delay(1150);
                Check(!page.Running&&page.Current.Steps==step,"native Pause stops real timer");await Capture(page,"03-paused.png");
                await Click("pause");Check(page.Running,"native Resume starts the timer again");
                await Click("start");Check(page.Current.Score==0&&page.Current.Steps==0&&page.Current.Body.Count==3,"native New Game resets board and score");
                page.Suspend();
            }
            catch(Exception e){File.AppendAllText(log,"FAIL "+e+Environment.NewLine);}
            finally{Application.Current?.Quit();}
        };
    }
    static async Task Capture(MainPage page,string name)
    {
        if(page.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement view)throw new Exception("View unavailable");
        var bmp=new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();await bmp.RenderAsync(view);
        if(bmp.PixelWidth<=0||bmp.PixelHeight<=0)throw new Exception("Invalid render bounds");
        var pixels=await bmp.GetPixelsAsync();byte[] raw=new byte[pixels.Length];
        using(var data=Windows.Storage.Streams.DataReader.FromBuffer(pixels))data.ReadBytes(raw);
        var folder=await Windows.Storage.StorageFolder.GetFolderFromPathAsync(Dir!);
        var file=await folder.CreateFileAsync(name,Windows.Storage.CreationCollisionOption.ReplaceExisting);
        using var s=await file.OpenAsync(Windows.Storage.FileAccessMode.ReadWrite);
        var encoder=await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId,s);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,(uint)bmp.PixelWidth,(uint)bmp.PixelHeight,96,96,raw);await encoder.FlushAsync();
    }
#else
    internal static string? Dir=>null;
    internal static void Attach(Window window,MainPage page){}
#endif
}
