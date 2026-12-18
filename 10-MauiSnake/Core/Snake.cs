namespace SnakeCourse.Logic;

public readonly record struct Cell(int X,int Y);
public enum Direction { Up, Down, Left, Right }
public enum EndState { InProgress, Wall, Body, Full }

public sealed class Snake
{
    readonly List<Cell> body;
    readonly Random random;
    Direction? pending;
    public int Width { get; }
    public int Height { get; }
    public Direction Heading { get; private set; }
    public Direction Chosen => pending ?? Heading;
    public Cell Head => body[^1];
    public Cell? Fruit { get; private set; }
    public EndState State { get; private set; }
    public int Score { get; private set; }
    public int Steps { get; private set; }
    public IReadOnlyList<Cell> Body { get; }

    public Snake(int width=14,int height=12,Random? rng=null)
        : this(width,height,[new(width/2-2,height/2),new(width/2-1,height/2),new(width/2,height/2)],Direction.Right,null,rng) {}

    public Snake(int width,int height,IEnumerable<Cell> startingBody,Direction heading,Cell? fruit,Random? rng=null)
    {
        if(width is < 4 or > 40 || height is < 4 or > 40)throw new ArgumentOutOfRangeException(nameof(width));
        Width=width; Height=height; Heading=heading; random=rng??Random.Shared;
        body=startingBody.ToList();Body=body.AsReadOnly();
        if (body.Count==0 || body.Any(p=>!Contains(p)) || body.Distinct().Count()!=body.Count ||
            body.Zip(body.Skip(1)).Any(pair=>Math.Abs(pair.First.X-pair.Second.X)+Math.Abs(pair.First.Y-pair.Second.Y)!=1))
            throw new ArgumentException("Клітинки змійки мають бути в межах поля й торкатися одна одної.");
        if(!Enum.IsDefined(heading))throw new ArgumentOutOfRangeException(nameof(heading));
        if(fruit is Cell at && (!Contains(at)||body.Contains(at)))throw new ArgumentException("Їжа має бути у вільній клітинці.");
        Fruit=fruit??PlaceFruit();
        State=Fruit is null?EndState.Full:EndState.InProgress;
    }

    bool Contains(Cell p)=>p.X>=0&&p.X<Width&&p.Y>=0&&p.Y<Height;
    Cell? PlaceFruit()
    {
        var busy=body.ToHashSet();
        var empty=new List<Cell>();
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){var c=new Cell(x,y);if(!busy.Contains(c))empty.Add(c);}
        return empty.Count==0?null:empty[random.Next(empty.Count)];
    }
    static bool Opposite(Direction a,Direction b)=>(a,b) switch
    {
        (Direction.Up,Direction.Down) or (Direction.Down,Direction.Up) or
        (Direction.Left,Direction.Right) or (Direction.Right,Direction.Left) => true,
        _=>false
    };
    public bool Choose(Direction next)
    {
        if(State!=EndState.InProgress||!Enum.IsDefined(next)||Opposite(Heading,next))return false;
        // Compare with the last actual movement. Several key presses cannot sneak in a U-turn.
        pending=next;
        return true;
    }
    public bool Tick()
    {
        if(State!=EndState.InProgress)return false;
        Heading=Chosen;pending=null;
        Cell next=Heading switch
        {
            Direction.Up=>Head with{Y=Head.Y-1},Direction.Down=>Head with{Y=Head.Y+1},
            Direction.Left=>Head with{X=Head.X-1},_=>Head with{X=Head.X+1}
        };
        bool grow=Fruit==next;
        if(!Contains(next)){State=EndState.Wall;return false;}
        if(body.Skip(grow?0:1).Contains(next)){State=EndState.Body;return false;}
        if(!grow)body.RemoveAt(0);
        body.Add(next);Steps++;
        if(grow)
        {
            Score+=10;
            Fruit=PlaceFruit();
            if(Fruit is null)State=EndState.Full;
        }
        return true;
    }
}
