using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Dispatching;
using SnakeCourse.Logic;
using Cell=SnakeCourse.Logic.Cell;

namespace SnakeCourse;
public sealed class MainPage : ContentPage
{
    const int Columns=14,Rows=12;
    static readonly Color Bg=Color.FromArgb("#0C2425"),Fg=Color.FromArgb("#ECFFF1"),Muted=Color.FromArgb("#A7C9BA"),
        Panel=Color.FromArgb("#173839"),Green=Color.FromArgb("#9AEBB6"),FruitColor=Color.FromArgb("#FFC97B"),
        BoardBg=Color.FromArgb("#102E2E"),Dot=Color.FromArgb("#76958A");
    readonly Label[] cells=new Label[Columns*Rows];
    readonly Label score=LabelOf("0",24,true), size=LabelOf("3",24,true), direction=LabelOf("→",24,true);
    readonly Label status=LabelOf("Натисни «Почати», щоб запустити таймер.",14);
    readonly Grid board=new(){ColumnSpacing=0,RowSpacing=0,HeightRequest=290,HorizontalOptions=LayoutOptions.Center,BackgroundColor=BoardBg};
    readonly Picker tempo=new(){Title="Швидкість",TitleColor=Muted,TextColor=Fg,BackgroundColor=Panel,HorizontalOptions=LayoutOptions.Fill};
    readonly IDispatcherTimer timer;
    readonly Button start,pause;
    Snake game;
    internal Dictionary<string,Button> Actions {get;} = new(StringComparer.Ordinal);
    internal Snake Current=>game;
    internal bool Running=>timer.IsRunning;
    internal string Status=>status.Text;
    internal TimeSpan Interval=>timer.Interval;

    static Label LabelOf(string text,double font,bool bold=false,Color? color=null)=>new()
    {Text=text,FontSize=font,FontAttributes=bold?FontAttributes.Bold:FontAttributes.None,TextColor=color??Fg};

