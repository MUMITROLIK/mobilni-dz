using TileLab.Logic;
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name); Console.WriteLine("PASS "+name); count++;}
bool Line(int[] a,int[] b,int points){var c=Board.Collapse(a);return c.Values.SequenceEqual(b)&&c.Points==points;}
Check(Line([2,2,2,2],[4,4,0,0],8),"two independent merges");
Check(Line([2,2,4,0],[4,4,0,0],4),"no double merge");
Check(Line([2,0,2,4],[4,4,0,0],4),"skip spaces");
Check(Line([0,2,2,2],[4,2,0,0],4),"first pair only");
Check(Line([2,4,8,16],[2,4,8,16],0),"distinct stable line");
var fresh=Board.New(rng:new Random(7)); Check(fresh.Export().Cells.Count(x=>x>0)==2 && fresh.Score==0,"two starting tiles");
Board B(int[] c,long score=0,long best=0)=>new(new(c,score,best),new Random(7));
foreach(var (d,src,dest) in new[]{(Direction.Left,3,0),(Direction.Right,0,3),(Direction.Up,12,0),(Direction.Down,0,12)}){
  var c=new int[16];c[src]=8;var b=B(c);Check(b.Move(d)&&b.Export().Cells[dest]==8&&b.Export().Cells.Count(x=>x>0)==2,"move and one spawn "+d);}
var z=B([2,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]);string before=z.Encode();Check(!z.Move(Direction.Left)&&z.Encode()==before,"no-op preserves everything");
var m=B([1024,1024,0,0,0,0,0,0,0,0,0,0,0,0,0,0]);m.Move(Direction.Left);
Check(m.Won&&m.Score==2048&&m.Best==2048,"win and score");
Check(Board.Decode(m.Encode()).Encode()==m.Encode(),"JSON round trip");
var full=B([2,4,2,4,4,2,4,2,2,4,2,4,4,2,4,2]); Check(full.Stuck,"full without equal neighbours");
Check(!B([2,4,2,4,2,8,4,2,8,4,2,4,4,2,4,2]).Stuck,"vertical merge remains");
Check(Board.New(312).Best==312,"restart retains record");
bool bad=false;try{Board.Decode("{\"Cells\":[3],\"Score\":0,\"Best\":0}");}catch(ArgumentException){bad=true;} Check(bad,"invalid save rejected");
foreach(var (d,i,j,dest) in new[]{(Direction.Left,1,3,0),(Direction.Right,0,2,3),(Direction.Up,4,12,0),(Direction.Down,0,8,12)}) {
    int[] cells=new int[16];cells[i]=8;cells[j]=8;var b=B(cells); b.Move(d);
    Check(b.Export().Cells[dest]==16 && b.Score==16 && b.Best==16 && b.Export().Cells.Count(x=>x>0)==2,"edge merge "+d);
}
void Invalid(string json,string label){bool rejected=false;try{Board.Decode(json);}catch(Exception e) when(e is ArgumentException or System.Text.Json.JsonException){rejected=true;}Check(rejected,label);}
Invalid("null","reject null snapshot");
Invalid("{}","require all fields");
Invalid("{\"Cells\":[2,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],\"Best\":4}","require explicit score");
Invalid(new Board(new(new int[16],0,0)).Encode(),"reject all-empty saved game");
var limit=B([1073741824,1073741824,0,0,0,0,0,0,0,0,0,0,0,0,0,0]);Check(!limit.Move(Direction.Left),"large legal tiles do not overflow");
string folder=Path.Combine(Path.GetTempPath(),"TileLab-v2-check-"+Guid.NewGuid().ToString("N"));
try{
    var store=new SaveFile(folder);Check(!store.Exists,"no save before explicit checkpoint");
    var a=B([2,2,0,0,0,0,0,0,0,0,0,0,0,0,0,0]);string first=a.Encode();store.Write(a);
    Check(store.Exists && store.Read().Encode()==first,"atomic save round trip");
    a.Move(Direction.Left);Check(store.Read().Encode()==first,"playing does not overwrite manual checkpoint");
    store.Write(a);Check(store.Read().Encode()==a.Encode() && Directory.GetFiles(folder).Length==1,"replace existing save without stale temporary files");
    File.WriteAllText(store.FileName,"broken");bool corrupt=false;try{store.Read();}catch(System.Text.Json.JsonException){corrupt=true;} Check(corrupt,"reject damaged JSON without overwriting file");
    Check(File.ReadAllText(store.FileName)=="broken","damaged save retained until explicit replacement");
    File.WriteAllText(store.FileName,new string('X',8193));bool oversized=false; try{store.Read();}catch(InvalidDataException){oversized=true;}Check(oversized,"oversized checkpoint rejected");
}finally{var testFile=Path.Combine(folder,"checkpoint.v2.json");if(File.Exists(testFile))File.Delete(testFile);if(Directory.Exists(folder))Directory.Delete(folder);}
Console.WriteLine($"{count} checks passed.");
