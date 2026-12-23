namespace CornifersCorner
{
    /// <summary>Saved by the Modding API as CornifersCornerMod.GlobalSettings.json.</summary>
    public class Settings
    {
        public bool Enabled = true;

        /// <summary>Height of the panel in percent of the screen height.</summary>
        public int SizePercent = 28;

        /// <summary>100 shows about four and a half map units from top to bottom; higher is closer.</summary>
        public int ZoomPercent = 100;

        public int OpacityPercent = 80;

        public bool AreaNames = true;

        /// <summary>Pins and markers against their size on the game's map; not the knight.</summary>
        public int PinPercent = 70;

        /// <summary>Show the knight's marker only while Wayward Compass is equipped, like the game does.</summary>
        public bool MarkerNeedsCompass = false;

        /// <summary>A UnityEngine.KeyCode name, or "None".</summary>
        public string ToggleKey = "M";
    }
}
