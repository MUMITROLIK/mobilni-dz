using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace BoxFinder.Logic;

public sealed record Room(long Id,string Name,int BoxCount);
public sealed record Box(long Id,long RoomId,string RoomName,string Name,string Note,int ItemCount)
{
    public string Location=>RoomName+" › "+Name;
}
public sealed record Item(long Id,long BoxId,string RoomName,string BoxName,string Name,string Note)
{
    public string Location=>RoomName+" › "+BoxName;
}
public sealed record Movement(long Id,long? ItemId,string Name,string From,string To,DateTimeOffset At);

public sealed class Inventory
{
    readonly string connection;
    readonly Func<DateTimeOffset> clock;
    const int Schema=1;
    public Inventory(string file,Func<DateTimeOffset>? now=null)
    {
        connection=new SqliteConnectionStringBuilder{DataSource=Path.GetFullPath(file),Mode=SqliteOpenMode.ReadWriteCreate,ForeignKeys=true,Pooling=false}.ToString();
        clock=now??(()=>DateTimeOffset.UtcNow);
    }
    SqliteConnection Open(){var c=new SqliteConnection(connection);try{c.Open();return c;}catch{c.Dispose();throw;}}
    static SqliteCommand Command(SqliteConnection db,SqliteTransaction? tx,string sql,params (string Name,object? Value)[] values)
    {
        var cmd=db.CreateCommand();cmd.CommandText=sql;cmd.Transaction=tx;
        foreach(var (n,v) in values)cmd.Parameters.AddWithValue(n,v??DBNull.Value);
        return cmd;
    }
    static int Run(SqliteConnection db,SqliteTransaction? tx,string sql,params (string,object?)[] values)
    {
        using var c=Command(db,tx,sql,values);return c.ExecuteNonQuery();
    }
    static long Insert(SqliteConnection db,SqliteTransaction tx,string sql,params (string,object?)[] p)
    {
        using var c=Command(db,tx,sql,p);return (long)(c.ExecuteScalar()??throw new InvalidOperationException("Запис не створено."));
    }
    static List<T> Query<T>(SqliteConnection db,SqliteTransaction? tx,string sql,Func<SqliteDataReader,T> read,params (string,object?)[] values)
    {
        using var cmd=Command(db,tx,sql,values);using var r=cmd.ExecuteReader();List<T> rows=[];
        while(r.Read())rows.Add(read(r));return rows;
    }
    T Write<T>(Func<SqliteConnection,SqliteTransaction,T> action,string onConstraint)
    {
        using var c=Open();using var tx=c.BeginTransaction();
        try{T result=action(c,tx);tx.Commit();return result;}
        catch(SqliteException ex)when(ex.SqliteErrorCode==19){throw new InvalidOperationException(onConstraint,ex);}
    }
    public void Initialize(bool demo=true)
    {
        using var c=Open();using var tx=c.BeginTransaction();
        using var version=Command(c,tx,"PRAGMA user_version");
        long old=(long)(version.ExecuteScalar()??0L);
        if(old>Schema)throw new NotSupportedException("Файл створено в новішій версії застосунку.");
        if(old==0)
        {
            Run(c,tx,"""
              CREATE TABLE rooms(
                id INTEGER PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE);
              CREATE TABLE boxes(
                id INTEGER PRIMARY KEY, room_id INTEGER NOT NULL REFERENCES rooms(id) ON DELETE RESTRICT,
                name TEXT NOT NULL, name_key TEXT NOT NULL, note TEXT NOT NULL, UNIQUE(room_id,name_key));
              CREATE TABLE items(
                id INTEGER PRIMARY KEY, box_id INTEGER NOT NULL REFERENCES boxes(id) ON DELETE RESTRICT,
                name TEXT NOT NULL, name_key TEXT NOT NULL, note TEXT NOT NULL, note_key TEXT NOT NULL);
              CREATE TABLE moves(
                id INTEGER PRIMARY KEY, item_id INTEGER REFERENCES items(id) ON DELETE SET NULL,
                item_name TEXT NOT NULL, source_path TEXT NOT NULL, destination_path TEXT NOT NULL, utc_time TEXT NOT NULL);
              CREATE INDEX ix_boxes_room ON boxes(room_id);
              CREATE INDEX ix_items_box ON items(box_id);
              CREATE INDEX ix_moves_item ON moves(item_id);
              PRAGMA user_version=1;
              """);
            if(demo)Seed(c,tx);
        }
        tx.Commit();
    }
    static string Name(string value)
    {
        var s=value.Trim();
        if(s.Length is 0 or >80)throw new ArgumentException("Введіть назву від 1 до 80 символів.");
        return s;
    }
    static string Note(string value)
    {
        var s=value.Trim();
        if(s.Length>400)throw new ArgumentException("Нотатка має містити не більше ніж 400 символів.");
        return s;
    }
    static string Key(string value)=>Regex.Replace(value.Normalize(NormalizationForm.FormKC).ToLowerInvariant()
       .Replace('’','\'').Replace('ʼ','\'').Replace('‐','-').Replace('‑','-'),@"\s+"," ").Trim();
    static long AddRoom(SqliteConnection c,SqliteTransaction tx,string name)=>
       Insert(c,tx,"INSERT INTO rooms(name,name_key) VALUES($n,$k) RETURNING id",("$n",name),("$k",Key(name)));
    static long AddBox(SqliteConnection c,SqliteTransaction tx,long room,string name,string note)=>
       Insert(c,tx,"INSERT INTO boxes(room_id,name,name_key,note) VALUES($r,$n,$k,$m) RETURNING id",("$r",room),("$n",name),("$k",Key(name)),("$m",note));
    static long AddItem(SqliteConnection c,SqliteTransaction tx,long box,string name,string note)=>
       Insert(c,tx,"INSERT INTO items(box_id,name,name_key,note,note_key) VALUES($b,$n,$k,$m,$mk) RETURNING id",("$b",box),("$n",name),("$k",Key(name)),("$m",note),("$mk",Key(note)));
    static void Seed(SqliteConnection c,SqliteTransaction tx)
    {
        var room=AddRoom(c,tx,"Кабінет");
        var office=AddBox(c,tx,room,"Синя коробка","Верхня шухляда");
        var papers=AddBox(c,tx,room,"Папери","Полиця біля столу");
        var hall=AddBox(c,tx,AddRoom(c,tx,"Передпокій"),"Щоденне","Полиця біля дверей");
        var stock=AddBox(c,tx,AddRoom(c,tx,"Комора"),"Запаси","Нижня полиця");
        AddItem(c,tx,office,"Зарядка USB-C","Білий блок і кабель");
        AddItem(c,tx,office,"Навушники","У чорному чохлі");
        AddItem(c,tx,papers,"Блокнот","Зелена обкладинка");
        AddItem(c,tx,hall,"Ліхтарик","Малий акумуляторний");
        AddItem(c,tx,stock,"Батарейки AA","Дві нерозкриті пачки");
    }

