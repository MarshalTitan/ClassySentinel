using SentinelCore.UI;

namespace ClassySentinel;

// Keep gear-set identity, position and migration logic independent of the UI library.
public sealed partial class Configuration
{
    public ObsidianOptions Design { get; set; } = new();
}
