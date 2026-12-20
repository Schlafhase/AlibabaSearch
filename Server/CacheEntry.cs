using MemoryPack;

namespace Server;

[MemoryPackable]
partial class CacheEntry
{
    public bool Censored {get; set;}
    public required List<Article> Results { get; set; }
    private long _lastAccessed;
    public long LastAccessed
    {
        get => _lastAccessed;
        set => _lastAccessed = value;
    }

    public void UpdateLastAccessed()
    {
        Interlocked.Exchange(ref _lastAccessed, DateTime.Now.Ticks);
    }
}
