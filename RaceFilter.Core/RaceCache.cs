namespace RaceFilter.Core;

public sealed class RaceCache
{
    public const int DefaultCapacity = 5000;

    private readonly int capacity;
    private readonly Dictionary<string, Entry> entries;

    public sealed class Entry
    {
        public byte Race { get; set; }
        public byte Gender { get; set; }
        public long LastSeenUtc { get; set; }
    }

    public RaceCache(int capacity = DefaultCapacity, Dictionary<string, Entry>? seed = null)
    {
        this.capacity = capacity;
        this.entries = seed is null ? new Dictionary<string, Entry>() : new Dictionary<string, Entry>(seed);
    }

    public int Count => this.entries.Count;

    public static string Key(string name, uint worldId) => $"{name}@{worldId}";

    public void Record(string name, uint worldId, byte race, byte gender, long nowUtc)
    {
        var key = Key(name, worldId);
        if (this.entries.TryGetValue(key, out var entry))
        {
            entry.Race = race;
            entry.Gender = gender;
            entry.LastSeenUtc = nowUtc;
            return;
        }

        if (this.entries.Count >= this.capacity)
        {
            this.Evict();
        }

        this.entries[key] = new Entry { Race = race, Gender = gender, LastSeenUtc = nowUtc };
    }

    public bool TryGet(string name, uint worldId, out byte race, out byte gender)
    {
        if (this.entries.TryGetValue(Key(name, worldId), out var entry))
        {
            race = entry.Race;
            gender = entry.Gender;
            return true;
        }

        race = 0;
        gender = 0;
        return false;
    }

    public void Clear() => this.entries.Clear();

    public Dictionary<string, Entry> Export() => new(this.entries);

    // Drop the oldest 10% so eviction is amortized rather than per-insert.
    private void Evict()
    {
        var toRemove = Math.Max(1, this.capacity / 10);
        foreach (var key in this.entries
                     .OrderBy(kv => kv.Value.LastSeenUtc)
                     .Take(toRemove)
                     .Select(kv => kv.Key)
                     .ToList())
        {
            this.entries.Remove(key);
        }
    }
}
