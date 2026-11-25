using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Maths;
using Engine.Core.Serialization;
using Engine.Core.World;

namespace Engine.Runtime.Editor;

/// <summary>
/// The level the editor opens when there is nothing saved yet. Also supplies the tile catalog,
/// which every load needs so tile ids keep their names and solidity.
/// </summary>
public static class DemoLevel
{
    public static TileCatalog CreateCatalog() =>
        new TileCatalog()
            .Define(1, "floor")
            .Define(2, "wall", solid: true);

    public static Level Create()
    {
        var map = new TileMap(30, 18, 32, CreateCatalog());
        BuildMap(map);

        var actors = new ActorRegistry();
        actors.Spawn(new ActorSpawn("player", map.CellCenter(new GridPos(15, 9)), Facing.Down, "idle", "skins/template.png", 0, "player"));
        actors.Spawn(new ActorSpawn("slime", map.CellCenter(new GridPos(9, 5)), Facing.Left, "idle", "proc:slime", 0, "slime_01"));
        actors.Spawn(new ActorSpawn("crate", map.CellCenter(new GridPos(17, 9)), Facing.Down, "idle", "proc:crate", 0, "crate_01"));
        actors.Spawn(new ActorSpawn("npc", map.CellCenter(new GridPos(13, 9)), Facing.Right, "idle", "proc:elder", 0, "elder_01", "elder_intro"));

        return new Level("level01", map, actors)
        {
            Music = new MusicTrack
            {
                Id = "proc:metronome",
                Bpm = 120d,
                BeatsPerBar = 4,
                Volume = 0.6f,
                Loop = true,
            },
        };
    }

    private static void BuildMap(TileMap map)
    {
        var floor = map.AddLayer("floor");
        var walls = map.AddLayer("walls");

        floor.Fill(new TileId(1));

        for (var x = 0; x < map.Width; x++)
        {
            walls[x, 0] = new TileId(2);
            walls[x, map.Height - 1] = new TileId(2);
        }

        for (var y = 0; y < map.Height; y++)
        {
            walls[0, y] = new TileId(2);
            walls[map.Width - 1, y] = new TileId(2);
        }

        for (var y = 4; y <= 7; y++)
        {
            for (var x = 6; x <= 9; x++)
            {
                walls[x, y] = new TileId(2);
            }
        }

        for (var x = 18; x <= 24; x++)
        {
            walls[x, 8] = new TileId(2);
        }
    }
}