    public long CreateRoom(string name)=>Write((c,tx)=>AddRoom(c,tx,Name(name)),"Кімната з такою назвою вже є.");
    public long CreateBox(long room,string name,string note="")=>Write((c,tx)=>AddBox(c,tx,room,Name(name),Note(note)),
        "Перевірте, чи існує кімната і чи немає в ній коробки з такою назвою.");
    public long CreateItem(long box,string name,string note="")=>Write((c,tx)=>AddItem(c,tx,box,Name(name),Note(note)),"Такої коробки немає.");

    public void RenameRoom(long id,string value)
    {
        string n=Name(value);
        Write((c,tx)=>Require(Run(c,tx,"UPDATE rooms SET name=$n,name_key=$k WHERE id=$id",("$n",n),("$k",Key(n)),("$id",id))),
            "Кімната з такою назвою вже є.");
    }
    public void EditBox(long id,string value,string note)
    {
        string n=Name(value),m=Note(note);
        Write((c,tx)=>Require(Run(c,tx,"UPDATE boxes SET name=$n,name_key=$k,note=$m WHERE id=$id",("$n",n),("$k",Key(n)),("$m",m),("$id",id))),
            "Коробка з такою назвою вже є в кімнаті.");
    }
    public void EditItem(long id,string value,string note)
    {
        string n=Name(value),m=Note(note);
        Write((c,tx)=>Require(Run(c,tx,"UPDATE items SET name=$n,name_key=$k,note=$m,note_key=$mk WHERE id=$id",("$n",n),("$k",Key(n)),("$m",m),("$mk",Key(m)),("$id",id))),"Запис не вдалося змінити.");
    }
    static int Require(int rows)=>rows==1?rows:throw new KeyNotFoundException("Запису більше немає.");
    public void DeleteRoom(long id)=>Write((c,tx)=>Require(Run(c,tx,"DELETE FROM rooms WHERE id=$id",("$id",id))),
        "Кімната ще має коробки. Спочатку приберіть їх.");
    public void DeleteBox(long id)=>Write((c,tx)=>Require(Run(c,tx,"DELETE FROM boxes WHERE id=$id",("$id",id))),
        "Коробка ще містить речі. Спочатку перемістіть або видаліть їх.");
    public void DeleteItem(long id)=>Write((c,tx)=>Require(Run(c,tx,"DELETE FROM items WHERE id=$id",("$id",id))),
        "Річ не вдалося видалити.");

