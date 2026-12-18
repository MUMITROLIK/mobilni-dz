using System.Text;
using System.Text.Json;
namespace TileLab.Logic;

// A deliberate checkpoint, not an autosave. Move a fully flushed sibling into place.
public sealed class SaveFile(string directory)
{
    public string FileName { get; } = Path.Combine(directory, "checkpoint.v2.json");
    public bool Exists => File.Exists(FileName);
    public Board Read()
    {
        using var stream = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length is < 2 or > 8192) throw new InvalidDataException("Недопустимий розмір збереження.");
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        return Board.Decode(reader.ReadToEnd());
    }
    public void Write(Board board)
    {
        Directory.CreateDirectory(directory);
        string tmp = Path.Combine(directory, ".2048-" + Guid.NewGuid().ToString("N") + ".tmp");
        try {
            var bytes = Encoding.UTF8.GetBytes(board.Encode());
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                stream.Write(bytes); stream.Flush(true);
            }
            File.Move(tmp, FileName, overwrite:true);
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
