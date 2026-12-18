using System.Text;
using System.Text.Json;
using Daybook.Logic;
string dir=Path.Combine(Path.GetTempPath(),"daybook-v2-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
int count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name); Console.WriteLine("PASS "+name);count++;}
void Throws<T>(Action a,string name) where T:Exception{try{a();}catch(T){Check(true,name);return;}throw new Exception("Expected "+typeof(T).Name);}
try{
 string file=Path.Combine(dir,"journal.json");var j=new Journal(file);var d=new DateOnly(2026,11,5);
 Check(j.TryLoad(out var noError)&&noError is null&&j.CanWrite&&!j.HasPassword,"clean startup and first-run password setup");
 Check(j.Work().Single().File is not null&&j.Schedule().Length==2&&j.Contacts().Length==1&&j.Scores("student-a").Length==2,"four student screens have labelled demo fixtures");
 var h=new Homework(Guid.NewGuid(),"Математика","Перевірка",d,"Опис","https://example.test/handouts",null);
 Throws<InvalidOperationException>(()=>j.Save(Guid.Empty,h),"unauthenticated mutation rejected");
 Throws<ArgumentException>(()=>j.SetInitialPassword("1234567"),"short password rejected");
 Guid key=j.SetInitialPassword("Unique-Preview-26!");
 Check(j.HasPassword&&File.Exists(file)&&!File.ReadAllText(file).Contains("Unique-Preview-26!"),"password setup writes no plaintext");
 Throws<InvalidOperationException>(()=>j.SetInitialPassword("different pass"),"initial password cannot be overwritten");
 j.SignOut(key);Throws<InvalidOperationException>(()=>j.Save(key,h),"logged-out token cannot mutate");
 Check(j.SignIn("not the password") is null,"wrong password rejected");
 key=j.SignIn("Unique-Preview-26!")??throw new Exception("Correct password did not unlock");Check(key!=Guid.Empty,"correct password opens admin session");
 j.Save(key,h);Check(j.Work().Single(x=>x.Id==h.Id).Link=="https://example.test/handouts","link-only homework appears on student side");
 byte[] data=Encoding.UTF8.GetBytes("example data");h=h with{Link=null,File=new("опис.txt",data)};j.Save(key,h);data[0]=0;
 Check(Encoding.UTF8.GetString(j.Work().Single(x=>x.Id==h.Id).File!.Bytes)=="example data","file-only homework copies attachment bytes");
 byte[] copy=j.Work().Single(x=>x.Id==h.Id).File!.Bytes;copy[0]=0;
 Check(Encoding.UTF8.GetString(j.Work().Single(x=>x.Id==h.Id).File!.Bytes)=="example data","student output cannot alter stored bytes");
 Throws<ArgumentException>(()=>j.Save(key,h with{Link=null,File=null}),"homework without file or link rejected");
 Throws<ArgumentException>(()=>j.Save(key,h with{File=null,Link="file:///C:/test"}),"unsafe URL scheme rejected");
 Throws<ArgumentException>(()=>j.Save(key,h with{File=new("../escape.txt",[3])}),"unsafe attachment name rejected");
 Throws<ArgumentException>(()=>j.Save(key,h with{File=new("too-large.zip",new byte[Journal.MaxAttachmentBytes+1])}),"oversized attachment rejected");
 var l=new Lesson(Guid.NewGuid(),d,new(12,30),"Додаткове заняття");j.Save(key,l);
 Check(j.Schedule().First().Id==l.Id&&j.Schedule().First().Day.DayOfWeek==DayOfWeek.Thursday,"schedule sorted and weekday derives from date");
 j.Save(key,l with{Day=d.AddDays(1),Time=new(10,15),Title="Нове заняття"});
 Check(j.Schedule().Last() is {Time.Hour:10,Time.Minute:15,Title:"Нове заняття"},"admin schedule edit visible to student");
 var contact=new Contact(Guid.NewGuid(),"Демо-контакт","+380 (00) 000-00-00","https://example.test/contact","https://example.test/");
 j.Save(key,contact);Check(j.Contacts().Any(x=>x==contact),"phone, link and website round trip");
 Throws<ArgumentException>(()=>j.Save(key,contact with{Phone="xxx"}),"invalid phone rejected");
 var g=new Score(Guid.NewGuid(),"student-b",d,"Фізика","Практика",ScoreKind.Mark,12,12);
 var t=new Score(Guid.NewGuid(),"student-b",d,"Фізика","Контрольний тест",ScoreKind.Test,18,20);
 j.Save(key,g);j.Save(key,t);Check(j.Scores("student-b").Length==2&&!j.Scores("student-a").Any(x=>x.Id==g.Id),"grades and tests visible only for matching demo profile");
 Throws<ArgumentException>(()=>j.Save(key,g with{Points=0}),"0 not an ordinary grade");
 Throws<ArgumentException>(()=>j.Save(key,t with{Points=21}),"test score above maximum rejected");
 Throws<ArgumentException>(()=>j.Save(key,t with{StudentId="unknown"}),"unknown student rejected");
 string persisted=File.ReadAllText(file);
 var reopened=new Journal(file);
 Check(reopened.TryLoad(out _)&&reopened.HasPassword&&reopened.SignIn("Unique-Preview-26!") is not null,"password survives restart");
 Check(reopened.Scores("student-b").Any(x=>x==t)&&reopened.Schedule().Any(x=>x.Id==l.Id)&&reopened.Contacts().Contains(contact),"schedule, scores, contacts survive restart");
 Check(Encoding.UTF8.GetString(reopened.Work().Single(x=>x.Id==h.Id).File!.Bytes)=="example data","attachment bytes survive restart");
 j.Delete(key,"homework",h.Id);Check(!j.Work().Any(x=>x.Id==h.Id),"admin delete appears immediately to student");
 string[] damaged=["not json","null","[null]","{\"Schema\":1}", "{\"Schema\":2,\"Admin\":null,\"Work\":[null],\"Lessons\":[],\"Contacts\":[],\"Scores\":[]}",
    JsonSerializer.Serialize(new{Schema=2,Admin=(object?)null,Work=new[]{h,h},Lessons=Array.Empty<Lesson>(),Contacts=Array.Empty<Contact>(),Scores=Array.Empty<Score>()})];
 for(int i=0;i<damaged.Length;i++){
    File.WriteAllText(file,damaged[i]);var bytes=File.ReadAllBytes(file);
    Check(!j.TryLoad(out var reason)&&reason is not null&&reason.Contains("не змінено")&&!j.CanWrite&&j.Work().Length==0,"corruption detected with warning case "+i);
    Throws<InvalidOperationException>(()=>j.Save(key,h),"mutation blocked after corruption case "+i);
    Check(File.ReadAllBytes(file).SequenceEqual(bytes),"corrupt original byte-for-byte unchanged case "+i);
 }
 File.WriteAllText(file,persisted);Check(j.TryLoad(out _)&&j.CanWrite&&j.SignIn("Unique-Preview-26!") is not null,"repaired copy reloads and unlocks");
}finally{Directory.Delete(dir,true);}Console.WriteLine($"{count} checks passed.");