    public MainPage()
    {
        Title="Змійка";BackgroundColor=Bg;
        game=CreateGame();
        timer=Dispatcher.CreateTimer();timer.IsRepeating=true;timer.Tick+=(_,_)=>Advance();
        for(int x=0;x<Columns;x++)board.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for(int y=0;y<Rows;y++)board.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        for(int i=0;i<cells.Length;i++)
        {
            var c=new Label
            {
                FontSize=16,FontAttributes=FontAttributes.Bold,
                HorizontalTextAlignment=TextAlignment.Center,VerticalTextAlignment=TextAlignment.Center,
                Margin=0,Padding=0,LineBreakMode=LineBreakMode.NoWrap,
            };
            cells[i]=c;board.Add(c,i%Columns,i/Columns);
        }
        var stats=new Grid{ColumnSpacing=8};
        foreach(var (label,v,index) in new[]{("ОЧКИ",score,0),("ДОВЖИНА",size,1),("НАПРЯМОК",direction,2)})
        {
            stats.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var block=new VerticalStackLayout{Spacing=2,Children={LabelOf(label,11,true,Muted),v}};
            stats.Add(new Border{Padding=new Thickness(10,6),StrokeThickness=0,StrokeShape=new RoundRectangle{CornerRadius=9},BackgroundColor=Panel,Content=block},index,0);
        }
        var arrows=new Grid{ColumnSpacing=8};
        foreach(var (d,label,col) in new[]{(Direction.Left,"Ліворуч",0),(Direction.Up,"Угору",1),(Direction.Down,"Униз",2),(Direction.Right,"Праворуч",3)})
        {
            arrows.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            arrows.Add(Btn(d.ToString(),Arrow(d),()=>Choose(d),label),col,0);
        }
        tempo.ItemsSource=new[]{"1 секунда","2 секунди","3 секунди"};
        tempo.SelectedIndex=0;
        tempo.SelectedIndexChanged+=(_,_)=>{if(tempo.SelectedIndex>=0)timer.Interval=TimeSpan.FromSeconds(tempo.SelectedIndex+1);};
        SemanticProperties.SetDescription(tempo,"Час між кроками");
        timer.Interval=TimeSpan.FromSeconds(1);
        start=Btn("start","Почати",Start,primary:true);
        pause=Btn("pause","Пауза",TogglePause);
        var actions=new Grid{ColumnSpacing=8,ColumnDefinitions={new ColumnDefinition(GridLength.Star),new ColumnDefinition(GridLength.Star)}};
        actions.Add(start,0,0);actions.Add(pause,1,0);
        var frame=new Border{Stroke=Color.FromArgb("#477067"),StrokeThickness=1,Padding=6,BackgroundColor=BoardBg,StrokeShape=new RoundRectangle{CornerRadius=10},Content=board};
        var speedRow=new Grid{ColumnSpacing=10,ColumnDefinitions={new ColumnDefinition(GridLength.Star),new ColumnDefinition(GridLength.Star)}};
        var speedLabel=LabelOf("ЧАС МІЖ КРОКАМИ",11,true,Muted);
        speedLabel.VerticalTextAlignment=TextAlignment.Center;
        speedRow.Add(speedLabel,0,0);speedRow.Add(tempo,1,0);
        var column=new VerticalStackLayout
        {
            Spacing=8,Padding=new Thickness(16,12),MaximumWidthRequest=495,
            Children={
                LabelOf("ІГРОВЕ ПОЛЕ  /  14 × 12",11,true,Green),LabelOf("Змійка",39,true),
                stats,frame,arrows,LabelOf("Збирай ◆. Рух відбувається за таймером.",13,false,Muted),
                speedRow,actions,status,
            }
        };
        column.SizeChanged+=(_,_)=>{
            double w=Math.Min(455,column.Width-46);
            if(w>160){board.WidthRequest=w;board.HeightRequest=w*Rows/Columns;}
        };
        Content=new ScrollView{Content=column};Render();
    }
    Snake CreateGame()=>Preview.Dir is null
        ?new Snake(Columns,Rows)
        :new Snake(Columns,Rows,[new(5,6),new(6,6),new(7,6)],Direction.Right,new(8,6),new Random(73));
    bool started;
    Button Btn(string id,string text,Action click,string? accessible=null,bool primary=false)
    {
        var b=new Button{Text=text,Padding=new Thickness(4),FontSize=primary?15:id is "pause"?15:22,
            TextColor=primary?Bg:Fg,BackgroundColor=primary?Green:Panel,CornerRadius=9,MinimumHeightRequest=44};
        b.Clicked+=(_,_)=>click();
        if(accessible is not null)SemanticProperties.SetDescription(b,accessible);
        Actions.Add(id,b);return b;
    }
    static string Arrow(Direction d)=>d switch{Direction.Left=>"←",Direction.Right=>"→",Direction.Up=>"↑",_=>"↓"};
    void Start()
    {
        timer.Stop();game=CreateGame();started=true;
        status.Text="Гра почалася. Обери напрямок.";
        timer.Start();Render();
    }
    void TogglePause()
    {
        if(!started||game.State!=EndState.InProgress)return;
        if(timer.IsRunning){timer.Stop();status.Text="Пауза. Напрямок збережено.";}
        else{timer.Start();status.Text="Гру продовжено.";}
        Render();
    }
    internal void Suspend()
    {
        if(!timer.IsRunning)return;timer.Stop();status.Text="Пауза.";Render();
    }
    protected override void OnDisappearing(){Suspend();base.OnDisappearing();}
    void Choose(Direction d)
    {
        if(!timer.IsRunning)return;
        status.Text=game.Choose(d)?$"Наступний крок: {Arrow(game.Chosen)}.":"Не можна розвернутися на 180°.";
        Render();
    }
    void Advance()
    {
        int before=game.Score;
        game.Tick();
        if(game.State!=EndState.InProgress)
        {
            timer.Stop();
            status.Text=game.State switch
            {
                EndState.Full=>"Перемога! Усі клітинки заповнено.",
                EndState.Wall=>"Кінець гри: змійка торкнулася межі поля.",
                _=>"Кінець гри: змійка торкнулася свого тіла."
            };
        }
        else status.Text=before<game.Score?"Їжа зібрана: +10 очок.":$"Рух: {Arrow(game.Heading)}.";
        Render();
    }
    void Render()
    {
        score.Text=game.Score.ToString();size.Text=game.Body.Count.ToString();direction.Text=Arrow(game.Chosen);
        var part=game.Body.ToHashSet();
        for(int idx=0;idx<cells.Length;idx++)
        {
            var p=new Cell(idx%Columns,idx/Columns);var c=cells[idx];
            if(p==game.Head){c.Text=Arrow(game.Heading);c.TextColor=Bg;c.BackgroundColor=Green;}
            else if(part.Contains(p)){c.Text="●";c.TextColor=Green;c.BackgroundColor=Panel;}
            else if(p==game.Fruit){c.Text="◆";c.TextColor=FruitColor;c.BackgroundColor=BoardBg;}
            else{c.Text="·";c.TextColor=Dot;c.BackgroundColor=BoardBg;}
        }
        start.Text=started?"Нова гра":"Почати";
        pause.Text=started&&!timer.IsRunning&&game.State==EndState.InProgress?"Продовжити":"Пауза";
        pause.IsEnabled=started&&game.State==EndState.InProgress;
        tempo.IsEnabled=!timer.IsRunning;
        foreach(Direction d in Enum.GetValues<Direction>())Actions[d.ToString()].IsEnabled=timer.IsRunning;
    }
}
