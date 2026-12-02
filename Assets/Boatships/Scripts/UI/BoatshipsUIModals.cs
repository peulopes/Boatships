using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Screens that take the keyboard, from lowest to highest. A screen may act on a key only when nothing
    /// above it is open.</summary>
    public enum BoatshipsUILayer
    {
        /// <summary>Nothing modal is open: sailing, walking, the world map and their HUDs.</summary>
        Gameplay = 0,
        /// <summary>A story menu (town, tavern, battle choices) on the menu canvas.</summary>
        StoryMenu = 1,
        /// <summary>The campaign panel (Esc): settings, contracts, guide.</summary>
        CampaignPanel = 2,
        MainMenu = 3,
        /// <summary>Opened from the main menu, so it sits above it.</summary>
        CharacterCreation = 4
    }

    /// <summary>Decides which screen owns the keyboard, so one key press is handled by one screen only. Each modal
    /// screen registers once how to tell that it is open; every hotkey handler asks <see cref="KeysFor"/> (or
    /// <see cref="GameplayKeys"/>) before acting. Nothing needs pushing or popping, so a screen closed by any route
    /// can never leave the keyboard locked.</summary>
    public static class BoatshipsUIModals
    {
        private struct Entry
        {
            public UnityEngine.Object Owner;
            public BoatshipsUILayer Layer;
            public Func<bool> IsOpen;
        }

        private static readonly List<Entry> entries = new List<Entry>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => entries.Clear();

        /// <summary>Registers a screen. Call once (Start/Configure) and <see cref="Unregister"/> in OnDestroy.</summary>
        public static void Register(UnityEngine.Object owner, BoatshipsUILayer layer, Func<bool> isOpen)
        {
            if (owner == null || isOpen == null || layer == BoatshipsUILayer.Gameplay) return;
            entries.Add(new Entry { Owner = owner, Layer = layer, IsOpen = isOpen });
        }

        public static void Unregister(UnityEngine.Object owner)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
                if (entries[i].Owner == owner || entries[i].Owner == null) entries.RemoveAt(i);
        }

        /// <summary>The highest layer open right now (Gameplay when none is).</summary>
        public static BoatshipsUILayer Top
        {
            get
            {
                BoatshipsUILayer top = BoatshipsUILayer.Gameplay;
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    Entry entry = entries[i];
                    // A destroyed screen (scene reload) cannot be open; drop it.
                    if (entry.Owner == null) { entries.RemoveAt(i); continue; }
                    if (entry.Layer > top && entry.IsOpen()) top = entry.Layer;
                }
                return top;
            }
        }

        /// <summary>True when a screen on <paramref name="layer"/> may act on a key: nothing above it is open and
        /// no text field has focus.</summary>
        public static bool KeysFor(BoatshipsUILayer layer) => Top <= layer && !BoatshipsUI.Typing;

        /// <summary>True when sailing, walking and map keys may act: no modal screen is open and nobody is typing.</summary>
        public static bool GameplayKeys => KeysFor(BoatshipsUILayer.Gameplay);
    }
}
