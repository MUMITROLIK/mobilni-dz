using System.Text.Json;
namespace TileLab.Logic;
public enum Direction { Left, Right, Up, Down }
public record Snapshot([property:System.Text.Json.Serialization.JsonRequired] int[] Cells, [property:System.Text.Json.Serialization.JsonRequired] long Score, [property:System.Text.Json.Serialization.JsonRequired] long Best);
public sealed class Board
{
    readonly int[] cells;
    readonly Random random;
    public long Score { get; private set; }
    public long Best { get; private set; }
    public int this[int row, int col] => cells[row * 4 + col];
    public bool Won => cells.Any(x => x >= 2048);
    public bool Stuck => !cells.Contains(0) && !Enumerable.Range(0,16).Any(i =>
        cells[i] < (1 << 30) && ((i%4 < 3 && cells[i] == cells[i+1]) || (i/4 < 3 && cells[i] == cells[i+4])));
    public Board(Snapshot s, Random? random = null)
    {
        if (s.Cells is not {Length:16} || s.Cells.Any(x => x < 0 || x == 1 || (x & (x-1)) != 0) || s.Score < 0 || s.Best < s.Score)
            throw new ArgumentException("Некоректний стан поля.");
        cells = (int[])s.Cells.Clone(); Score = s.Score; Best = s.Best; this.random = random ?? Random.Shared;
    }
    public static Board New(long best = 0, Random? rng = null)
    {
        var b = new Board(new(new int[16], 0, best), rng); b.Spawn(); b.Spawn(); return b;
    }
    public Snapshot Export() => new((int[])cells.Clone(), Score, Best);
    public string Encode() => JsonSerializer.Serialize(Export());
    public static Board Decode(string json) { var s = JsonSerializer.Deserialize<Snapshot>(json) ?? throw new JsonException(); var b = new Board(s); if (!s.Cells.Any(v => v > 0)) throw new ArgumentException("Порожня партія."); return b; }
    void Spawn()
    {
        int[] empty = Enumerable.Range(0,16).Where(i => cells[i] == 0).ToArray();
        if (empty.Length > 0) cells[empty[random.Next(empty.Length)]] = random.Next(10) == 0 ? 4 : 2;
    }
    // Move a line toward index 0. Read from the compact input and never merge from the output.
    public static (int[] Values, long Points) Collapse(params int[] line)
    {
        if (line.Length != 4) throw new ArgumentException("Потрібні чотири клітинки.");
        int[] input = line.Where(x=>x!=0).ToArray(), output = new int[4]; long points=0;
        for(int i=0, j=0; i<input.Length; ++i, ++j)
        {
            int value=input[i];
            if (i+1 < input.Length && input[i+1]==value && value < (1 << 30)) { value=checked(value*2); points+=value; i++; }
            output[j]=value;
        }
        return (output, points);
    }
    static int Id(Direction d, int a, int b) => d switch {
        Direction.Left => 4*a+b, Direction.Right => 4*a+3-b, Direction.Up => 4*b+a, Direction.Down => 4*(3-b)+a,
        _ => throw new ArgumentOutOfRangeException(nameof(d))
    };
    public bool Move(Direction d)
    {
        bool changed=false; long gains=0;
        for (int a=0;a<4;a++)
        {
            int[] ids=Enumerable.Range(0,4).Select(b=>Id(d,a,b)).ToArray();
            var (line,points)=Collapse(ids.Select(i=>cells[i]).ToArray()); gains+=points;
            for (int b=0;b<4;b++) { if(cells[ids[b]]!=line[b]) changed=true; cells[ids[b]]=line[b]; }
        }
        if(!changed) return false;
        Score = Score > long.MaxValue-gains ? long.MaxValue : Score+gains; Best=Math.Max(Best,Score); Spawn(); return true;
    }
}
