using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Storage;
using TileLab.Logic;
namespace TileLab;

public sealed class MainPage : ContentPage
{
    static Color C(string value) => Color.FromArgb(value);
    static Label Ink(string text, double size, string color, bool bold=false) => new() {
        Text=text, FontSize=size, TextColor=C(color), FontAttributes=bold?FontAttributes.Bold:FontAttributes.None
    };
    readonly SaveFile file;
    Board? state;
    bool dirty, busy;
    readonly VerticalStackLayout menu = new(){Spacing=9}, game = new(){Spacing=8};
    readonly Label[] labels = new Label[16];
    readonly Border[] tiles = new Border[16];
    readonly Label score = Ink("",19,"#174D41",true), menuStatus=Ink("",14,"#3B5652"), gameStatus=Ink("",14,"#3B5652");
    readonly Grid board = new(){ColumnSpacing=5, RowSpacing=5, Padding=6, BackgroundColor=C("#ACC6BC"), HorizontalOptions=LayoutOptions.Center};
    internal readonly Dictionary<string,Button> Actions = new();
    internal string? CurrentJson => state?.Encode();
    internal bool InMenu => menu.IsVisible;
    internal bool Saved => !dirty && file.Exists;
    internal string Message => menu.IsVisible ? menuStatus.Text : gameStatus.Text;