    const string BoxesSql="""
      SELECT b.id,b.room_id,r.name,b.name,b.note,(SELECT count(*) FROM items i WHERE i.box_id=b.id)
      FROM boxes b JOIN rooms r ON r.id=b.room_id
      """;
    const string ItemsSql="""
      SELECT i.id,i.box_id,r.name,b.name,i.name,i.note
      FROM items i JOIN boxes b ON b.id=i.box_id JOIN rooms r ON r.id=b.room_id
      """;
    static Box MapBox(SqliteDataReader r)=>new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetInt32(5));
    static Item MapItem(SqliteDataReader r)=>new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5));
    static Item? ItemById(SqliteConnection c,SqliteTransaction? tx,long id)=>Query(c,tx,ItemsSql+" WHERE i.id=$id",MapItem,("$id",id)).SingleOrDefault();

    public IReadOnlyList<Room> Rooms()
    {
        using var c=Open();
        return Query(c,null,"SELECT r.id,r.name,(SELECT count(*) FROM boxes b WHERE b.room_id=r.id) FROM rooms r ORDER BY r.name_key,r.id",
            r=>new Room(r.GetInt64(0),r.GetString(1),r.GetInt32(2)));
    }
    public IReadOnlyList<Box> Boxes(long? room=null)
    {
        using var c=Open();
        return Query(c,null,BoxesSql+" WHERE ($r IS NULL OR r.id=$r) ORDER BY r.name_key,b.name_key,b.id",MapBox,("$r",room));
    }
    public IReadOnlyList<Item> Items(long box)
    {
        using var c=Open();return Query(c,null,ItemsSql+" WHERE b.id=$id ORDER BY i.name_key,i.id",MapItem,("$id",box));
    }
    public Item? GetItem(long id){using var c=Open();return ItemById(c,null,id);}
    public IReadOnlyList<Item> Find(string query)
    {
        var tokens=Key(query).Split(' ',StringSplitOptions.RemoveEmptyEntries).Take(12).Distinct().ToArray();
        using var c=Open();
        var values=tokens.Select((x,i)=>("$q"+i,(object?)x)).ToArray();
        // SQLite's NOCASE handles ASCII only. Store normalized Unicode keys, then use literal, parameterized matches.
        const string fields="i.name_key || ' ' || i.note_key || ' ' || b.name_key || ' ' || r.name_key";
        string where=tokens.Length==0?"": " WHERE "+string.Join(" AND ",values.Select(x=>$"instr({fields},{x.Item1})>0"));
        return Query(c,null,ItemsSql+where+" ORDER BY i.name_key,i.id",MapItem,values);
    }
    public bool Move(long item,long destination)
    {
        return Write((c,tx)=>{
            var from=ItemById(c,tx,item)??throw new KeyNotFoundException("Речі більше немає.");
            if(from.BoxId==destination)return false;
            var target=Query(c,tx,BoxesSql+" WHERE b.id=$id",MapBox,("$id",destination)).SingleOrDefault()
                ??throw new KeyNotFoundException("Коробки більше немає.");
            Require(Run(c,tx,"UPDATE items SET box_id=$box WHERE id=$id",("$box",destination),("$id",item)));
            Run(c,tx,"INSERT INTO moves(item_id,item_name,source_path,destination_path,utc_time) VALUES($i,$n,$f,$t,$at)",
                ("$i",item),("$n",from.Name),("$f",from.Location),("$t",target.Location),("$at",clock().ToUniversalTime().ToString("O",CultureInfo.InvariantCulture)));
            return true;
        },"Переміщення не збережено. Попереднє місце не змінено.");
    }
    public IReadOnlyList<Movement> History()
    {
        using var c=Open();
        return Query(c,null,"SELECT id,item_id,item_name,source_path,destination_path,utc_time FROM moves ORDER BY utc_time DESC,id DESC",
            r=>new Movement(r.GetInt64(0),r.IsDBNull(1)?null:r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetString(4),
                DateTimeOffset.Parse(r.GetString(5),CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind)));
    }
}
