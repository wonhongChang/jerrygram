using Infrastructure.Services;
using Xunit;

namespace Infrastructure.Tests;

public class SearchTrendWindowTests
{
    private static readonly DateTime End = new(2026, 12, 16, 14, 37, 0, DateTimeKind.Utc);

    [Fact]
    public void AdjacentWindows_CountEachBoundaryEventOnce()
    {
        var start = End.AddHours(-12);
        var split = End.AddHours(-6);
        var counts = new SearchTrendCounts(start, End, split);
        counts.Add(start.AddMilliseconds(-1), "outside", 1);
        counts.Add(start, "walk", 2);
        counts.Add(split.AddMilliseconds(-1), "walk", 4);
        counts.Add(split, "walk", 1);
        counts.Add(End.AddMilliseconds(-1), "walk", 7);
        counts.Add(End, "outside", 1);

        Assert.Equal(6, Assert.Single(counts.Previous).Value);
        Assert.Equal(8, Assert.Single(counts.Current).Value);
    }

    [Fact]
    public void Trending_BoundaryRecordChangesTheLeaderOnlyWhenItEntersTheCurrentWindow()
    {
        var split = End.AddHours(-6);
        var counts = new SearchTrendCounts(End.AddHours(-12), End, split);
        counts.Add(split.AddHours(-1), "coffee", 10);
        counts.Add(split.AddHours(-1), "walk", 2);
        counts.Add(split.AddHours(1), "coffee", 11);
        counts.Add(split.AddHours(1), "walk", 7);

        string Leader() => SearchTrendRanking.Trending(counts.Current, counts.Previous, 1, End).Single().SearchTerm;
        Assert.Equal("walk", Leader());
        counts.Add(split.AddMilliseconds(-1), "walk", 4);
        Assert.Equal("coffee", Leader());
        counts.Add(split, "walk", 1);
        Assert.Equal("walk", Leader());
    }

    [Theory]
    [InlineData(60, 37, 13, 3)]
    [InlineData(60, 0, 12, 0)]
    [InlineData(15, 37, 49, 3)]
    [InlineData(90, 37, 9, 3)]
    public void Buckets_OnlyReadTimingsForBucketsCrossingACutoff(
        int minutes, int endMinute, int bucketCount, int partialCount)
    {
        var width = TimeSpan.FromMinutes(minutes);
        var end = End.AddMinutes(endMinute - End.Minute);
        var start = end.AddHours(-12);
        var counts = new SearchTrendCounts(start, end, end.AddHours(-6));
        var buckets = SearchTrendWindow.Buckets(start, end, width).ToArray();

        Assert.Equal(bucketCount, buckets.Length);
        Assert.Equal(bucketCount, buckets.Distinct().Count());
        Assert.Equal(partialCount, buckets.Count(bucket => counts.IsPartial(bucket, width)));
        Assert.All(buckets, bucket => Assert.True(bucket < end && bucket + width > start));
    }

    [Fact]
    public void Popular_UsesTheSameMillisecondCutoffAcrossMidnight()
    {
        var end = SearchTrendWindow.End(new DateTimeOffset(End).ToOffset(TimeSpan.FromHours(9)).AddTicks(9999));
        Assert.Equal(End, end);
        var start = end.AddDays(-1);
        var counts = new SearchTrendCounts(start, end, start);
        counts.Add(start.AddMilliseconds(-1), "coffee", 8);
        counts.Add(start, "coffee", 1);
        counts.Add(end.AddMilliseconds(-1), "coffee", 2);
        counts.Add(end, "coffee", 4);

        Assert.Equal(3, Assert.Single(counts.Current).Value);
        Assert.Empty(counts.Previous);
    }
}
