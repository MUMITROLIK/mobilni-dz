using System.Globalization;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Storage;
using Daybook.Logic;
using Attachment = Daybook.Logic.Attachment;

namespace Daybook;
static class Ui
{
    internal static readonly Color Ink=Color.FromArgb("#262136"), Accent=Color.FromArgb("#53417E"), Paper=Color.FromArgb("#F7F5FA"), Pale=Color.FromArgb("#E9E2F3");
    internal static readonly CultureInfo Uk=CultureInfo.GetCultureInfo("uk-UA");
    internal static Label Text(string text,double size=15,bool bold=false)=>new(){Text=text,TextColor=Ink,FontSize=size,FontAttributes=bold?FontAttributes.Bold:FontAttributes.None};
    internal static Button Btn(string name,Func<Task> run,bool secondary=false){
        var b=new Button{Text=name,FontSize=14,Padding=new Thickness(10,4),MinimumHeightRequest=44,CornerRadius=10,
            BackgroundColor=secondary?Pale:Accent,TextColor=secondary?Ink:Colors.White};
        b.Clicked+=async(_,_)=>{if(!b.IsEnabled)return;b.IsEnabled=false;try{await run();}finally{b.IsEnabled=true;}};return b;}
    internal static Button Btn(string name,Action run,bool secondary=false)=>Btn(name,()=>{run();return Task.CompletedTask;},secondary);
    internal static Border Card(params View[] views){
        var s=new VerticalStackLayout{Spacing=6};foreach(var v in views)s.Add(v);
        return new(){Stroke=Color.FromArgb("#DAD2E5"),StrokeThickness=1,StrokeShape=new RoundRectangle{CornerRadius=12},Content=s,Padding=12,BackgroundColor=Colors.White};}
    internal static string Date(DateOnly x)=>x.ToString("dd.MM.yyyy",Uk);
    internal static string Day(DateOnly x)=>Uk.TextInfo.ToTitleCase(x.ToString("dddd",Uk));
    internal static string Time(TimeOnly x)=>x.ToString("HH:mm",CultureInfo.InvariantCulture);
    internal static Microsoft.Maui.Controls.Entry Input(string value="",int max=100, bool secret=false)=>new(){Text=value,MaxLength=max,IsPassword=secret,TextColor=Ink,BackgroundColor=Colors.White};
    internal static Picker Pick(IEnumerable<string> values,int selected){
        var p=new Picker{TextColor=Ink,BackgroundColor=Colors.White};foreach(var v in values)p.Items.Add(v);p.SelectedIndex=selected;return p;}
    internal static DatePicker DateField(DateOnly d)=>new(){Date=d.ToDateTime(TimeOnly.MinValue),Format="dd.MM.yyyy",TextColor=Ink,BackgroundColor=Colors.White};
    internal static TimePicker TimeField(TimeOnly time)=>new(){Time=time.ToTimeSpan(),Format="HH:mm",TextColor=Ink,BackgroundColor=Colors.White};
    internal static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    internal static void Field(VerticalStackLayout col,string name,View input){col.Add(Text(name,13,true));col.Add(input);SemanticProperties.SetDescription(input,name);}
}
public class MainPage : ContentPage
{
    internal readonly Journal Journal=new(System.IO.Path.Combine(Preview.Dir??FileSystem.Current.AppDataDirectory,"school-diary-v2.json"));
    readonly VerticalStackLayout body=new(){Spacing=8};
    readonly Label title=Ui.Text("ДЗ",24,true);
    readonly Grid tabBar=new(){ColumnSpacing=5,RowSpacing=5};
    readonly Button adminButton;
    string active="homework", studentId=Journal.Students[0].Id;
    readonly string? loadError;
    public MainPage(){
        Title="Електронний щоденник";BackgroundColor=Ui.Paper;
        Journal.TryLoad(out loadError);
        adminButton=Ui.Btn("Адмінка",async()=>await Access());
        var col=new VerticalStackLayout{Padding=new Thickness(17,16),Spacing=10,MaximumWidthRequest=680,
            Children={Ui.Text("ЕЛЕКТРОННИЙ ЩОДЕННИК  /  .NET MAUI",12,true),Ui.Text("День за днем",33,true),Ui.Text("Демонстраційний режим · локальні дані",13),tabBar,title,body,adminButton}};
        Content=new ScrollView{Content=col};Select(active);
    }
    internal void Select(string key)
    {
        active=key;
        string[] ids=["homework","schedule","contacts","scores"], labels=["ДЗ","Розклад","Контакти","Успішність"];
        title.Text=labels[Array.IndexOf(ids,key)];
        tabBar.Children.Clear();tabBar.ColumnDefinitions.Clear();tabBar.RowDefinitions.Clear();
        for(int i=0;i<2;i++){tabBar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));tabBar.RowDefinitions.Add(new RowDefinition(GridLength.Auto));}
        for(int i=0;i<ids.Length;i++){var id=ids[i];var b=Ui.Btn(labels[i],()=>Select(id),id!=key);SemanticProperties.SetDescription(b,labels[i]);tabBar.Add(b,i%2,i/2);}
        Draw();
    }
    void Draw()
    {
        body.Children.Clear();adminButton.IsVisible=loadError is null;
        if(loadError is not null){body.Add(Ui.Card(Ui.Text("Сховище потребує відновлення",18,true),Ui.Text(loadError)));return;}
        switch(active){
            case "homework":
                foreach(var h in Journal.Work()){
                    var box=new VerticalStackLayout{Spacing=6,Children={Ui.Text(h.Subject+"  ·  до "+Ui.Date(h.Due),13,true),Ui.Text(h.Title,20,true),Ui.Text(h.Detail)}};
                    if(h.Link is {} url)box.Add(Ui.Btn("Відкрити посилання",async()=>await OpenLink(url),true));
                    if(h.File is {} f)box.Add(Ui.Btn("Файл: "+f.Name,async()=>await OpenFile(h.Id,f),true));
                    body.Add(Ui.Card(box));
                } break;
            case "schedule":
                foreach(var l in Journal.Schedule())body.Add(Ui.Card(Ui.Text(Ui.Date(l.Day)+"  ·  "+Ui.Day(l.Day)+"  ·  "+Ui.Time(l.Time),13,true),Ui.Text(l.Title,19,true)));
                break;
            case "contacts":
                foreach(var c in Journal.Contacts()){
                    var box=new VerticalStackLayout{Spacing=6,Children={Ui.Text(c.Name,19,true)}};
                    if(c.Phone is {} phone)box.Add(Ui.Text("Телефон: "+phone));
                    if(c.Link is {} link)box.Add(Ui.Btn("Посилання",async()=>await OpenLink(link),true));
                    if(c.Website is {} site)box.Add(Ui.Btn("Вебсайт",async()=>await OpenLink(site),true));
                    body.Add(Ui.Card(box));
                }break;
            case "scores":
                int idx=Array.FindIndex(Journal.Students.ToArray(),s=>s.Id==studentId);
                var select=Ui.Pick(Journal.Students.Select(x=>x.Name),idx);
                SemanticProperties.SetDescription(select,"Навчальний профіль");
                select.SelectedIndexChanged+=(_,_)=>{if(select.SelectedIndex>=0){studentId=Journal.Students[select.SelectedIndex].Id;Draw();}};
                body.Add(Ui.Text("Навчальний профіль",13,true));body.Add(select);
                var scores=Journal.Scores(studentId);
                if(scores.Length==0)body.Add(Ui.Text("Для цього профілю оцінок і тестів ще немає."));
                foreach(var s in scores)body.Add(Ui.Card(Ui.Text(s.Subject+"  ·  "+Ui.Date(s.Day),13,true),Ui.Text(s.Title,19,true),
                    Ui.Text((s.Kind==ScoreKind.Test?"Тест":"Оцінка")+$": {s.Points}/{s.Maximum}",17,true)));
                break;
        }
        if(body.Children.Count==0)body.Add(Ui.Text("Записів поки немає."));
    }
    async Task Access(){
        if(!Journal.CanWrite)return;
        await Navigation.PushModalAsync(new AccessPage(Journal,Draw,Navigation));
    }
    internal string ReadVisible()=>string.Join("\n",Walk(body).OfType<Label>().Select(l=>l.Text));
    static IEnumerable<View> Walk(View v){
        yield return v;
        if(v is Layout l)foreach(var x in l.Children.OfType<View>())foreach(var c in Walk(x))yield return c;
        if(v is Border {Content:{} c2})foreach(var c in Walk(c2))yield return c;
    }
    async Task OpenLink(string link){
        try{if(!await Launcher.Default.OpenAsync(new Uri(link)))throw new InvalidOperationException("Немає застосунку для цього посилання.");}
        catch(Exception ex){await DisplayAlert("Не вдалося відкрити посилання",ex.Message,"Закрити");}
    }
    async Task OpenFile(Guid id,Attachment f){
        try{
            string ext=System.IO.Path.GetExtension(f.Name).ToLowerInvariant();
            if(new[]{".exe",".msi",".bat",".cmd",".ps1",".lnk",".scr",".com",".vbs",".js",".hta",".reg",".url",".sh",".dll",".apk"}.Contains(ext))
                throw new InvalidOperationException("Запуск виконуваних вкладень заблоковано.");
            string dir=System.IO.Path.Combine(FileSystem.Current.CacheDirectory,"study-handouts",id.ToString("N"));
            Directory.CreateDirectory(dir);string p=System.IO.Path.Combine(dir,f.Name);await File.WriteAllBytesAsync(p,f.Bytes);
            if(!await Launcher.Default.OpenAsync(new OpenFileRequest(f.Name,new ReadOnlyFile(p))))throw new InvalidOperationException("Для цього типу файла немає програми.");
        }catch(Exception ex){await DisplayAlert("Не вдалося відкрити файл",ex.Message,"Закрити");}
    }
}
sealed class AccessPage : ContentPage
{
    internal AccessPage(Journal j,Action refreshed,INavigation nav)
    {
        bool setup=!j.HasPassword; Title="Вхід до адмінки";BackgroundColor=Ui.Paper;
        var phrase=Ui.Input("",128,true);var again=Ui.Input("",128,true);
        var col=new VerticalStackLayout{Spacing=10,Padding=18,MaximumWidthRequest=580,
            Children={Ui.Text("Адмінка",30,true),Ui.Text(setup?"Перший запуск: створіть локальний пароль.":"Введіть локальний пароль адміністратора.",17),
            Ui.Text("Демонстраційний захист на цьому пристрої. Не використовуйте пароль від інших сервісів.",13)}};
        Ui.Field(col,"Пароль (від 8 символів)",phrase);if(setup)Ui.Field(col,"Повторіть пароль",again);
        var status=Ui.Text("");col.Add(status);
        col.Add(Ui.Btn(setup?"Створити пароль і ввійти":"Увійти",async()=>{
            try{
                if(setup&&phrase.Text!=again.Text)throw new ArgumentException("Паролі не збігаються.");
                Guid? key=setup?j.SetInitialPassword(phrase.Text??""):j.SignIn(phrase.Text??"");
                if(key is null){status.Text="Неправильний пароль.";return;}
                phrase.Text="";again.Text="";
                await nav.PopModalAsync(false);
                await nav.PushModalAsync(new AdminPage(j,key.Value,refreshed),false);
            }catch(Exception ex){status.Text=ex.Message;}
        }));col.Add(Ui.Btn("До щоденника",async()=>await Navigation.PopModalAsync(),true));
        Content=new ScrollView{Content=col};
    }
}
