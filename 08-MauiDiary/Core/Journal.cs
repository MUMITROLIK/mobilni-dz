using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Daybook.Logic;
public enum ScoreKind { Mark, Test }
public sealed record Student(string Id, string Name);
public sealed record Attachment(string Name, byte[] Bytes);
public sealed record Homework(Guid Id, string Subject, string Title, DateOnly Due, string Detail, string? Link, Attachment? File);
public sealed record Lesson(Guid Id, DateOnly Day, TimeOnly Time, string Title);
public sealed record Contact(Guid Id, string Name, string? Phone, string? Link, string? Website);
public sealed record Score(Guid Id, string StudentId, DateOnly Day, string Subject, string Title, ScoreKind Kind, int Points, int Maximum);
public sealed record PasswordRecord(byte[] Salt, byte[] Hash);
public sealed record Archive(int Schema, PasswordRecord? Admin, Homework[] Work, Lesson[] Lessons, Contact[] Contacts, Score[] Scores);

public sealed class Journal
{
    const int Schema = 2, MaxItems = 250, MaxStoreBytes = 32 * 1024 * 1024;
    public const int MaxAttachmentBytes = 5 * 1024 * 1024;
    const int Iterations = 210_000;
    static readonly JsonSerializerOptions Opt = new(){WriteIndented=true};
    public static IReadOnlyList<Student> Students { get; } = Array.AsReadOnly(new[]
    {
        new Student("student-a","Учень A (демо)"), new Student("student-b","Учень Б (демо)")
    });
    readonly string path;
    Archive data = Examples();
    Guid? activeAdmin;
    bool writable;
    public bool CanWrite => writable;
    public bool HasPassword => writable && data.Admin is not null;
    public Journal(string path) => this.path = Path.GetFullPath(path);

