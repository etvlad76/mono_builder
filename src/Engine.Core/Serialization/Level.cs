using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.World;

namespace Engine.Core.Serialization;

/// <summary>A complete authored level: its grid, its layers, and every actor in it.</summary>
public sealed class Level
{
    public Level(string name, TileMap map, ActorRegistry actors)
    {
        Name = name;
        Map = map ?? throw new ArgumentNullException(nameof(map));
        Actors = actors ?? throw new ArgumentNullException(nameof(actors));
    }

    public string Name { get; set; }

    public TileMap Map { get; }

    public ActorRegistry Actors { get; }

    /// <summary>The level's background track and tempo grid, or null for a silent level.</summary>
    public MusicTrack? Music { get; set; }
}
