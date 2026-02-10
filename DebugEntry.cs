namespace TcpDebug;

public sealed class DebugEntry
{
    public int Index { get; set; }
    public DateTime Timestamp { get; set; }
    public string SourceIp { get; set; } = "";
    public string Message { get; set; } = "";

    public string TimestampFormatted => Timestamp.ToString("HH:mm:ss.fff");

    public string ToTranscriptLine() =>
        $"#{Index}\t{Timestamp:yyyy-MM-dd HH:mm:ss.fff}\t{SourceIp}\t{Message}";

    public static DebugEntry? FromTranscriptLine(string line)
    {
        if (!line.StartsWith('#')) return null;
        var parts = line[1..].Split('\t', 4);
        if (parts.Length < 4) return null;
        if (!int.TryParse(parts[0], out var index)) return null;
        return new DebugEntry
        {
            Index = index,
            Timestamp = DateTime.TryParse(parts[1], out var ts) ? ts : DateTime.MinValue,
            SourceIp = parts[2],
            Message = parts[3]
        };
    }
}
