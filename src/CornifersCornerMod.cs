using System;
using System.Collections.Generic;
using System.Linq;
using Modding;
using UnityEngine;

namespace CornifersCorner
{
    public class CornifersCornerMod : Mod, IGlobalSettings<Settings>, IMenuMod
    {
        private static readonly int[] Sizes = { 20, 24, 28, 32, 36, 40, 45, 50 };
        private static readonly int[] Zooms = { 50, 65, 80, 100, 125, 150, 200 };
        private static readonly int[] Opacities = { 30, 40, 50, 60, 70, 80, 90, 100 };
        private static readonly int[] PinSizes = { 50, 60, 70, 80, 90, 100 };
        private static readonly string[] Keys = { "None", "M", "N", "B", "V", "G", "H", "F6", "F7", "F8" };

        internal static CornifersCornerMod Instance { get; private set; }

        internal Settings Settings { get; private set; } = new Settings();
        internal MinimapController Minimap { get; private set; }

        public CornifersCornerMod() : base("Cornifer's Corner")
        {
            Instance = this;
        }

        public override string GetVersion() => "0.2.2";

        public override void Initialize()
        {
            var go = new GameObject("CornifersCorner");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Minimap = go.AddComponent<MinimapController>();
            Minimap.Init(Settings);

#if CORNIFER_DEV
            if (Environment.GetEnvironmentVariable("CORNIFER_DEV") == "1")
            {
                var dev = new GameObject("CornifersCorner Dev");
                UnityEngine.Object.DontDestroyOnLoad(dev);
                dev.AddComponent<DevDriver>();
            }
#endif
        }

        // ---- settings -------------------------------------------------------------------------

        // The API calls this from the base constructor, before Initialize.
        public void OnLoadGlobal(Settings settings) => Settings = settings ?? new Settings();

        public Settings OnSaveGlobal() => Settings;

        public bool ToggleButtonInsideMenu => false;

        public List<IMenuMod.MenuEntry> GetMenuData(IMenuMod.MenuEntry? toggleButtonEntry) => new List<IMenuMod.MenuEntry>
        {
            Choice("Minimap", "Show the minimap", new[] { "Off", "On" },
                () => Settings.Enabled ? 1 : 0, i => Settings.Enabled = i == 1),
            Choice("Size", "Height of the panel, as a part of the screen height", Percent(Sizes),
                () => Nearest(Sizes, Settings.SizePercent), i => Settings.SizePercent = Sizes[i]),
            Choice("Zoom", "Higher is closer", Percent(Zooms),
                () => Nearest(Zooms, Settings.ZoomPercent), i => Settings.ZoomPercent = Zooms[i]),
            Choice("Opacity", "How solid the panel is", Percent(Opacities),
                () => Nearest(Opacities, Settings.OpacityPercent), i => Settings.OpacityPercent = Opacities[i]),
            Choice("Area Names", "Show the names the game's own map shows", new[] { "Off", "On" },
                () => Settings.AreaNames ? 1 : 0, i => Settings.AreaNames = i == 1),
            Choice("Pin Size", "Pins and markers, against their size on the game's map", Percent(PinSizes),
                () => Nearest(PinSizes, Settings.PinPercent), i => Settings.PinPercent = PinSizes[i]),
            Choice("Knight Marker", "Whether the marker needs the Wayward Compass charm", new[] { "Always", "With Compass" },
                () => Settings.MarkerNeedsCompass ? 1 : 0, i => Settings.MarkerNeedsCompass = i == 1),
            Choice("Show / Hide Key", "Keyboard key that switches the minimap on and off", Keys,
                () => Math.Max(0, Array.FindIndex(Keys, k => k.Equals(Settings.ToggleKey, StringComparison.OrdinalIgnoreCase))),
                i => Settings.ToggleKey = Keys[i]),
        };

        private IMenuMod.MenuEntry Choice(string name, string description, string[] values, Func<int> load, Action<int> save)
        {
            return new IMenuMod.MenuEntry(name, values, description, i =>
            {
                save(i);
                Minimap.ApplySettings();
                SaveGlobalSettings();
            }, load);
        }

        private static string[] Percent(int[] values) => values.Select(v => v + "%").ToArray();

        private static int Nearest(int[] values, int wanted)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
                if (Math.Abs(values[i] - wanted) < Math.Abs(values[best] - wanted)) best = i;
            return best;
        }
    }
}
