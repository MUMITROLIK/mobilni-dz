using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Storage;
using BoxFinder.Logic;

namespace BoxFinder;
public sealed class MainPage : ContentPage
{
    static readonly Color Bg=Color.FromArgb("#F7F6F0"), Paper=Color.FromArgb("#FFFDF8"), Ink=Color.FromArgb("#1E302C"),
        Muted=Color.FromArgb("#50655E"), Teal=Color.FromArgb("#235C52"), Mint=Color.FromArgb("#DCECE4"), BorderColor=Color.FromArgb("#D9E1D9"),
        AlertColor=Color.FromArgb("#8A3045");
    readonly Inventory store;
    readonly VerticalStackLayout header=new(){Spacing=7}, body=new(){Spacing=9};
    readonly Grid tabs=new(){ColumnSpacing=7};
    readonly Label stateLabel=Text("",13,false,Muted);
    string term="", currentTab="search";
    string? openError;
    public MainPage()
    {
        Title="BoxFinder";BackgroundColor=Bg;
        string folder=Preview.Dir??FileSystem.Current.AppDataDirectory;
        store=new Inventory(System.IO.Path.Combine(folder,"boxfinder-v1.sqlite3"));
        try{store.Initialize();}catch(Exception){openError="Не вдалося відкрити локальну базу. Файл не перезаписано.";}
        for(int i=0;i<3;i++)tabs.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var col=new VerticalStackLayout
        {
            Padding=new Thickness(18,14),Spacing=13,MaximumWidthRequest=680,
            Children={header,tabs,body,stateLabel}
        };
        Content=new ScrollView{Content=col};ShowSearch();
    }
    internal Inventory Store=>store;
    internal Dictionary<string,Button> Actions{get;}=new(StringComparer.Ordinal);
    internal string VisibleText=>string.Join("\n",Tree(body).OfType<Label>().Select(l=>l.Text));
    static IEnumerable<View> Tree(View parent)
    {
        yield return parent;
        if(parent is Layout layout)foreach(var v in layout.Children.OfType<View>())foreach(var child in Tree(v))yield return child;
        if(parent is Border border&&border.Content is View inside)foreach(var child in Tree(inside))yield return child;
    }

