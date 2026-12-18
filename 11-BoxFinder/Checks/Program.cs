using BoxFinder.Logic;
using Microsoft.Data.Sqlite;
using System.Text;

Console.OutputEncoding = new UTF8Encoding(false);

string dir=Path.Combine(Path.GetTempPath(),"boxfinder-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
void Throws<T>(Action run,string name) where T:Exception{try{run();}catch(T){Check(true,name);return;}throw new Exception("Expected "+typeof(T).Name);}
try
{
    var t0=new DateTimeOffset(2026,12,17,14,30,0,TimeSpan.Zero);
    string file=Path.Combine(dir,"inventory.sqlite3");
    var inv=new Inventory(file,()=>t0);
    inv.Initialize();
    Check(Encoding.ASCII.GetString(File.ReadAllBytes(file).AsSpan(0,15))=="SQLite format 3","real SQLite database header");
    Check(inv.Rooms().Count==3&&inv.Boxes().Count==4&&inv.Find("").Count==5,"first launch seeds three rooms, four boxes and five items");
    Check(inv.History().Count==0,"seed has no made-up history");
    inv.Initialize();
    Check(inv.Find("").Count==5,"second initialization does not duplicate demo data");
    var charger=inv.Find("зарядка").Single();
    Check(charger.Name=="Зарядка USB-C"&&charger.Location=="Кабінет › Синя коробка","quick search displays full path");
    Check(inv.Find("  ЗАРЯДКА  ").Single().Id==charger.Id,"Ukrainian uppercase and outer spaces normalize");
    Check(inv.Find("КабІнет білий").Single().Id==charger.Id,"multi-term search spans location and note");
    Check(inv.Find("Неіснуюча річ").Count==0,"unmatched text has no results");
    Check(inv.Find("' UNION SELECT 1 --").Count==0&&inv.Find("%").Count==0,"SQL-like text and wildcards are literal parameters");
    var cabinet=inv.Rooms().Single(x=>x.Name=="Кабінет");
    long halls=inv.Rooms().Single(x=>x.Name=="Передпокій").Id;
    var hall=inv.Boxes(halls).Single();
    Check(inv.Boxes(cabinet.Id).Count==2&&inv.Items(charger.BoxId).Count==2,"box and item lists are scoped by their parent");
    Throws<InvalidOperationException>(()=>inv.CreateRoom("  КАБІНЕТ  "),"duplicate room rejected by normalized unique key");
    Throws<InvalidOperationException>(()=>inv.CreateBox(cabinet.Id,"СИНЯ КОРОБКА"),"same box name in one room is rejected");
    long same=inv.CreateBox(halls,"Синя коробка","Тест");Check(same!=charger.BoxId,"same named box in another room is valid");
    Throws<InvalidOperationException>(()=>inv.CreateBox(-999,"Немає кімнати"),"box cannot reference missing room");
    Throws<InvalidOperationException>(()=>inv.CreateItem(-999,"Немає коробки"),"item cannot reference missing box");
    Throws<InvalidOperationException>(()=>inv.DeleteRoom(cabinet.Id),"room with boxes cannot be removed");
    Throws<InvalidOperationException>(()=>inv.DeleteBox(charger.BoxId),"box with items cannot be removed");
    Throws<ArgumentException>(()=>inv.CreateItem(charger.BoxId,"   "),"blank item name rejected");
    long song=inv.CreateItem(same,"Пам’ятка","ЇЇ наклейка");
    Check(inv.Find("пам'ятка їЇ").Single().Id==song,"apostrophe and Ukrainian Ї normalize");
    inv.EditItem(song,"Ключі", "З жовтим брелоком");Check(inv.Find("ключі жовтим").Single().Id==song,"editing refreshes search keys");
    inv.RenameRoom(halls,"Вхід"); inv.EditBox(hall.Id,"Щоденне", "За дверима");
    Check(inv.Find("вхід ліхтарик").Single().BoxName=="Щоденне","updated room and box usable in searches");
    Check(!inv.Move(charger.Id,charger.BoxId)&&inv.History().Count==0,"same-location transfer is a no-op");
    Throws<KeyNotFoundException>(()=>inv.Move(charger.Id,-999),"nonexistent destination rejected");
    Check(inv.Move(charger.Id,hall.Id)&&inv.GetItem(charger.Id)!.Location=="Вхід › Щоденне","move updates actual item location");
    var h=inv.History().Single();
    Check(h.ItemId==charger.Id&&h.From=="Кабінет › Синя коробка"&&h.To=="Вхід › Щоденне"&&h.At==t0,"journal captures exact before/after, item and UTC time");
    using(var sql=new SqliteConnection("Data Source="+file+";Pooling=False"))
    {
        sql.Open();using var c=sql.CreateCommand();
        c.CommandText="CREATE TRIGGER reject_test_move BEFORE INSERT ON moves BEGIN SELECT RAISE(ABORT,'test journal failure'); END;";
        c.ExecuteNonQuery();
    }
    Throws<InvalidOperationException>(()=>inv.Move(charger.Id,same),"forced journal error aborts the transaction");
    Check(inv.GetItem(charger.Id)!.BoxId==hall.Id&&inv.History().Count==1,"failed journal insert rolled back the item update");
    var reopen=new Inventory(file);reopen.Initialize();
    Check(reopen.Find("зарядка").Single().Location=="Вхід › Щоденне"&&reopen.History().Count==1,"new connection restores saved item and journal");
    reopen.DeleteItem(charger.Id);
    Check(reopen.Find("зарядка").Count==0&&reopen.History().Single().ItemId is null&&reopen.History().Single().Name=="Зарядка USB-C","deleting item preserves immutable journal entry");
    reopen.DeleteItem(song);reopen.DeleteBox(same);Check(!reopen.Boxes().Any(x=>x.Id==same),"empty box can be removed");
    string emptyFile=Path.Combine(dir,"empty.sqlite3");
    var empty=new Inventory(emptyFile);empty.Initialize(false);new Inventory(emptyFile).Initialize();
    Check(empty.Rooms().Count==0&&empty.Find("").Count==0,"empty inventory does not acquire demo data on reopen");
    var er=empty.CreateRoom("Шухляда"); empty.DeleteRoom(er);Check(empty.Rooms().Count==0,"empty room can be removed");
    using(var sql=new SqliteConnection("Data Source="+file+";Pooling=False"))
    {
        sql.Open();using var c=sql.CreateCommand();c.CommandText="PRAGMA foreign_key_check";using var r=c.ExecuteReader();
        Check(!r.Read(),"database has no foreign-key violations");
    }
}
finally{Directory.Delete(dir,true);}
Console.WriteLine($"{count} checks passed.");
