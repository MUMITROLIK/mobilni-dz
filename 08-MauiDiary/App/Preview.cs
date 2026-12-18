using Daybook.Logic;
namespace Daybook;
// Optional capture and smoke tests, isolated from normal app storage.
internal static class Preview
{
#if WINDOWS
    internal static string? Dir => Environment.GetEnvironmentVariable("STUDY_PREVIEW_DIR");
    static string Mode => Environment.GetEnvironmentVariable("STUDY_PREVIEW_VIEW") ?? "homework";
    internal static ContentPage Start(MainPage page)
    {
        if(string.IsNullOrWhiteSpace(Dir))return page;
        try{
            if(Mode=="broken"){
                if(page.Journal.CanWrite||!page.ReadVisible().Contains("Вихідний файл не змінено"))throw new Exception("Recovery warning not displayed");
                return page;
            }
            if(Mode=="admin") {
                var j=page.Journal; const string secret="Study dry run 2026";
                var key=j.HasPassword?j.SignIn(secret)!.Value:j.SetInitialPassword(secret);j.SignOut(key);
                if(j.SignIn("incorrect")!=null)throw new Exception("Incorrect password allowed");
                var logged=j.SignIn(secret)??throw new Exception("Admin login failed");
                return new AdminPage(j,logged,()=>{});
            }
            if(Mode=="login")return new AccessPage(page.Journal,()=>{},page.Navigation);
            if(Mode=="publish"){
                var j=page.Journal; const string secret="Study dry run 2026";
                var key=j.HasPassword?j.SignIn(secret)!.Value:j.SetInitialPassword(secret);
                byte[] imported=AdminPage.ReadAttachment(new MemoryStream([1,2,3])).GetAwaiter().GetResult();
                j.Save(key,new Homework(Guid.NewGuid(),"QA","ДЗ після публікації",new(2026,11,7),"Демонстрація",null,new Attachment("test.txt",imported)));
                j.Save(key,new Lesson(Guid.NewGuid(),new(2026,11,9),new(13,15),"Перенесене заняття"));
                j.Save(key,new Score(Guid.NewGuid(),"student-a",new(2026,11,9),"QA","Результат після публікації",ScoreKind.Test,9,10));
                page.Select("schedule");
                if(!page.ReadVisible().Contains("Перенесене заняття")||!page.ReadVisible().Contains("13:15")||!page.ReadVisible().Contains("Понеділок"))throw new Exception("Schedule not refreshed");
                page.Select("scores");if(!page.ReadVisible().Contains("Результат після публікації"))throw new Exception("Scores not refreshed");
                page.Select("homework");if(!page.ReadVisible().Contains("ДЗ після публікації"))throw new Exception("Homework not refreshed");
                j.SignOut(key);
                return page;
            }
            page.Select(Mode);return page;
        }catch(Exception e){Record(e);return page;}
    }
    static void Record(Exception e)=>File.WriteAllText(System.IO.Path.Combine(Dir!,"Daybook.error.txt"),e.ToString());
    internal static void Attach(Window window, ContentPage page)
    {
        if(string.IsNullOrWhiteSpace(Dir))return;
        window.Width=472;window.Height=810;window.X=-12000;window.Y=-12000;
        page.Loaded+=async (_,_)=>{
            try{
                await Task.Delay(1300);
                if(page.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement view)throw new Exception("View unavailable");
                var bmp=new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();await bmp.RenderAsync(view);
                if(bmp.PixelWidth<=0||bmp.PixelHeight<=0)throw new Exception("Invalid render bounds");
                var pixels=await bmp.GetPixelsAsync();byte[] raw=new byte[pixels.Length];
                using(var data=Windows.Storage.Streams.DataReader.FromBuffer(pixels))data.ReadBytes(raw);
                var folder=await Windows.Storage.StorageFolder.GetFolderFromPathAsync(Dir!);
                var file=await folder.CreateFileAsync("Daybook.png",Windows.Storage.CreationCollisionOption.ReplaceExisting);
                using(var s=await file.OpenAsync(Windows.Storage.FileAccessMode.ReadWrite)){
                    var encoder=await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId,s);
                    encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,(uint)bmp.PixelWidth,(uint)bmp.PixelHeight,96,96,raw);await encoder.FlushAsync();
                }
            }catch(Exception e){Record(e);}
            finally{Application.Current?.Quit();}
        };
    }
#else
    internal static string? Dir=>null;
    internal static ContentPage Start(MainPage page)=>page;
    internal static void Attach(Window window,ContentPage page){}
#endif
}