    static Archive Examples() => new(Schema,null,
        [new(Guid.Parse("10000000-0000-0000-0000-000000000001"),"Математика","Розв’язати систему рівнянь",new(2026,11,12),
            "Демонстрація. Розв’яжіть два приклади методом підстановки.",null,new Attachment("pryklady.txt",Encoding.UTF8.GetBytes("Демонстраційні приклади\n1) x + y = 10; x - y = 2.\n2) 2x + y = 8; x - y = 1.\n")))],
        [new(Guid.Parse("20000000-0000-0000-0000-000000000001"),new(2026,11,5),new(14,0),"Математика"),
         new(Guid.Parse("20000000-0000-0000-0000-000000000002"),new(2026,11,5),new(15,30),"Проектування мобільних додатків")],
        [new(Guid.Parse("30000000-0000-0000-0000-000000000001"),"Довідкові ресурси (демо)",null,"https://learn.microsoft.com/uk-ua/","https://learn.microsoft.com/uk-ua/dotnet/maui/")],
        [new(Guid.Parse("40000000-0000-0000-0000-000000000001"),"student-a",new(2026,11,5),"Математика","Системи рівнянь",ScoreKind.Mark,11,12),
         new(Guid.Parse("40000000-0000-0000-0000-000000000002"),"student-a",new(2026,11,6),"Інформатика","Основи алгоритмів",ScoreKind.Test,8,10)]);
    public bool TryLoad(out string? error)
    {
        writable = false; activeAdmin = null; error=null;
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length>MaxStoreBytes) throw new InvalidDataException("Сховище перевищує дозволений розмір.");
            data = Validate(JsonSerializer.Deserialize<Archive>(stream,Opt));
            writable = true; return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        { data=Examples(); writable=true; return true; }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            data=new(Schema,null,[],[],[],[]);
            error="Не вдалося прочитати щоденник. Вихідний файл не змінено. Редагування заблоковано. Збережіть копію файла перед відновленням даних.";
            return false;
        }
    }
    static T[] Set<T>(T[]? records,Func<T,T> normalize,Func<T,Guid> key) where T:class
    {
        if(records is null || records.Any(x=>x is null) || records.Length>MaxItems)throw new InvalidDataException("Некоректний список записів.");
        if(records.Select(key).Any(id=>id==Guid.Empty)||records.Select(key).Distinct().Count()!=records.Length)
            throw new InvalidDataException("Відсутній або повторюваний ідентифікатор.");
        return records.Select(normalize).ToArray();
    }
    static Archive Validate(Archive? a)
    {
        if(a is null || a.Schema!=Schema)throw new InvalidDataException("Невідомий формат щоденника.");
        if(a.Admin is { } p && (p.Salt is not {Length:16} || p.Hash is not {Length:32}))throw new InvalidDataException("Некоректні дані адміністратора.");
        return a with { Work=Set(a.Work,Clean,x=>x.Id), Lessons=Set(a.Lessons,Clean,x=>x.Id),
            Contacts=Set(a.Contacts,Clean,x=>x.Id), Scores=Set(a.Scores,Clean,x=>x.Id) };
    }
    static string Text(string? value,int max,string field,bool required=true)
    {
        var s=value?.Trim()??"";
        if((required&&s.Length==0)||s.Length>max)throw new ArgumentException($"{field}: {(required?"1–":"до ")}{max} символів.");
        return s;
    }
    public static string? WebLink(string? value)
    {
        var s=Text(value,700,"Посилання",false);
        if(s.Length==0)return null;
        if(!Uri.TryCreate(s,UriKind.Absolute,out var uri) || (uri.Scheme!="https"&&uri.Scheme!="http") || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("Вкажіть коректне посилання http:// або https:// без вбудованих облікових даних.");
        return uri.AbsoluteUri;
    }
    static string? Phone(string? value)
    {
        var s=Text(value,28,"Телефон",false);
        if(s.Length==0)return null;
        if(s.Count(char.IsAsciiDigit)<3 || s.Any(c=>!char.IsAsciiDigit(c)&&c is not ('+' or '-' or ' ' or '(' or ')')))throw new ArgumentException("Некоректний номер телефону.");
        return s;
    }
    static Attachment? Clean(Attachment? f)
    {
        if(f is null)return null;
        string name=Text(f.Name,140,"Ім’я файла");
        if(name is "." or ".." || name.EndsWith('.') || name.Any(c=>char.IsControl(c)||"/\\:<>|*?\"".Contains(c)))throw new ArgumentException("Некоректне ім’я файла.");
        string first=name.Split('.')[0].ToUpperInvariant();
        if(first is "CON" or "NUL" or "AUX" or "PRN" || (first.Length==4&&(first.StartsWith("COM")||first.StartsWith("LPT"))&&char.IsAsciiDigit(first[3])))
            throw new ArgumentException("Системне ім’я файла не дозволене.");
        if(f.Bytes is not { Length: >0 and <=MaxAttachmentBytes })throw new ArgumentException("Файл має містити від 1 байта до 5 МіБ.");
        return f with{Name=name};
    }
    static Homework Clean(Homework x)
    {
        var link=WebLink(x.Link);var file=Clean(x.File);
        if(link is null && file is null)throw new ArgumentException("Для ДЗ додайте файл або посилання.");
        return x with{Title=Text(x.Title,100,"Назва"),Subject=Text(x.Subject,60,"Предмет"),Detail=Text(x.Detail,1000,"Опис",false),Link=link,File=file};
    }
    static Lesson Clean(Lesson x) => x with {Title=Text(x.Title,100,"Назва заняття")};
    static Contact Clean(Contact x)
    {
        var (phone,link,web)=(Phone(x.Phone),WebLink(x.Link),WebLink(x.Website));
        if(phone is null&&link is null&&web is null)throw new ArgumentException("Вкажіть телефон, посилання або вебсайт.");
        return x with{Name=Text(x.Name,80,"Ім’я або установа"),Phone=phone,Link=link,Website=web};
    }
    static Score Clean(Score x)
    {
        if(!Students.Any(s=>s.Id==x.StudentId))throw new ArgumentException("Виберіть учня.");
        if(!Enum.IsDefined(x.Kind) || x.Maximum<1||x.Maximum>1000||x.Points<0||x.Points>x.Maximum || (x.Kind==ScoreKind.Mark&&(x.Maximum!=12||x.Points<1)))
            throw new ArgumentException("Оцінка: 1–12. Результат тесту: від 0 до вказаного максимуму (до 1000).");
        return x with{Title=Text(x.Title,100,"Назва роботи"),Subject=Text(x.Subject,60,"Предмет")};
    }

    void Commit(Archive next)
    {
        if(!writable)throw new InvalidOperationException("Сховище заблоковано, вихідний файл не змінено.");
        next=Validate(next);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var stream=File.Create(temp))
            {
                JsonSerializer.Serialize(stream,next,Opt);
                if(stream.Length>MaxStoreBytes)throw new IOException("Сховище перевищує 32 МіБ. Приберіть зайві вкладення.");
                stream.Flush(true);
            }
            File.Move(temp,path,true);data=next;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static byte[] Hash(string phrase,byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(phrase),salt,Iterations,HashAlgorithmName.SHA256,32);
    Guid Unlock() => (activeAdmin=Guid.NewGuid()).Value;
    public Guid SetInitialPassword(string phrase)
    {
        if(!writable || HasPassword)throw new InvalidOperationException("Налаштування пароля недоступне.");
        if(phrase is null || phrase.Length<8 || phrase.Length>128 || string.IsNullOrWhiteSpace(phrase))
            throw new ArgumentException("Пароль: від 8 до 128 символів.");
        var salt=RandomNumberGenerator.GetBytes(16);
        Commit(data with {Admin=new(salt,Hash(phrase,salt))});
        return Unlock();
    }
    public Guid? SignIn(string phrase)
    {
        if (!writable || data.Admin is not { } p || phrase is null || phrase.Length>128 || !CryptographicOperations.FixedTimeEquals(Hash(phrase,p.Salt),p.Hash))return null;
        return Unlock();
    }
    public void SignOut(Guid key){if(activeAdmin==key)activeAdmin=null;}
    void Authorize(Guid key){if(!writable || activeAdmin!=key)throw new InvalidOperationException("Потрібен вхід до адмінки.");}
    static T[] Save<T>(T[] old,T item,Func<T,Guid> id) => [..old.Where(x=>id(x)!=id(item)),item];
    Homework Copy(Homework h)=>h.File is { } f?h with{File=f with{Bytes=(byte[])f.Bytes.Clone()}}:h;
    public Homework[] Work()=>data.Work.OrderBy(x=>x.Due).ThenBy(x=>x.Title).Select(Copy).ToArray();
    public Lesson[] Schedule()=>data.Lessons.OrderBy(x=>x.Day).ThenBy(x=>x.Time).ThenBy(x=>x.Title).ToArray();
    public Contact[] Contacts()=>data.Contacts.OrderBy(x=>x.Name).ToArray();
    public Score[] Scores(string studentId)=>data.Scores.Where(x=>x.StudentId==studentId).OrderByDescending(x=>x.Day).ThenBy(x=>x.Title).ToArray();
    public Score[] AllScores(Guid key){Authorize(key);return data.Scores.OrderByDescending(x=>x.Day).ThenBy(x=>x.Title).ToArray();}
    public void Save(Guid key,Homework x){Authorize(key);Commit(data with {Work=Save(data.Work,Copy(x),a=>a.Id)});}
    public void Save(Guid key,Lesson x){Authorize(key);Commit(data with {Lessons=Save(data.Lessons,x,a=>a.Id)});}
    public void Save(Guid key,Contact x){Authorize(key);Commit(data with {Contacts=Save(data.Contacts,x,a=>a.Id)});}
    public void Save(Guid key,Score x){Authorize(key);Commit(data with {Scores=Save(data.Scores,x,a=>a.Id)});}
    public void Delete(Guid key,string kind,Guid id)
    {
        Authorize(key);
        Commit(kind switch {
            "homework"=>data with {Work=data.Work.Where(x=>x.Id!=id).ToArray()},
            "lesson"=>data with {Lessons=data.Lessons.Where(x=>x.Id!=id).ToArray()},
            "contact"=>data with {Contacts=data.Contacts.Where(x=>x.Id!=id).ToArray()},
            "score"=>data with {Scores=data.Scores.Where(x=>x.Id!=id).ToArray()},
            _=>throw new ArgumentException("Невідомий тип запису.")
        });
    }
}
