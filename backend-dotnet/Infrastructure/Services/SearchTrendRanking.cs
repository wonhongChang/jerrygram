using Application.DTOs;

namespace Infrastructure.Services;

internal static class SearchTrendRanking
{
    public static string Normalize(string? term) => term?.Trim().ToLowerInvariant() ?? string.Empty;

    public static List<PopularSearchDto> Popular(
        IReadOnlyDictionary<string, long> counts, int limit, DateTime endTime) =>
        counts.OrderByDescending(item => item.Value)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select((item, index) => Result(item.Key, item.Value, index, endTime, "stable"))
            .ToList();

    public static List<PopularSearchDto> Trending(
        IReadOnlyDictionary<string, long> current,
        IReadOnlyDictionary<string, long> previous,
        int limit,
        DateTime endTime) =>
        current.Select(item => new
            {
                Term = item.Key,
                Count = item.Value,
                Delta = item.Value - previous.GetValueOrDefault(item.Key)
            })
            .Where(item => item.Delta > 0)
            .OrderByDescending(item => item.Delta)
            .ThenByDescending(item => item.Count)
            .ThenBy(item => item.Term, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select((item, index) => Result(item.Term, item.Count, index, endTime, "rising"))
            .ToList();

    private static PopularSearchDto Result(string term, long count, int index, DateTime endTime, string category) =>
        new()
        {
            SearchTerm = term,
            Count = count,
            Rank = index + 1,
            LastSearched = endTime,
            Category = category
        };
}