    public MainPage()
    {
        Title="2048"; BackgroundColor=C("#F3F8F5");
        file = new SaveFile(Preview.Dir is { } dir ? System.IO.Path.Combine(dir,"test-profile") : System.IO.Path.Combine(FileSystem.Current.AppDataDirectory,"TileLab-v2"));
        var tag=Ink("ЛОГІЧНА ГРА     /     4 × 4",12,"#527668",true);
        tag.CharacterSpacing=1.8;
        var title=Ink("2048",46,"#123E37",true);
        menu.Add(Ink("Головне меню",25,"#123E37",true));
        menu.Add(Ink("З’єднуй однакові плитки й збери 2048.",16,"#476156"));
        menu.Add(Btn("start","Розпочати гру",Start));
        menu.Add(Btn("continue","Продовжити поточну",()=>{ShowGame("Продовжуємо поточну партію.");return Task.CompletedTask;}));
        menu.Add(Btn("save","Зберегти гру",Save));
        menu.Add(Btn("load","Завантажити збережену",Load));
        menu.Add(Btn("exit","Вийти",Exit,secondary:true));
        menu.Add(menuStatus);
        for(int i=0;i<4;i++){board.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));board.RowDefinitions.Add(new RowDefinition(GridLength.Star));}
        for(int i=0;i<16;i++){
            var label=Ink("",24,"#193932",true); label.HorizontalTextAlignment=TextAlignment.Center;
            label.VerticalTextAlignment=TextAlignment.Center; label.InputTransparent=true;
            var tile=new Border{StrokeThickness=0,StrokeShape=new RoundRectangle{CornerRadius=9},Content=label,InputTransparent=true};
            labels[i]=label;tiles[i]=tile;board.Add(tile,i%4,i/4);
        }
        foreach(var (swipe,d) in new[]{(SwipeDirection.Left,Direction.Left),(SwipeDirection.Right,Direction.Right),(SwipeDirection.Up,Direction.Up),(SwipeDirection.Down,Direction.Down)}){
            var gesture=new SwipeGestureRecognizer{Direction=swipe,Threshold=30}; gesture.Swiped+=(_,_)=>{if(!busy)Play(d);}; board.GestureRecognizers.Add(gesture);
        }
        var arrows=new Grid{ColumnSpacing=6};
        int n=0;
        foreach(var (symbol,d,name) in new[]{("←",Direction.Left,"Ліворуч"),("↑",Direction.Up,"Угору"),("↓",Direction.Down,"Униз"),("→",Direction.Right,"Праворуч")}){
            arrows.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var btn=Btn(d.ToString(),symbol,()=>{Play(d); return Task.CompletedTask;});
            btn.FontSize=22; SemanticProperties.SetDescription(btn,name);arrows.Add(btn,n++,0);
        }
        var bar=new Grid{ColumnSpacing=6};
        bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        bar.Add(Btn("menu","До меню",()=>{ShowMenu("Поточна партія залишається в пам’яті.");return Task.CompletedTask;},true),0,0);
        bar.Add(Btn("gameSave","Зберегти гру",Save),1,0);
        game.Add(score);game.Add(board);game.Add(arrows);game.Add(bar);game.Add(gameStatus);
        var col=new VerticalStackLayout{Spacing=5,Padding=new Thickness(18,13),MaximumWidthRequest=510,HorizontalOptions=LayoutOptions.Fill, Children={tag,title,menu,game}};
        Content=new ScrollView{Content=col};
        col.SizeChanged+=(_,_)=>{double s=Math.Min(345,col.Width-36);if(s>60){board.WidthRequest=s;board.HeightRequest=s;}};
        ShowMenu(file.Exists?"Є збережена партія. Її можна завантажити.":"Щоб зіграти вперше, натисни «Розпочати гру».");
    }
    Button Btn(string key,string name,Func<Task> run,bool secondary=false){
        var b=new Button{AutomationId=key,Text=name,BackgroundColor=C(secondary?"#D6E6DD":"#195B4E"),TextColor=secondary?C("#163C34"):Colors.White,CornerRadius=10,MinimumHeightRequest=45};
        b.Clicked+=async (_,_)=>{if(busy)return;busy=true;try{await run();}finally{busy=false;}};Actions[key]=b;return b;
    }
    void ShowMenu(string message) {
        game.IsVisible=false; menu.IsVisible=true; Actions["continue"].IsVisible=state!=null;Actions["save"].IsEnabled=state!=null;
        Actions["load"].IsEnabled=file.Exists;menuStatus.Text=message;
    }
    void ShowGame(string message){if(state==null)return;menu.IsVisible=false;game.IsVisible=true;gameStatus.Text=message;Render();}
    void Note(string message){if(menu.IsVisible)menuStatus.Text=message;else gameStatus.Text=message;}
    async Task<bool> CanReplace() => !dirty || await DisplayAlert("Є незбережені зміни","Замінити поточну партію без збереження?","Замінити","Скасувати");
    async Task Start(){
        if(!await CanReplace())return;
        long best=state?.Best??0;
        if(file.Exists)try{best=Math.Max(best,file.Read().Best);}catch(Exception e) when(Recoverable(e)){}
        state=Board.New(best);dirty=true;ShowGame("Обери стрілку або зсунь плитки свайпом.");
    }
    static bool Recoverable(Exception e)=> e is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException;
    Task Save(){
        if(state==null){Note("Спершу розпочни гру.");return Task.CompletedTask;}
        try{file.Write(state);dirty=false;Actions["load"].IsEnabled=true;Note("Партію збережено: поле, рахунок і рекорд.");}
        catch(Exception e) when(Recoverable(e)){Note("Не вдалося записати файл. Поточна партія залишається відкритою.");}
        return Task.CompletedTask;
    }
    async Task Load(){
        Board candidate;
        try{candidate=file.Read();}
        catch(Exception e) when(Recoverable(e)){Note("Файл недоступний або пошкоджений. Поточну партію не змінено.");return;}
        if(!await CanReplace())return;
        state=candidate;dirty=false;ShowGame("Партію відновлено з файлу.");
    }
    async Task Exit(){
        if(dirty && !await DisplayAlert("Вийти з гри?","Незбережені зміни буде втрачено. Щоб записати партію, повернись до меню.","Вийти","Назад"))return;
        Application.Current?.Quit();
    }
    void Play(Direction d){
        if(state==null)return;bool wasWon=state.Won;
        if(!state.Move(d)){gameStatus.Text=state.Stuck?"Гру завершено: ходів немає.":"У цей бік немає ходу.";return;}
        dirty=true;gameStatus.Text=state.Stuck?"Гру завершено: ходів немає.":!wasWon&&state.Won?"2048! Мету досягнуто. Можна грати далі.":"Хід виконано."; Render();
    }
    void Render(){
        if(state==null)return;
        score.Text=$"Рахунок: {state.Score}     Рекорд: {state.Best}";
        for(int i=0;i<16;i++){int v=state[i/4,i%4];labels[i].Text=v==0?"":v.ToString();labels[i].FontSize=v>=10000?16:v>=1000?20:25;
            labels[i].TextColor=v>=16?Colors.White:C("#193932");
            tiles[i].BackgroundColor=C(v switch{0=>"#CAD9D2",2=>"#F5F4D8",4=>"#F4E4AA",8=>"#EBC37B",16=>"#B26A37",32=>"#A7533D",64=>"#9F403C",128=>"#42765F",256=>"#346956",512=>"#265A53",1024=>"#1D5154",_=>"#183E4B"});
            SemanticProperties.SetDescription(tiles[i],$"Рядок {i/4+1}, стовпець {i%4+1}: "+(v==0?"порожньо":v.ToString()));
        }
    }
#if WINDOWS
    // Isolated UI test fixture only, never enabled in an ordinary run.
    internal void Fixture(int[] cells){if(Preview.Dir==null)throw new InvalidOperationException();state=new Board(new(cells,120,160),new Random(7));dirty=true;ShowGame("Тестове поле: обери напрямок ходу.");}
#endif
}