    static Label Text(string value,double size=15,bool bold=false,Color? color=null)=>new()
    {Text=value,FontSize=size,FontAttributes=bold?FontAttributes.Bold:FontAttributes.None,TextColor=color??Ink};
    static Border Card(params View[] views)
    {
        var stack=new VerticalStackLayout{Spacing=5};foreach(var v in views)stack.Add(v);
        return new(){Padding=13,Stroke=BorderColor,StrokeThickness=1,StrokeShape=new RoundRectangle{CornerRadius=12},BackgroundColor=Paper,Content=stack};
    }
    Button Button(string id,string text,Action click,bool primary=false)=>Button(id,text,()=>{click();return Task.CompletedTask;},primary);
    Button Button(string id,string text,Func<Task> click,bool primary=false)
    {
        var b=new Button{Text=text,TextColor=primary?Colors.White:Teal,BackgroundColor=primary?Teal:Mint,FontSize=14,
            CornerRadius=9,MinimumHeightRequest=43,Padding=new Thickness(10,5)};
        b.Clicked+=async(_,_)=>{
            if(!b.IsEnabled)return;b.IsEnabled=false;
            try{await click();}catch(Exception ex){await DisplayAlert("Не вдалося",ErrorText(ex),"Закрити");}finally{b.IsEnabled=true;}
        };
        Actions[id]=b;return b;
    }
    static string ErrorText(Exception ex)=>ex is ArgumentException or InvalidOperationException or KeyNotFoundException?ex.Message:
        "Не вдалося прочитати або зберегти зміни в локальній базі.";
    void BuildPage(string tab,string title,string hint)
    {
        currentTab=tab; Actions.Clear();header.Children.Clear();tabs.Children.Clear();body.Children.Clear();
        header.Add(Text("ДОМАШНІЙ КАТАЛОГ  /  ОФЛАЙН",11,true,Teal));
        header.Add(Text("BoxFinder",35,true));header.Add(Text("Знайди, де лежать твої речі",14,false,Muted));
        var nav=new (string,string,Action)[]{("search","Пошук",ShowSearch),("rooms","Кімнати",ShowRooms),("history","Журнал",ShowHistory)};
        for(int i=0;i<nav.Length;i++)
        {
            var (key,label,go)=nav[i];tabs.Add(Button("tab-"+key,label,go,key==currentTab),i,0);
        }
        body.Add(Text(title,26,true));
        body.Add(Text(hint,14,false,Muted));
        stateLabel.Text="Дані зберігаються на цьому пристрої.";
    }
    void Empty(string title,string hint)=>body.Add(Card(Text(title,18,true),Text(hint,14,false,Muted)));
    void ShowSearch()
    {
        BuildPage("search","Пошук","Назва, нотатка, кімната або коробка.");
        if(openError is not null){Empty("База недоступна",openError);return;}
        var input=new Entry{Text=term,Placeholder="Наприклад, зарядка",PlaceholderColor=Muted,TextColor=Ink,BackgroundColor=Paper,MaxLength=100};
        SemanticProperties.SetDescription(input,"Пошук речей");
        body.Add(input);
        body.Add(Button("quick","Приклад: зарядка",()=>input.Text="зарядка"));
        var result=new VerticalStackLayout{Spacing=8};body.Add(result);
        void Draw()
        {
            result.Children.Clear();
            foreach(var key in Actions.Keys.Where(k=>k.StartsWith("item-",StringComparison.Ordinal)).ToArray())Actions.Remove(key);
            var found=store.Find(term);
            result.Add(Text(found.Count==0?"Нічого не знайдено":$"Знайдено: {found.Count}",13,true,Muted));
            if(found.Count==0)result.Add(Card(Text("Поки порожньо",18,true),Text("Спробуй коротший запит або додай річ у «Кімнатах».",14,false,Muted)));
            foreach(var item in found)
            {
                var layout=new VerticalStackLayout{Spacing=5,Children={Text(item.Name,20,true),Text(item.Location,14,true,Teal)}};
                if(item.Note.Length>0)layout.Add(Text(item.Note,14,false,Muted));
                layout.Add(Button("item-"+item.Id,"Відкрити",()=>ShowItem(item.Id)));
                result.Add(Card(layout));
            }
        }
        input.TextChanged+=(_,_)=>{term=input.Text??"";try{Draw();}catch(Exception){result.Children.Clear();result.Add(Text("Не вдалося виконати пошук.",14,false,AlertColor));}};
        Draw();
    }
    void ShowRooms()
    {
        BuildPage("rooms","Кімнати","Кімната містить коробки, а коробка містить речі.");
        if(openError is not null){Empty("База недоступна",openError);return;}
        body.Add(Button("new-room","＋ Додати кімнату",()=>Form("Нова кімната","",null,(n,_)=>store.CreateRoom(n),ShowRooms),true));
        var list=store.Rooms();
        if(list.Count==0)Empty("Ще немає кімнат","Створи першу кімнату, щоб додати коробки.");
        foreach(var room in list)
            body.Add(Card(Text(room.Name,21,true),Text($"Коробок: {room.BoxCount}",14,false,Muted),Button("room-"+room.Id,"Відкрити кімнату",()=>ShowRoom(room.Id))));
    }
    void ShowRoom(long id)
    {
        var room=store.Rooms().SingleOrDefault(r=>r.Id==id)??throw new KeyNotFoundException("Кімнати більше немає.");
        BuildPage("rooms",room.Name,"Кімнати › "+room.Name);
        body.Add(Button("back-rooms","← До кімнат",ShowRooms));
        body.Add(Button("new-box","＋ Додати коробку",()=>Form("Нова коробка","",string.Empty,(n,m)=>store.CreateBox(id,n,m),()=>ShowRoom(id)),true));
        var list=store.Boxes(id);
        if(list.Count==0)Empty("Немає коробок","Додай коробку, щоб складати в неї речі.");
        foreach(var box in list)
        {
            var views=new List<View>{Text(box.Name,20,true),Text($"Речей: {box.ItemCount}",13,false,Muted)};
            if(box.Note.Length>0)views.Add(Text(box.Note,14,false,Muted));
            views.Add(Button("box-"+box.Id,"Відкрити коробку",()=>ShowBox(box.Id)));
            body.Add(Card(views.ToArray()));
        }
        body.Add(Button("edit-room","Змінити назву",()=>Form("Назва кімнати",room.Name,null,(n,_)=>store.RenameRoom(id,n),()=>ShowRoom(id))));
        body.Add(Button("delete-room","Видалити порожню кімнату",async()=>{
            if(!await DisplayAlert("Видалити кімнату?","Це можливо, лише якщо в ній немає коробок.","Видалити","Назад"))return;
            store.DeleteRoom(id);ShowRooms();
        }));
    }
    void ShowBox(long id)
    {
        var box=store.Boxes().SingleOrDefault(b=>b.Id==id)??throw new KeyNotFoundException("Коробки більше немає.");
        BuildPage("rooms",box.Name,box.Location);
        body.Add(Button("back-room","← До кімнати",()=>ShowRoom(box.RoomId)));
        if(box.Note.Length>0)body.Add(Text(box.Note,14,false,Muted));
        body.Add(Button("new-item","＋ Додати річ",()=>Form("Нова річ","",string.Empty,(n,m)=>store.CreateItem(id,n,m),()=>ShowBox(id)),true));
        var list=store.Items(id);
        if(list.Count==0)Empty("Коробка порожня","Додай річ або перемісти її сюди з іншої коробки.");
        foreach(var item in list)body.Add(Card(Text(item.Name,20,true),Text(item.Note,14,false,Muted),Button("item-"+item.Id,"Відкрити",()=>ShowItem(item.Id))));
        body.Add(Button("edit-box","Змінити коробку",()=>Form("Редагувати коробку",box.Name,box.Note,(n,m)=>store.EditBox(id,n,m),()=>ShowBox(id))));
        body.Add(Button("delete-box","Видалити порожню коробку",async()=>{
            if(!await DisplayAlert("Видалити коробку?","Речі спочатку треба перенести або видалити.","Видалити","Назад"))return;
            store.DeleteBox(id);ShowRoom(box.RoomId);
        }));
    }
    void ShowItem(long id,string? banner=null)
    {
        var item=store.GetItem(id)??throw new KeyNotFoundException("Речі більше немає.");
        string back=currentTab;
        BuildPage(back,item.Name,"Річ у каталозі");
        if(banner is not null)body.Add(Card(Text(banner,15,true,Teal)));
        body.Add(Card(Text("ЗАРАЗ ЛЕЖИТЬ",11,true,Muted),Text(item.Location,20,true,Teal),
            Text(item.Note.Length==0?"Без нотатки":item.Note,15,false,Muted)));
        body.Add(Button("move","Перемістити",()=>ShowMove(id),true));
        body.Add(Button("edit-item","Редагувати",()=>Form("Редагувати річ",item.Name,item.Note,(n,m)=>store.EditItem(id,n,m),()=>ShowItem(id))));
        body.Add(Button("delete-item","Видалити річ",async()=>{
            if(!await DisplayAlert("Видалити річ?",item.Name,"Видалити","Назад"))return;
            store.DeleteItem(id);
            if(back=="rooms")ShowBox(item.BoxId);else ShowSearch();
        }));
        body.Add(Button("back-search","← До пошуку",ShowSearch));
    }
    void ShowMove(long id,long? selection=null)
    {
        var item=store.GetItem(id)??throw new KeyNotFoundException("Речі більше немає.");
        BuildPage(currentTab,"Перемістити річ","Обери нову коробку для «"+item.Name+"».");
        body.Add(Card(Text("ЗАРАЗ",11,true,Muted),Text(item.Location,18,true,Teal)));
        var options=store.Boxes().Where(b=>b.Id!=item.BoxId).ToArray();
        if(options.Length==0)Empty("Немає іншої коробки","Спочатку додай коробку у вкладці «Кімнати».");
        foreach(var box in options)
            body.Add(Button("dest-"+box.Id,box.Location,()=>ShowMove(id,box.Id),box.Id==selection));
        var confirm=Button("move-confirm","Перемістити сюди",()=>{
            if(selection is not long target)return;
            if(store.Move(id,target))ShowItem(id,"Річ переміщено.");
        },true);
        confirm.IsEnabled=selection is not null;
        body.Add(confirm);body.Add(Button("cancel-move","Скасувати",()=>ShowItem(id)));
    }
    void ShowHistory()
    {
        BuildPage("history","Журнал","Тут видно, звідки й куди перенесли річ.");
        if(openError is not null){Empty("База недоступна",openError);return;}
        var moves=store.History();
        if(moves.Count==0)Empty("Переміщень ще немає","Перший запис з’явиться після перенесення речі.");
        foreach(var m in moves.Take(100))
        {
            body.Add(Card(Text(m.Name,19,true),Text("Було: "+m.From,14,false,Muted),
                Text("Стало: "+m.To,15,true,Teal),Text(m.At.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),12,false,Muted)));
        }
    }
    void Form(string title,string name,string? note,Action<string,string> commit,Action cancel)
    {
        BuildPage(currentTab,title,"");
        var nameBox=new Entry{Text=name,Placeholder="Назва",TextColor=Ink,PlaceholderColor=Muted,BackgroundColor=Paper,MaxLength=80};
        SemanticProperties.SetDescription(nameBox,"Назва");
        body.Add(Text("Назва",14,true));body.Add(nameBox);
        Editor? editor=null;
        if(note is not null)
        {
            editor=new Editor{Text=note,Placeholder="За бажанням",TextColor=Ink,PlaceholderColor=Muted,BackgroundColor=Paper,MaxLength=400,HeightRequest=92};
            SemanticProperties.SetDescription(editor,"Нотатка");
            body.Add(Text("Нотатка",14,true));body.Add(editor);
        }
        var error=Text("",13,false,AlertColor);body.Add(error);
        body.Add(Button("save-form","Зберегти",()=>{
            try{commit(nameBox.Text??"",editor?.Text??"");cancel();}
            catch(Exception ex){error.Text=ErrorText(ex);}
        },true));
        body.Add(Button("cancel-form","Скасувати",cancel));
    }
}
