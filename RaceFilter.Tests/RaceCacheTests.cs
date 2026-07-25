using RaceFilter.Core;
using Xunit;

namespace RaceFilter.Tests;

public class RaceCacheTests
{
    [Fact]
    public void RecordThenTryGet_ReturnsRaceAndGender()
    {
        var cache = new RaceCache();
        cache.Record("Lala Fell", 33, 3, 1, nowUtc: 100);
        Assert.True(cache.TryGet("Lala Fell", 33, out var race, out var gender));
        Assert.Equal(3, race);
        Assert.Equal(1, gender);
    }

    [Fact]
    public void TryGet_UnknownPlayer_ReturnsFalse()
    {
        var cache = new RaceCache();
        Assert.False(cache.TryGet("No Body", 33, out _, out _));
    }

    [Fact]
    public void SameNameDifferentWorld_AreDistinct()
    {
        var cache = new RaceCache();
        cache.Record("Lala Fell", 33, 3, 1, 100);
        Assert.False(cache.TryGet("Lala Fell", 34, out _, out _));
    }

    [Fact]
    public void Record_UpdatesExistingEntry()
    {
        var cache = new RaceCache();
        cache.Record("Fanta Sia", 33, 3, 0, 100);
        cache.Record("Fanta Sia", 33, 5, 0, 200); // fantasia'd to Roegadyn
        Assert.True(cache.TryGet("Fanta Sia", 33, out var race, out _));
        Assert.Equal(5, race);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void OverCapacity_EvictsOldestEntries()
    {
        var cache = new RaceCache(capacity: 10);
        for (var i = 0; i < 11; i++)
        {
            cache.Record($"Player {i}", 33, 3, 0, nowUtc: i);
        }

        Assert.True(cache.Count <= 10);
        Assert.False(cache.TryGet("Player 0", 33, out _, out _)); // oldest evicted
        Assert.True(cache.TryGet("Player 10", 33, out _, out _)); // newest kept
    }

    [Fact]
    public void ExportAndSeed_RoundTrips()
    {
        var cache = new RaceCache();
        cache.Record("Lala Fell", 33, 3, 1, 100);
        var restored = new RaceCache(seed: cache.Export());
        Assert.True(restored.TryGet("Lala Fell", 33, out var race, out _));
        Assert.Equal(3, race);
    }

    [Fact]
    public void Clear_EmptiesCache()
    {
        var cache = new RaceCache();
        cache.Record("Lala Fell", 33, 3, 1, 100);
        cache.Clear();
        Assert.Equal(0, cache.Count);
    }
}
