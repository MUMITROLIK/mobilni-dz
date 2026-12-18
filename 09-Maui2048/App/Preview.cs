namespace TileLab;

// The Windows report harness invokes real native controls; the normal path never sets TILELAB_V2_QA_DIR.
internal static class Preview
{
#if WINDOWS
    internal static string? Dir => Environment.GetEnvironmentVariable("TILELAB_V2_QA_DIR");
    internal static void Attach(Window window, MainPage page)
    {
        if(string.IsNullOrWhiteSpace(Dir))return;
        window.Width=472;window.Height=800;window.X=-12000;window.Y=-12000;
        page.Loaded+=async (_,_)=>{
            string phase=Environment.GetEnvironmentVariable("TILELAB_V2_QA_PHASE") switch {"restore"=>"restore","corrupt"=>"corrupt",_=>"play"};
            string log=Path.Combine(Dir!,"ui-"+phase+".txt");
            void Check(bool ok,string s){if(!ok)throw new Exception(s); File.AppendAllText(log,"PASS "+s+Environment.NewLine);}
            async Task Click(string id){
                var b=page.Actions[id]; if(!b.IsVisible||!b.IsEnabled||b.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Button native)
                    throw new Exception("Unavailable button: "+id);
                var peer=new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(native);
                var provider=(Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke);
                provider.Invoke();await Task.Delay(250);
            }
            try{
                await Task.Delay(900);
                File.WriteAllText(log,"WinUI native controls / "+phase+Environment.NewLine);
                Check(page.InMenu && page.CurrentJson==null,"launch opens menu, not a random game");
                if(phase=="play"){
                    Check(!page.Actions["save"].IsEnabled && !page.Actions["load"].IsEnabled,"empty test profile: Save and Load disabled");
                    await Click("start"); Check(!page.InMenu && TileLab.Logic.Board.Decode(page.CurrentJson!).Export().Cells.Count(x=>x>0)==2,"Start opens a new game with two tiles");
                    foreach(var (id,i,j,dest) in new[]{("Left",1,3,0),("Right",0,2,3),("Up",4,12,0),("Down",0,8,12)}){
                        int[] cells=new int[16];cells[i]=8;cells[j]=8;page.Fixture(cells);
                        await Click(id);var b=TileLab.Logic.Board.Decode(page.CurrentJson!);
                        Check(b.Export().Cells[dest]==16 && b.Score==136 && b.Export().Cells.Count(x=>x>0)==2,"onscreen "+id+": 8 + 8 merges to 16 at the correct edge and one tile appears");
                    }
                    page.Fixture([4,8,2,0,2,16,4,0,8,32,8,2,0,4,2,0]);
                    string snapshot=page.CurrentJson!;await Click("menu");Check(page.InMenu,"Back to menu does not exit");
                    await Click("save"); Check(page.Saved && page.CurrentJson==snapshot && page.Message.Contains("збережено"),"menu Save writes the live board");
                    await Capture(page,"01-menu.png"); await Click("continue");
                    Check(!page.InMenu && page.CurrentJson==snapshot,"Continue retains the same live board");
                    await Click("Left");await Click("gameSave");Check(page.Saved,"in-game Save replaces checkpoint");
                    File.WriteAllText(Path.Combine(Dir!,"expected.json"),page.CurrentJson!);await Capture(page,"02-game.png");
                    await Click("menu");
                }else if(phase=="restore"){
                    Check(page.Actions["load"].IsEnabled && !page.Actions["save"].IsEnabled,"fresh process sees previous explicit save");
                    await Click("load");
                    Check(!page.InMenu && page.CurrentJson==File.ReadAllText(Path.Combine(Dir!,"expected.json")),"Load restores all sixteen cells, score and record after process restart");
                    await Capture(page,"03-restored.png");await Click("menu");
                }else{
                    await Click("load"); Check(page.InMenu && page.CurrentJson==null && page.Message.Contains("пошкоджений"),"empty checkpoint handled in menu without starting or overwriting");
                    await Click("start");Check(!page.InMenu && page.CurrentJson!=null,"Start works with corrupt checkpoint");
                    await Click("gameSave");Check(page.Saved,"explicit save replaces corrupt checkpoint"); await Click("menu");
                }
                Check(page.InMenu && page.Actions["exit"].IsEnabled,"Exit available on menu");
                File.AppendAllText(log,"INVOKE native Exit; runner verifies clean process termination."+Environment.NewLine);
                await Click("exit");
            }catch(Exception e){File.AppendAllText(log,"FAIL "+e+Environment.NewLine);Application.Current?.Quit();}
        };
    }
    static async Task Capture(MainPage page,string name){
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
