namespace Infrastructure.Services;

internal static class SearchTrendWindow
{
    // Elasticsearch @timestamp has millisecond precision. Both readers use [start, end).
    public static DateTime End(DateTimeOffset now) =>
        DateTimeOffset.FromUnixTimeMilliseconds(now.ToUnixTimeMilliseconds()).UtcDateTime;

    public static DateTime Floor(DateTime utc, TimeSpan width) =>
        new(utc.Ticks - utc.Ticks % width.Ticks, DateTimeKind.Utc);

    public static IEnumerable<DateTime> Buckets(DateTime start, DateTime end, TimeSpan width)
    {
        for (var bucket = Floor(start, width); bucket < end; bucket += width)
            yield return bucket;
    }
}

internal sealed class SearchTrendCounts(DateTime start, DateTime end, DateTime split)
{
    public Dictionary<string, long> Current { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, long> Previous { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsPartial(DateTime bucket, TimeSpan width) =>
        bucket < start || bucket + width > end || (bucket < split && bucket + width > split);

    public void Add(DateTime timestamp, string term, long count)
    {
        if (timestamp < start || timestamp >= end || string.IsNullOrWhiteSpace(term)) return;
        var target = timestamp < split ? Previous : Current;
        target[term] = target.GetValueOrDefault(term) + count;
    }
}
