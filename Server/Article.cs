using MemoryPack;

namespace Server
{
    [MemoryPackable]
    public partial struct Article
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public bool Propaganda { get; set; }
    }
}