namespace BoxFinder;

// Windows-only acceptance runner. A normal app launch never sets BOXFINDER_QA_DIR.
internal static class Preview
{
#if WINDOWS
    internal static string? Dir=>Environment.GetEnvironmentVariable("BOXFINDER_QA_DIR");
    internal static void Attach(Window window,MainPage page)
    {
        if(string.IsNullOrWhiteSpace(Dir))return;
        window.Width=472;window.Height=818;window.X=-12000;window.Y=-12000;
        page.Loaded+=async(_,_)=>{
            string phase=Environment.GetEnvironmentVariable("BOXFINDER_QA_PHASE")=="restore"?"restore":"play";
            string log=System.IO.Path.Combine(Dir!,"ui-"+phase+".txt");
            void Check(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText(log,"PASS "+name+Environment.NewLine);}
            async Task Click(string id)
            {
                if(!page.Actions.TryGetValue(id,out var b)||!b.IsEnabled||!b.IsVisible||b.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Button native)
                    throw new Exception("Unavailable native button "+id);
                var peer=new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(native);
                var invoke=(Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke);
                invoke.Invoke();await Task.Delay(130);
            }
            const string from="Кабінет › Синя коробка", to="Передпокій › Щоденне";
            try
            {
                await Task.Delay(800);
                File.WriteAllText(log,"Windows x64: real WinUI buttons and local SQLite / "+phase+Environment.NewLine);
                var charger=page.Store.Find("зарядка").Single();
                Check(page.VisibleText.Contains("Пошук")&&page.VisibleText.Contains("Зарядка USB-C"),"app opens on Search with demo inventory");
                await Click("quick");
                Check(page.VisibleText.Contains("Знайдено: 1")&&page.VisibleText.Contains("Зарядка USB-C")&&!page.VisibleText.Contains("Навушники"),"native quick search performs actual Ukrainian query and narrows results");
                if(phase=="play")
                {
                    Check(charger.Location==from&&page.VisibleText.Contains(from),"initial search shows exact cabinet and box");
                    await Capture(page,"01-search.png");
                    await Click("item-"+charger.Id);
                    Check(page.VisibleText.Contains("ЗАРАЗ ЛЕЖИТЬ")&&page.VisibleText.Contains(from)&&page.Actions.ContainsKey("move"),"native result opens item details");
                    await Click("move");
                    Check(page.VisibleText.Contains("Обери нову коробку")&&!page.Actions["move-confirm"].IsEnabled,"move requires an explicit destination");
                    var target=page.Store.Boxes().Single(x=>x.Location==to);
                    await Click("dest-"+target.Id);
                    Check(page.Actions["move-confirm"].IsEnabled&&page.VisibleText.Contains(from),"native destination enables confirmation, no write yet");
                    Check(page.Store.GetItem(charger.Id)!.Location==from&&page.Store.History().Count==0,"selection alone never changes SQLite");
                    await Capture(page,"02-move.png");
                    await Click("move-confirm");
                    Check(page.VisibleText.Contains("Річ переміщено.")&&page.VisibleText.Contains(to),"native moving action displays new path");
                    Check(page.Store.GetItem(charger.Id)!.Location==to&&page.Store.History().Count==1,"same transaction changed actual SQLite and added one event");
                    await Click("tab-history");
                    Check(page.VisibleText.Contains("Було: "+from)&&page.VisibleText.Contains("Стало: "+to),"native History shows both paths from SQLite");
                    await Capture(page,"03-history.png");
                    await Click("tab-rooms");
                    var room=page.Store.Rooms().Single(r=>r.Name=="Передпокій");
                    Check(page.VisibleText.Contains("Передпокій")&&page.Actions.ContainsKey("room-"+room.Id),"native Rooms opens the room list");
                    await Click("room-"+room.Id);
                    Check(page.VisibleText.Contains("Щоденне")&&page.Actions.ContainsKey("box-"+target.Id),"native Room displays its boxes");
                    await Click("box-"+target.Id);
                    Check(page.VisibleText.Contains("Зарядка USB-C")&&page.VisibleText.Contains("Ліхтарик"),"destination box contains the moved item and its original contents");
                }
                else
                {
                    Check(charger.Location==to&&page.VisibleText.Contains(to)&&!page.VisibleText.Contains(from),"fresh process restores the new path and search result");
                    await Capture(page,"04-reopen.png");
                    await Click("tab-history");
                    Check(page.Store.History().Count==1&&page.VisibleText.Contains("Було: "+from)&&page.VisibleText.Contains("Стало: "+to),"fresh process restores a single move event with both paths");
                    var sqlite=File.ReadAllBytes(System.IO.Path.Combine(Dir!,"boxfinder-v1.sqlite3"));
                    Check(System.Text.Encoding.ASCII.GetString(sqlite.AsSpan(0,15))=="SQLite format 3","isolated file is an actual SQLite database");
                }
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
