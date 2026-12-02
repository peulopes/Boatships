using System;
using System.IO;
using UnityEngine;

namespace Boatships
{
    /// <summary>Which map a campaign world was generated with. Saved with each world: append, never reorder.</summary>
    public enum WorldLayout
    {
        /// <summary>The first archipelago: nine cells a side, one continent city per region (worlds saved before the globe).</summary>
        Legacy = 1,
        /// <summary>The globe: real-world continents, nine nations and free cities, ten times wider, with fog of war.</summary>
        Globe = 2
    }

    /// <summary>The world document: the layout a saved world uses.</summary>
    [Serializable]
    public sealed class WorldLayoutState
    {
        public int version = 1;
        public int layout = (int)WorldLayout.Globe;
    }

    /// <summary>Decides each world's layout once and remembers it in the world's checkpoint, so campaigns saved before the
    /// globe keep sailing their first archipelago while every new campaign gets the globe.</summary>
    public static class BoatshipsWorldLayout
    {
        /// <summary>The layout new worlds are made with.</summary>
        public const WorldLayout Current = WorldLayout.Globe;

        public static string SavePath(int seed) =>
            Path.Combine(Application.persistentDataPath, "boatships_world_v1_" + seed + ".json");

        /// <summary>The layout of the world with this seed: what its document says; otherwise the first archipelago for a
        /// world saved before layouts existed, or the current layout for a new world. A newly decided layout is staged
        /// into the world's next checkpoint.</summary>
        public static WorldLayout Resolve(int seed, bool newGame)
        {
            string path = SavePath(seed);
            // Asked first: reading the world's checkpoint below caches it, and a cached checkpoint counts as a saved world.
            bool savedBefore = false;
            try
            {
                savedBefore = !newGame && BoatshipsSaveStore.WorldExists(seed);
                if (BoatshipsSaveStore.Exists(path))
                {
                    WorldLayoutState saved = JsonUtility.FromJson<WorldLayoutState>(BoatshipsSaveStore.Read(path));
                    if (saved != null && Enum.IsDefined(typeof(WorldLayout), saved.layout)) return (WorldLayout)saved.layout;
                    throw new InvalidDataException("Unknown world layout.");
                }
            }
            catch (Exception ex)
            {
                // Leave an unreadable document alone (it may be repairable) and sail the oldest map, which every save fits.
                Debug.LogWarning("Boatships world layout could not be read: " + ex.Message);
                return WorldLayout.Legacy;
            }
            WorldLayout layout = savedBefore ? WorldLayout.Legacy : Current;
            try { BoatshipsSaveStore.Write(path, JsonUtility.ToJson(new WorldLayoutState { layout = (int)layout })); }
            catch (Exception ex) { Debug.LogWarning("Boatships world layout could not be saved: " + ex.Message); }
            return layout;
        }
    }
}
