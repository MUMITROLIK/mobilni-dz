using Microsoft.Maui.Storage;
using Daybook.Logic;
using Attachment=Daybook.Logic.Attachment;

using Contact=Daybook.Logic.Contact;
namespace Daybook;
sealed class AdminPage : ContentPage
{
    readonly Journal j; readonly Guid key; readonly Action notify;
    string area="homework"; bool editing=false;
    internal AdminPage(Journal j,Guid key,Action notify){this.j=j;this.key=key;this.notify=notify;Title="Адмінка";BackgroundColor=Ui.Paper;Show();}
    protected override bool OnBackButtonPressed(){if(editing)Show();else _=Exit();return true;}
    async Task Exit(){j.SignOut(key);notify();await Navigation.PopModalAsync();}
    static ScrollView Wrap(VerticalStackLayout v)=>new(){Content=v};
    VerticalStackLayout Head(string subtitle)=>new(){Padding=new Thickness(17,16),Spacing=9,MaximumWidthRequest=680,
        Children={Ui.Text("АДМІНКА  /  ЛОКАЛЬНИЙ ДОСТУП",12,true),Ui.Text(subtitle,29,true)}};
    void Show(){
        editing=false;
        var col=Head("Керування щоденником");
        col.Add(Ui.Btn("Вийти з адмінки",Exit,true));
        var nav=new FlexLayout{Wrap=Microsoft.Maui.Layouts.FlexWrap.Wrap};
        foreach(var (id,name) in new[]{("homework","ДЗ"),("lesson","Розклад"),("score","Оцінки й тести"),("contact","Контакти")}){
            nav.Children.Add(Ui.Btn(name,()=>{area=id;Show();},area!=id));
        }col.Add(nav);
        switch(area){
          case "homework":
            col.Add(Ui.Btn("＋ Додати домашнє завдання",()=>EditHomework(null)));
            foreach(var x in j.Work())col.Add(Row(x.Title,x.Subject+" · "+Ui.Date(x.Due),()=>EditHomework(x),x.Id));
            break;
          case "lesson":
            col.Add(Ui.Btn("＋ Додати заняття",()=>EditLesson(null)));
            foreach(var x in j.Schedule())col.Add(Row(x.Title,Ui.Date(x.Day)+"  ·  "+Ui.Day(x.Day)+"  ·  "+Ui.Time(x.Time),()=>EditLesson(x),x.Id));
            break;
          case "contact":
            col.Add(Ui.Btn("＋ Додати контакт",()=>EditContact(null)));
            foreach(var x in j.Contacts())col.Add(Row(x.Name,x.Phone??x.Website??x.Link??"",()=>EditContact(x),x.Id));
            break;
          case "score":
            col.Add(Ui.Btn("＋ Додати оцінку або тест",()=>EditScore(null)));
            foreach(var x in j.AllScores(key))col.Add(Row(x.Title,Journal.Students.First(s=>s.Id==x.StudentId).Name+$"  ·  {x.Points}/{x.Maximum}",()=>EditScore(x),x.Id));
            break;
        }
        Content=Wrap(col);
    }
    Border Row(string title,string desc,Action edit,Guid id){
        string kind=area;
        var a=new HorizontalStackLayout{Spacing=5,Children={Ui.Btn("Змінити",edit,true),Ui.Btn("Видалити",async()=>{
            if(!await DisplayAlert("Видалити запис?",title,"Видалити","Залишити"))return;
            try{j.Delete(key,kind,id);notify();Show();}catch(Exception e){await DisplayAlert("Не збережено",e.Message,"Закрити");}
        },true)}};
        return Ui.Card(Ui.Text(title,18,true),Ui.Text(desc,13),a);
    }
    void Form(string title,Action<VerticalStackLayout> fields,Action save)
    {
        editing=true; var col=Head(title);fields(col);var error=Ui.Text("");error.TextColor=Color.FromArgb("#8F1D38");col.Add(error);
        col.Add(Ui.Btn("Зберегти",()=>{try{save();notify();Show();}catch(Exception ex){error.Text=ex.Message;}}));
        col.Add(Ui.Btn("Скасувати",Show,true));Content=Wrap(col);
    }
    void EditHomework(Homework? old){
        var title=Ui.Input(old?.Title??"");var subject=Ui.Input(old?.Subject??"",60);var due=Ui.DateField(old?.Due??Ui.Today);var link=Ui.Input(old?.Link??"",700);
        var note=new Editor{Text=old?.Detail??"",MaxLength=1000,HeightRequest=90,TextColor=Ui.Ink,BackgroundColor=Colors.White};Attachment? selected=old?.File;
        var file=Ui.Text("Файл: "+(selected?.Name??"не вибрано"));var fileError=Ui.Text("");
        Form(old is null?"Нове домашнє завдання":"Змінити домашнє завдання",c=>{
            Ui.Field(c,"Предмет",subject);Ui.Field(c,"Назва",title);Ui.Field(c,"Термін",due);Ui.Field(c,"Опис",note);
            Ui.Field(c,"Посилання http(s), якщо є",link);
            c.Add(file);c.Add(Ui.Btn("Вибрати файл (до 5 МіБ)",async()=>{
                try{
                    var pick=await FilePicker.Default.PickAsync(new PickOptions{PickerTitle="Вибрати файл ДЗ"});if(pick is null)return;
                    using var src=await pick.OpenReadAsync();
                    selected=new(pick.FileName,await ReadAttachment(src));file.Text="Файл: "+selected.Name;fileError.Text="";
                }catch(Exception ex){fileError.Text=ex.Message;}
            },true));
            c.Add(Ui.Btn("Прибрати вибраний файл",()=>{selected=null;file.Text="Файл: не вибрано";},true));c.Add(fileError);
        },()=>j.Save(key,new Homework(old?.Id??Guid.NewGuid(),subject.Text??"",title.Text??"",DateOnly.FromDateTime(due.Date),note.Text??"",link.Text,selected)));
    }
    internal static async Task<byte[]> ReadAttachment(Stream src){
        using var buffer=new MemoryStream();var chunk=new byte[65536];
        while(true){
            int n=await src.ReadAsync(chunk);if(n==0)break;if(buffer.Length+n>Journal.MaxAttachmentBytes)throw new IOException("Файл перевищує 5 МіБ.");
            buffer.Write(chunk,0,n);
        }
        if(buffer.Length==0)throw new IOException("Порожній файл.");
        return buffer.ToArray();
    }
    void EditLesson(Lesson? old){
        var title=Ui.Input(old?.Title??"");var day=Ui.DateField(old?.Day??Ui.Today);var time=Ui.TimeField(old?.Time??new TimeOnly(9,0));
        Form(old is null?"Нове заняття":"Змінити заняття",c=>{Ui.Field(c,"Назва заняття",title);Ui.Field(c,"Дата",day);Ui.Field(c,"Час",time);},
            ()=>j.Save(key,new Lesson(old?.Id??Guid.NewGuid(),DateOnly.FromDateTime(day.Date),TimeOnly.FromTimeSpan(time.Time),title.Text??"")));
    }
    void EditContact(Contact? old){
        var title=Ui.Input(old?.Name??"",80);var phone=Ui.Input(old?.Phone??"",28);var link=Ui.Input(old?.Link??"",700);var site=Ui.Input(old?.Website??"",700);
        Form(old is null?"Новий контакт":"Змінити контакт",c=>{Ui.Field(c,"Ім’я або установа",title);Ui.Field(c,"Телефон",phone);Ui.Field(c,"Посилання",link);Ui.Field(c,"Вебсайт",site);},
            ()=>j.Save(key,new Contact(old?.Id??Guid.NewGuid(),title.Text??"",phone.Text,link.Text,site.Text)));
    }
    void EditScore(Score? old){
        var s=Ui.Pick(Journal.Students.Select(x=>x.Name),old is null?0:Array.FindIndex(Journal.Students.ToArray(),x=>x.Id==old.StudentId));var kind=Ui.Pick(["Оцінка 1–12","Тест"],(int)(old?.Kind??ScoreKind.Mark));
        var day=Ui.DateField(old?.Day??Ui.Today);var subject=Ui.Input(old?.Subject??"",60);var title=Ui.Input(old?.Title??"");
        var points=Ui.Input(old?.Points.ToString()??"",4);points.Keyboard=Keyboard.Numeric;var max=Ui.Input(old?.Maximum.ToString()??"12",4);max.Keyboard=Keyboard.Numeric;
        max.IsEnabled=kind.SelectedIndex==1;kind.SelectedIndexChanged+=(_,_)=>max.IsEnabled=kind.SelectedIndex==1;
        Form(old is null?"Нова оцінка або тест":"Змінити результат",c=>{
            Ui.Field(c,"Профіль учня",s);Ui.Field(c,"Тип роботи",kind);Ui.Field(c,"Дата",day);Ui.Field(c,"Предмет",subject);Ui.Field(c,"Назва",title);
            Ui.Field(c,"Набрано балів",points);Ui.Field(c,"Максимум балів (для тесту)",max);
        },()=>{
            if(s.SelectedIndex<0||kind.SelectedIndex<0)throw new ArgumentException("Оберіть учня й тип.");
            if(!int.TryParse(points.Text,out int p))throw new ArgumentException("Укажіть набрані бали цілим числом.");int m=12;
            if(kind.SelectedIndex==1&&!int.TryParse(max.Text,out m))throw new ArgumentException("Укажіть максимум балів цілим числом.");
            j.Save(key,new Score(old?.Id??Guid.NewGuid(),Journal.Students[s.SelectedIndex].Id,DateOnly.FromDateTime(day.Date),subject.Text??"",title.Text??"",(ScoreKind)kind.SelectedIndex,p,m));
        });
    }
}
