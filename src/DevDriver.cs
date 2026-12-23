using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlobalEnums;
using HutongGames.PlayMaker;
using Modding;
using UnityEngine;

namespace CornifersCorner
{
    /// <summary>
    /// Unattended test run, only in development builds and only when CORNIFER_DEV is 1. Loads save slot 4 (never another
    /// one), takes screenshots, logs what it sees and quits the game.
    /// </summary>
    internal class DevDriver : MonoBehaviour
    {
        private const int Slot = 4;
        private string outDir;
        private int shot;

        private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";

        private static void Log(string text) => CornifersCornerMod.Instance.Log("[dev] " + text);

        private void Start()
        {
            outDir = Env("CORNIFER_DEV_OUT");
            if (outDir == "") outDir = Path.Combine(Application.persistentDataPath, "CornifersCornerDev");
            Directory.CreateDirectory(outDir);
            Application.runInBackground = true;
            Application.logMessageReceived += QuitOnOwnError;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private void Update() => AudioListener.volume = 0f;

        /// <summary>An exception ends the test coroutine; do not sit there until the time limit.</summary>
        private static void QuitOnOwnError(string message, string stack, LogType type)
        {
            if (type != LogType.Exception || !stack.Contains(nameof(DevDriver))) return;
            Log("test driver failed, quitting: " + message);
            Application.Quit();
        }

        private IEnumerator Watchdog()
        {
            float.TryParse(Env("CORNIFER_DEV_LIMIT"), out float limit);
            yield return new WaitForSecondsRealtime(limit > 0 ? limit : 240f);
            Log("time limit reached, quitting");
            Application.Quit();
        }

        private IEnumerator Run()
        {
            while (GameManager.instance == null || GameManager.instance.gameState != GameState.MAIN_MENU)
                yield return null;
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("menu");

            if (Env("CORNIFER_DEV_STRIP") != "") ModHooks.AfterSavegameLoadHook += StripMaps;
            if (Env("CORNIFER_DEV_MARKERS") != "") ModHooks.AfterSavegameLoadHook += SetMarkers;
            if (Env("CORNIFER_DEV_GRUBS") != "") ModHooks.AfterSavegameLoadHook += SetGrubs;
            Log("loading slot " + Slot);
            GameManager.instance.LoadGameFromUI(Slot);
            yield return WaitForPlay();
            yield return new WaitForSecondsRealtime(2f);
            Report();
            yield return Shot("play");

            if (Env("CORNIFER_DEV_DUMP") != "") Dump();
            if (Env("CORNIFER_DEV_MAPS") != "") yield return CompareWithGameMap();
            foreach (string stop in Env("CORNIFER_DEV_SCENES").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                yield return Visit(stop);

            string[] way = Env("CORNIFER_DEV_DOOR").Split(new[] { '>' }, 2);
            if (way.Length == 2) yield return UseDoor(way[0], way[1]);
            if (Env("CORNIFER_DEV_NAMES") != "") yield return TryNames();
            if (Env("CORNIFER_DEV_PINS") != "") yield return TryPins();
            if (Env("CORNIFER_DEV_SHAPES") != "") yield return TryShapes(Env("CORNIFER_DEV_SHAPES"));
            if (Env("CORNIFER_DEV_UNOWNED") != "") yield return TryUnowned();
            if (Env("CORNIFER_DEV_BREAK") != "") yield return BreakMap();
            if (Env("CORNIFER_DEV_RELOAD") != "") yield return Reload();
            if (Env("CORNIFER_DEV_MENU") != "") yield return TryMenu();

            Log("done, quitting");
            Application.Quit();
        }

        /// <summary>Before the map is built: forget part of what this save has mapped, in memory only.</summary>
        private static void StripMaps(SaveGameData data)
        {
            PlayerData pd = data.playerData;
            pd.scenesMapped = pd.scenesMapped.Where((scene, i) => i % 2 == 0).ToList();
            pd.mapCity = false;
            pd.hasPinBench = false;
            pd.hasKingsBrand = false;
            Log("stripped: every other mapped room, the City map, the bench pins and the King's Brand");
        }

        /// <summary>Grub map owned ("map") or not ("nomap"), with every second grub freed; in memory only.</summary>
        private static void SetGrubs(SaveGameData data)
        {
            PlayerData pd = data.playerData;
            Log($"save: hasPinGrub {pd.hasPinGrub}, {pd.scenesGrubRescued.Count} grub scenes freed");
            pd.hasPinGrub = Env("CORNIFER_DEV_GRUBS") == "map";
            pd.scenesGrubRescued = pd.scenesGrubRescued.Where((scene, i) => i % 2 == 0).ToList();
            Log($"set: hasPinGrub {pd.hasPinGrub}, {pd.scenesGrubRescued.Count} grub scenes freed");
        }

        /// <summary>A few own markers ("place") or none at all ("none"); in memory only.</summary>
        private static void SetMarkers(SaveGameData data)
        {
            PlayerData pd = data.playerData;
            Log($"save: hasMarker {pd.hasMarker}, placed b{pd.placedMarkers_b.Count} r{pd.placedMarkers_r.Count} y{pd.placedMarkers_y.Count} w{pd.placedMarkers_w.Count}");
            bool place = Env("CORNIFER_DEV_MARKERS") == "place";
            pd.hasMarker = pd.hasMarker_b = pd.hasMarker_r = pd.hasMarker_y = pd.hasMarker_w = place;
            pd.placedMarkers_b.Clear();
            pd.placedMarkers_r.Clear();
            pd.placedMarkers_y.Clear();
            pd.placedMarkers_w.Clear();
            if (!place) return;
            // The first of each colour is near the save's bench, the second in the Crossroads.
            pd.placedMarkers_b.AddRange(new[] { new Vector3(3f, -9.6f), new Vector3(-2.7f, 5.2f) });
            pd.placedMarkers_r.AddRange(new[] { new Vector3(4f, -9.6f), new Vector3(-0.6f, 5.9f) });
            pd.placedMarkers_y.AddRange(new[] { new Vector3(5f, -9.6f), new Vector3(-3.2f, 6.6f) });
            pd.soulLimited = true; // shows the shade marker
            pd.shadeMapPos = new Vector3(2f, -7.6f, 0f);
            pd.placedMarkers_w.AddRange(new[] { new Vector3(5.4f, -8.4f), new Vector3(0.1f, 4.7f) });
        }

        /// <summary>What the marker screen does to the save data when one is taken away, one moved and one added.</summary>
        private static void ChangeMarkers()
        {
            PlayerData pd = PlayerData.instance;
            pd.placedMarkers_b.RemoveAt(0);
            pd.placedMarkers_r[0] = new Vector3(3.4f, -8f);
            pd.placedMarkers_y.Add(new Vector3(2.6f, -8.4f));
            GameManager.instance.gameMap.GetComponent<GameMap>().SetupMapMarkers();
            Log("markers changed with the map open: a blue one removed, a red one moved, a third yellow one placed");
        }

        /// <summary>The player's markers on the open game map, or in the save data once it is closed, against ours.</summary>
        private static void CompareMarkers(bool gameMapOpen)
        {
            int all = 0, shown = 0, wrong = 0;
            var frames = new List<string>();
            foreach (MapReplica.MarkerSet set in Minimap.Map.Markers)
            {
                List<Vector3> placed = PlayerData.instance.GetVariable<List<Vector3>>(set.Placed);
                for (int i = 0; i < set.Copies.Length; i++)
                {
                    all++;
                    bool on = gameMapOpen ? set.Source[i].activeInHierarchy : i < placed.Count;
                    Vector2 at = gameMapOpen ? set.Source[i].transform.localPosition : on ? placed[i] : Vector3.zero;
                    GameObject copy = set.Copies[i];
                    if (on) shown++;
                    // Both play the same glint, but not in step, so the frame of the moment may differ.
                    if (on) frames.Add(set.Source[i].GetComponent<SpriteRenderer>().sprite.name + " / " + copy.GetComponentInChildren<SpriteRenderer>().sprite.name);
                    if (on != copy.activeInHierarchy
                        || on && (((Vector2)copy.transform.localPosition - at).magnitude > 0.001f
                            || copy.GetComponentInChildren<Animator>().runtimeAnimatorController != set.Source[i].GetComponent<Animator>().runtimeAnimatorController))
                    { wrong++; Log($"marker differs: {set.Placed} {i} game={on} {at:F2} ours={copy.activeInHierarchy} {(Vector2)copy.transform.localPosition:F2}"); }
                }
            }
            Log($"compared {all} player markers ({shown} placed) with the {(gameMapOpen ? "open game map" : "save data")}, {wrong} differences");
            Log("marker frames, game / ours: " + string.Join(", ", frames));
        }

        /// <summary>
        /// Does a pin stay on its spot when it is drawn smaller? Takes the middle of every picture, in
        /// map units, from the game's own object and from ours at several sizes.
        /// </summary>
        private static void CheckPinCentres()
        {
            const float tolerance = 0.005f; // map units; about a quarter of a pixel at the default zoom
            Transform map = GameManager.instance.gameMap.transform;
            var pairs = new List<(string name, Transform theirs, Transform ours)>();
            foreach (MapReplica.Area area in Minimap.Map.Areas)
            {
                foreach (MapReplica.Room room in area.Rooms)
                    foreach (MapReplica.Pin pin in room.Pins)
                        pairs.Add((room.Scene + "/" + pin.Source.name, pin.Source.transform, pin.Renderer.transform));
                foreach (MapReplica.GrubMarker grub in area.Grubs) pairs.Add(("grub " + grub.Scene, grub.Source.transform, grub.Copy.transform));
            }
            foreach (MapReplica.MarkerSet set in Minimap.Map.Markers)
                for (int i = 0; i < set.Copies.Length; i++)
                    pairs.Add((set.Placed + " " + i, set.Source[i].transform, set.Copies[i].transform.GetChild(0)));
            foreach (SpriteRenderer part in GameManager.instance.gameMap.GetComponent<GameMap>().shadeMarker.GetComponentsInChildren<SpriteRenderer>(true))
                pairs.Add(("shade " + part.name, part.transform, Minimap.Map.Shade.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == part.name).transform));

            int offCentre = 0;
            float furthest = 0f;
            foreach (var pair in pairs)
            {
                Vector2 centre = pair.theirs.GetComponent<SpriteRenderer>().sprite.bounds.center;
                Vector2 offset = map.InverseTransformVector(pair.theirs.TransformVector(centre));
                furthest = Mathf.Max(furthest, offset.magnitude);
                if (offset.magnitude > tolerance) { offCentre++; Log($"off centre: {pair.name} {pair.theirs.GetComponent<SpriteRenderer>().sprite.name} by {offset:F4}"); }
            }
            Log($"checked the pictures of {pairs.Count} pins and markers: {offCentre} off centre, furthest {furthest:F5} map units");

            foreach (float size in new[] { 1f, 0.7f, 0.5f })
            {
                Minimap.Map.Refresh(PlayerData.instance, true, 1f, size);
                int seen = 0, moved = 0;
                float most = 0f;
                foreach (var pair in pairs)
                {
                    // Pins of rooms that are not shown keep their first size; own markers that are not placed have no spot.
                    if (!pair.ours.gameObject.activeInHierarchy || !pair.theirs.gameObject.activeInHierarchy) continue;
                    Vector2 theirs = map.InverseTransformPoint(pair.theirs.TransformPoint(pair.theirs.GetComponent<SpriteRenderer>().sprite.bounds.center));
                    Vector2 ours = pair.ours.TransformPoint(pair.ours.GetComponent<SpriteRenderer>().sprite.bounds.center);
                    seen++;
                    most = Mathf.Max(most, (ours - theirs).magnitude);
                    if ((ours - theirs).magnitude > tolerance) { moved++; Log($"moved at {size:P0}: {pair.name} game {theirs:F4} ours {ours:F4}"); }
                }
                Log($"at {size:P0}: {seen} drawn pins and markers against the game's map, {moved} moved, largest distance {most:F5} map units");
            }
        }

        /// <summary>Goes through a door the way the game does, so the map learns which door it was.</summary>
        private IEnumerator UseDoor(string name, string target)
        {
            GameObject door = GameObject.Find(name);
            PlayMakerFSM control = null;
            FsmState enter = null;
            foreach (PlayMakerFSM fsm in door.GetComponents<PlayMakerFSM>())
                foreach (FsmState state in fsm.FsmStates)
                    if (state.Actions.Any(a => Describe(a).Contains("SetDoorValues"))) { control = fsm; enter = state; }
            Log($"door {name}: {control?.FsmName} / {enter?.Name}");
            if (control == null) yield break;
            HeroController.instance.transform.position = door.transform.position;
            yield return new WaitForSecondsRealtime(1f);
            control.SetState(enter.Name);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Visit(target);
        }

        /// <summary>Back to the main menu without saving, then into the same slot again.</summary>
        private IEnumerator Reload()
        {
            StartCoroutine(GameManager.instance.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
            float until = Time.realtimeSinceStartup + 120f;
            // The game throws its GameManager away on the way to the menu and makes a new one.
            while ((GameManager.UnsafeInstance == null || GameManager.UnsafeInstance.gameState != GameState.MAIN_MENU)
                && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            Log($"main menu, minimap {Minimap.HiddenBecause ?? "shown"}, old copy gone: {Minimap.Map == null}");
            yield return Shot("menu_again");
            GameManager.instance.LoadGameFromUI(Slot);
            yield return new WaitForSecondsRealtime(3f);
            yield return WaitForPlay();
            yield return new WaitForSecondsRealtime(2f);
            Report();
            yield return Shot("play_again");
        }

        /// <summary>Area names at the far, usual and near zoom, here and in Greenpath, and switched off.</summary>
        private IEnumerator TryNames()
        {
            Settings settings = CornifersCornerMod.Instance.Settings;
            int zoom = settings.ZoomPercent;
            for (int place = 0; place < 2; place++)
            {
                if (place == 1) yield return Visit("Fungus1_01:left1");
                foreach (int z in new[] { 50, 100, 200 })
                {
                    settings.ZoomPercent = z;
                    Minimap.ApplySettings();
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Shot($"names_{GameManager.instance.sceneName}_zoom{z}");
                }
            }
            settings.ZoomPercent = zoom;
            settings.AreaNames = false;
            Minimap.ApplySettings();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("names_off");
            settings.AreaNames = true;
        }

        /// <summary>Greenpath without its map, then without any map, each with the quick map opened; in memory only.</summary>
        private IEnumerator TryUnowned()
        {
            PlayerData pd = PlayerData.instance;
            PlayMakerFSM quick = Resources.FindObjectsOfTypeAll<PlayMakerFSM>()
                .First(f => f.FsmName == "Quick Map" && f.gameObject.scene.IsValid());
            yield return Visit("Fungus1_01:left1");
            foreach (string step in new[] { "owned", "no_greenpath", "no_maps" })
            {
                if (step != "owned") pd.mapGreenpath = false;
                if (step == "no_maps")
                {
                    pd.hasMap = pd.mapAbyss = pd.mapCity = pd.mapCliffs = pd.mapCrossroads = pd.mapMines = pd.mapDeepnest = pd.mapFogCanyon = false;
                    pd.mapFungalWastes = pd.mapOutskirts = pd.mapRoyalGardens = pd.mapRestingGrounds = pd.mapWaterways = pd.mapDirtmouth = false;
                }
                yield return new WaitForSecondsRealtime(1f);
                Log(step + ": " + (Minimap.HiddenBecause ?? "shown"));
                yield return Shot("unowned_" + step);
                quick.SendEvent("OPEN QUICK MAP");
                yield return new WaitForSecondsRealtime(1.2f);
                Log($"{step}, quick map in state {quick.ActiveStateName}: {Minimap.HiddenBecause ?? "shown"} alpha {Minimap.Alpha:F2}");
                yield return Shot("unowned_" + step + "_quickmap");
                quick.SendEvent("CLOSE QUICK MAP");
                yield return new WaitForSecondsRealtime(1f);
                Log($"{step}, quick map closed, state {quick.ActiveStateName}: {Minimap.HiddenBecause ?? "shown"}");
            }
            // This save owns them all.
            pd.hasMap = pd.mapAbyss = pd.mapCity = pd.mapCliffs = pd.mapCrossroads = pd.mapMines = pd.mapDeepnest = pd.mapFogCanyon = true;
            pd.mapFungalWastes = pd.mapOutskirts = pd.mapRoyalGardens = pd.mapRestingGrounds = pd.mapWaterways = pd.mapGreenpath = pd.mapDirtmouth = true;
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>The HUD option, the key's effect on the menu, and a map object that falls apart.</summary>
        private IEnumerator BreakMap()
        {
            HudGlobalHide.IsHidden = true;
            yield return new WaitForSecondsRealtime(0.5f);
            Log("HUD option off: " + (Minimap.HiddenBecause ?? "shown"));
            HudGlobalHide.IsHidden = false;

            var option = ModHooks.BuiltModMenuScreens[CornifersCornerMod.Instance].GetComponentsInChildren<MenuSetting>(true)[0];
            for (int i = 0; i < 2; i++)
            {
                Minimap.Toggle();
                yield return new WaitForSecondsRealtime(0.5f);
                Log($"toggled: enabled {CornifersCornerMod.Instance.Settings.Enabled}, menu option at {option.optionList.selectedOptionIndex}, minimap {Minimap.HiddenBecause ?? "shown"}");
            }

            DestroyImmediate(GameManager.instance.gameMap.GetComponent<GameMap>().areaCliffs);
            yield return new WaitForSecondsRealtime(1f);
            Log($"after an area of the game's map was destroyed: {Minimap.HiddenBecause ?? "shown"} alpha {Minimap.Alpha:F2}");
            yield return Shot("broken");
        }

        private IEnumerator TryPins()
        {
            Settings settings = CornifersCornerMod.Instance.Settings;
            int zoom = settings.ZoomPercent, size = settings.PinPercent;
            foreach (int z in new[] { 100, 50, 200 })
                foreach (int s in new[] { 100, 80, 70, 60, 50 })
                {
                    if (z != 100 && s != 100 && s != 70 && s != 60) continue;
                    settings.ZoomPercent = z;
                    settings.PinPercent = s;
                    Minimap.ApplySettings();
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot($"pins{s}_zoom{z}");
                }
            settings.ZoomPercent = zoom;
            settings.PinPercent = size;
            Minimap.ApplySettings();
        }

        /// <summary>Window sizes such as "2560x1080,1440x1080", each at the default and the largest panel size.</summary>
        private IEnumerator TryShapes(string sizes)
        {
            Settings settings = CornifersCornerMod.Instance.Settings;
            int size = settings.SizePercent;
            foreach (string wanted in sizes.Split(','))
            {
                int[] wh = wanted.Split('x').Select(int.Parse).ToArray();
                Screen.SetResolution(wh[0], wh[1], false);
                float until = Time.realtimeSinceStartup + 6f;
                while ((Screen.width != wh[0] || Screen.height != wh[1]) && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(2f);
                foreach (int s in new[] { size, 50 })
                {
                    settings.SizePercent = s;
                    Minimap.ApplySettings();
                    yield return new WaitForSecondsRealtime(0.6f);
                    Camera hud = GameCameras.instance.hudCamera;
                    Rect picture = hud.pixelRect, panel = Minimap.PanelOnScreen;
                    Rect masks = HudOnScreen(hud);
                    Log($"shape wanted {wanted}, got {Screen.width}x{Screen.height} ({(float)Screen.width / Screen.height:F3}), picture {picture} hud camera size {hud.orthographicSize:F2}, size {s}%"
                        + $" | panel {panel} = {panel.height / picture.height:P1} of the picture height, gap right {picture.xMax - panel.xMax:F0} top {picture.yMax - panel.yMax:F0}"
                        + $" | texture {Minimap.Texture.width}x{Minimap.Texture.height} | HUD x {masks.xMin:F0} to {masks.xMax:F0}, gap to panel {panel.xMin - masks.xMax:F0}");
                    Report();
                    yield return Shot($"shape_{Screen.width}x{Screen.height}_size{s}");
                }
            }
            settings.SizePercent = size;
            Minimap.ApplySettings();
        }

        /// <summary>Around everything the HUD draws, in screen pixels.</summary>
        private static Rect HudOnScreen(Camera hud)
        {
            Vector2 low = new Vector2(float.MaxValue, float.MaxValue), high = -low;
            foreach (Renderer part in GameCameras.instance.hudCanvas.GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled || part.bounds.size.x < 0.05f || (hud.cullingMask & (1 << part.gameObject.layer)) == 0) continue;
                Vector2 a = hud.WorldToScreenPoint(part.bounds.min), b = hud.WorldToScreenPoint(part.bounds.max);
                low = Vector2.Min(low, a);
                high = Vector2.Max(high, b);
            }
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        /// <summary>Works every option through the menu's own handlers, then shows the settings screen.</summary>
        private IEnumerator TryMenu()
        {
            CornifersCornerMod mod = CornifersCornerMod.Instance;
            var entries = mod.GetMenuData(null);
            int[] original = entries.Select(e => e.Loader()).ToArray();
            void Set(int entry, int value) { entries[entry].Saver(value); Log($"{entries[entry].Name} = {entries[entry].Values[entries[entry].Loader()]}"); }
            Set(1, entries[1].Values.Length - 1);
            Set(2, 0);
            Set(3, entries[3].Values.Length - 1);
            yield return new WaitForSecondsRealtime(1.5f);
            Report();
            yield return Shot("big_far_solid");
            Set(1, 0);
            Set(2, entries[2].Values.Length - 1);
            Set(3, 0);
            PlayerData.instance.SetBool("equippedCharm_2", false);
            Set(6, 1);
            yield return new WaitForSecondsRealtime(1.5f);
            Report();
            yield return Shot("small_near_faint_no_marker");
            Set(0, 0);
            yield return new WaitForSecondsRealtime(1f);
            Report();
            for (int i = 0; i < entries.Count; i++) entries[i].Saver(original[i]);
            yield return new WaitForSecondsRealtime(1f);
            Report();

            // Last, because this leaves the menu open.
            yield return GameManager.instance.PauseGameToggle();
            yield return new WaitForSecondsRealtime(1f);
            UIManager.instance.UIGoToDynamicMenu(ModHooks.BuiltModMenuScreens[mod]);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("menu_settings");
        }

        /// <summary>For pictures: time for the HUD to slide in and the area title to go away.</summary>
        private static IEnumerator Settle(float seconds)
        {
            if (Env("CORNIFER_DEV_PHOTO") != "") yield return new WaitForSecondsRealtime(seconds);
        }

        /// <summary>Goes to "Scene:gate" and stands on a few of the scene's safe spots.</summary>
        private IEnumerator Visit(string stop)
        {
            string[] parts = stop.Split(':');
            Log("going to " + stop);
            GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
            {
                SceneName = parts[0],
                EntryGateName = parts[1],
                EntryDelay = 0f,
                WaitForSceneTransitionCameraFade = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
                AlwaysUnloadUnusedAssets = false,
            });
            float lowest = 1f, from0 = Time.realtimeSinceStartup;
            while (GameManager.instance.gameState == GameState.PLAYING && Time.realtimeSinceStartup < from0 + 5f) yield return null;
            while (GameManager.instance.gameState != GameState.PLAYING && Time.realtimeSinceStartup < from0 + 60f)
            {
                lowest = Mathf.Min(lowest, Minimap.Alpha);
                yield return null;
            }
            Log($"room change took {Time.realtimeSinceStartup - from0:F1} s, panel went down to {lowest:F2}");
            yield return WaitForPlay();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Settle(8f);
            Report();
            yield return Shot(parts[0]);
            if (parts.Length < 3) yield break;

            // Further apart first, so the marker has some way to go.
            Vector3 from = HeroController.instance.transform.position;
            var spots = FindObjectsByType<HazardRespawnMarker>(FindObjectsSortMode.None).Select(m => m.transform.position)
                .OrderByDescending(p => (p - from).sqrMagnitude).Take(2).ToList();
            foreach (Vector3 spot in spots)
            {
                HeroController.instance.transform.position = spot;
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Settle(3.5f);
                Report();
                yield return Shot(parts[0] + "_moved");
            }
        }

        /// <summary>Opens the game's own maps from inside and checks our copy against them.</summary>
        private IEnumerator CompareWithGameMap()
        {
            PlayerData.instance.SetBool("equippedCharm_2", true); // makes the game show its compass; not saved
            PlayMakerFSM quick = Resources.FindObjectsOfTypeAll<PlayMakerFSM>()
                .First(f => f.FsmName == "Quick Map" && f.gameObject.scene.IsValid());
            Vector2 ours = Minimap.Map.MarkerPosition;
            quick.SendEvent("OPEN QUICK MAP");
            yield return new WaitForSecondsRealtime(1.5f);
            GameMap map = GameManager.instance.gameMap.GetComponent<GameMap>();
            Log($"compass: game {(Vector2)map.compassIcon.transform.localPosition:F3} shown={map.compassIcon.activeInHierarchy}, ours {ours:F3}");
            Report();
            yield return Shot("quickmap");
            quick.SendEvent("CLOSE QUICK MAP");
            yield return new WaitForSecondsRealtime(1f);
            Report();

            GameManager.instance.inventoryFSM.SendEvent("OPEN INVENTORY MAP");
            yield return new WaitForSecondsRealtime(2.5f);
            Report();
            yield return Shot("worldmap");
            GameManager.instance.gameMap.GetComponent<GameMap>().WorldMap();
            yield return new WaitForSecondsRealtime(1f);
            CompareRooms();
            for (int i = 0; i < 4; i++)
            {
                CompareMarkers(true);
                yield return new WaitForSecondsRealtime(0.4f);
            }
            CheckPinCentres();
            if (Env("CORNIFER_DEV_MARKERS") == "place") ChangeMarkers();
            GameManager.instance.inventoryFSM.SendEvent("INVENTORY CANCEL");
            yield return new WaitForSecondsRealtime(2f);
            Report();
            CompareMarkers(false);
            yield return Shot("closed");

            yield return GameManager.instance.PauseGameToggle();
            yield return new WaitForSecondsRealtime(1f);
            Report();
            yield return Shot("paused");
            yield return GameManager.instance.PauseGameToggle();
            yield return new WaitForSecondsRealtime(1f);
            Report();
        }

        /// <summary>With every area opened in the game's map, each room and pin must agree with ours.</summary>
        private static void CompareRooms()
        {
            GameMap map = GameManager.instance.gameMap.GetComponent<GameMap>();
            map.WorldMap();
            Minimap.Map.Refresh(PlayerData.instance, true, 1f, 1f, evenNames: false);
            int rooms = 0, shown = 0, pins = 0, wrong = 0, labels = 0, labelsShown = 0, grubs = 0, grubsShown = 0;
            foreach (MapReplica.Area area in Minimap.Map.Areas)
            {
                if (area.Source.activeSelf != area.Copy.activeSelf) { wrong++; Log("area differs: " + area.Source.name); }
                foreach (MapReplica.Label label in area.Labels)
                {
                    labels++;
                    var theirs = label.Source.GetComponent<TMProOld.TextMeshPro>();
                    var ours = label.Copy.GetComponent<TMProOld.TextMeshPro>();
                    bool on = label.Source.gameObject.activeInHierarchy && label.Source.GetComponent<MeshRenderer>().enabled;
                    if (on) labelsShown++;
                    if (on != label.Copy.activeInHierarchy) { wrong++; Log($"label differs: {area.Source.name}/{label.Owner.name}/{label.Source.name} game={on} text={theirs.text}"); }
                    if (!on) continue;
                    Vector3 at = map.transform.InverseTransformPoint(label.Source.position), mine = label.Copy.transform.position;
                    if (theirs.text != ours.text || theirs.font != ours.font || theirs.color != ours.color || theirs.fontSize != ours.fontSize || ((Vector2)(at - mine)).magnitude > 0.01f)
                    { wrong++; Log($"label looks different: {theirs.text}/{ours.text} {theirs.font.name}/{ours.font.name} {theirs.color}/{ours.color} {theirs.fontSize}/{ours.fontSize} {at:F2}/{mine:F2}"); }
                    Log($"label {ours.text.Replace("\n", " ")} letters {MapReplica.LetterHeight(label):F3} font {ours.font.name} {ours.fontStyle} at {mine:F2} size {ours.bounds.size:F2} in {label.Owner.name}");
                }
                foreach (MapReplica.GrubMarker grub in area.Grubs)
                {
                    grubs++;
                    bool on = grub.Source.activeInHierarchy && grub.Source.GetComponent<SpriteRenderer>().enabled;
                    if (on) grubsShown++;
                    Vector3 at = map.transform.InverseTransformPoint(grub.Source.transform.position);
                    if (on != grub.Copy.activeInHierarchy || ((Vector2)(at - grub.Copy.transform.position)).magnitude > 0.01f)
                    { wrong++; Log($"grub differs: {grub.Scene} game={on} {at:F2}/{grub.Copy.transform.position:F2}"); }
                    if (on) Log($"grub {grub.Scene} at {at:F2}");
                }
                foreach (MapReplica.Room room in area.Rooms)
                {
                    rooms++;
                    bool there = room.Source.activeInHierarchy;
                    if (there) shown++;
                    if (there != room.Copy.activeInHierarchy) { wrong++; Log($"room differs: {room.Scene} game={there}"); }
                    if (!there || room.Renderer == null) continue;
                    Sprite sprite = room.Source.GetComponent<SpriteRenderer>().sprite;
                    if (sprite != room.Renderer.sprite) { wrong++; Log($"sprite differs: {room.Scene} game={sprite?.name} ours={room.Renderer.sprite?.name}"); }
                    foreach (MapReplica.Pin pin in room.Pins)
                    {
                        pins++;
                        bool pinned = pin.Source.activeInHierarchy && pin.Source.GetComponent<SpriteRenderer>().enabled;
                        if (pinned != pin.Renderer.enabled) { wrong++; Log($"pin differs: {room.Scene}/{pin.Source.name} game={pinned}"); }
                    }
                }
            }
            Log($"compared {rooms} rooms ({shown} shown) and {pins} pins, {labels} names ({labelsShown} shown), {grubs} grub pins ({grubsShown} shown) with the game's map, {wrong} differences");
        }

        private static MinimapController Minimap => CornifersCornerMod.Instance.Minimap;

        private static void Report()
        {
            GameManager gm = GameManager.instance;
            HeroController hero = HeroController.SilentInstance;
            GameMap map = gm.gameMap == null ? null : gm.gameMap.GetComponent<GameMap>();
            PlayMakerFSM hud = GameCameras.instance.hudCanvas.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Slide Out");
            Log($"scene {gm.sceneName} zone {gm.GetCurrentMapZone()} state {gm.gameState} knight {(hero == null ? Vector3.zero : hero.transform.position):F1}"
                + $" size {gm.sceneWidth}x{gm.sceneHeight} inRoom {map?.inRoom} door {map?.doorScene} hud {hud?.ActiveStateName}"
                + $" | minimap {Minimap.HiddenBecause ?? "shown"} alpha {Minimap.Alpha:F2} room {Minimap.Room?.Scene} at {Minimap.Room?.MapPosition:F2} size {Minimap.Room?.Size:F2} marker {Minimap.Map?.MarkerPosition:F3}");
        }

        private static IEnumerator WaitForPlay()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until)
            {
                var gm = GameManager.instance;
                var hero = HeroController.SilentInstance;
                if (gm.gameState == GameState.PLAYING && !gm.IsInSceneTransition && hero != null && hero.acceptingInput)
                    yield break;
                yield return null;
            }
            Log("gave up waiting for gameplay, quitting; state " + GameManager.instance.gameState);
            Application.Quit();
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string file = Path.Combine(outDir, $"{shot++:00}_{name}.png");
            ScreenCapture.CaptureScreenshot(file);
            Log("shot " + file);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        // ---- fact finding -------------------------------------------------------------------

        private void Dump()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 32; i++) sb.AppendLine($"layer {i} '{LayerMask.LayerToName(i)}'");
            foreach (Camera c in Resources.FindObjectsOfTypeAll<Camera>())
                sb.AppendLine($"camera {PathOf(c.transform)} on={c.isActiveAndEnabled} depth={c.depth} mask={c.cullingMask:X8} ortho={c.orthographic} size={c.orthographicSize} pos={c.transform.position} rt={c.targetTexture}");
            foreach (Canvas c in Resources.FindObjectsOfTypeAll<Canvas>())
                if (c.isRootCanvas) sb.AppendLine($"canvas {PathOf(c.transform)} on={c.isActiveAndEnabled} mode={c.renderMode} order={c.sortingOrder} layer={c.gameObject.layer}");
            GameObject map = GameManager.instance.gameMap;
            sb.AppendLine("map: " + (map == null ? "null" : PathOf(map.transform)));
            if (map != null) DumpTree(map.transform, 0, sb);
            File.WriteAllText(Path.Combine(outDir, "dump_map.txt"), sb.ToString());

            sb.Clear();
            foreach (PlayMakerFSM fsm in Resources.FindObjectsOfTypeAll<PlayMakerFSM>())
            {
                string path = PathOf(fsm.transform);
                if (path.IndexOf("map", StringComparison.OrdinalIgnoreCase) < 0 && !path.EndsWith("Inventory")
                    && fsm.FsmName.IndexOf("map", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (map != null && fsm.transform.IsChildOf(map.transform) && fsm.transform != map.transform
                    && !fsm.name.StartsWith("pin", StringComparison.OrdinalIgnoreCase) && fsm.FsmName != "map_altsprite" && fsm.name.IndexOf("Name") < 0 && !fsm.name.StartsWith("Grub")) continue;
                sb.AppendLine($"#### {path} :: {fsm.FsmName} state={fsm.ActiveStateName} active={fsm.gameObject.activeInHierarchy}");
                foreach (NamedVariable v in fsm.FsmVariables.GetAllNamedVariables())
                    sb.AppendLine($"  var {v.Name} = {v}");
                foreach (FsmState state in fsm.FsmStates)
                {
                    sb.AppendLine("  [" + state.Name + "] " + string.Join(", ", state.Transitions.Select(t => t.EventName + "->" + t.ToState)));
                    FsmStateAction[] actions;
                    try { actions = state.Actions; } catch (Exception) { continue; }
                    foreach (FsmStateAction action in actions)
                        sb.AppendLine("     " + Describe(action));
                }
                foreach (FsmTransition t in fsm.FsmGlobalTransitions) sb.AppendLine("  global " + t.EventName + "->" + t.ToState);
            }
            File.WriteAllText(Path.Combine(outDir, "dump_fsm.txt"), sb.ToString());
            Log("dump written");
        }

        private static string Describe(FsmStateAction action)
        {
            var parts = new List<string>();
            foreach (var f in action.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (f.DeclaringType == typeof(FsmStateAction)) continue;
                object v = f.GetValue(action);
                if (v == null) continue;
                string text = v is NamedVariable nv ? (nv.UseVariable ? "$" + nv.Name + "=" : "") + nv
                    : v is FsmEvent ev ? ev.Name
                    : v is FsmOwnerDefault od ? (od.OwnerOption == OwnerDefaultOption.UseOwner ? "owner" : "$" + od.GameObject.Name + "=" + od.GameObject.Value)
                    : v is FsmEventTarget et ? et.target + ":" + et.gameObject?.GameObject?.Value + ":" + et.fsmName
                    : v is FunctionCall fc ? fc.FunctionName + "(" + fc.ParameterType + " " + fc.BoolParameter + fc.StringParameter + ")"
                    : v.ToString();
                if (text.Length > 0) parts.Add(f.Name + ":" + text);
            }
            return action.GetType().Name + (action.Enabled ? "" : "(off)") + " { " + string.Join("; ", parts) + " }";
        }

        private static void DumpTree(Transform t, int depth, StringBuilder sb)
        {
            sb.Append(' ', depth * 2).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)")
              .Append($" L{t.gameObject.layer} p={t.localPosition:F3} s={t.localScale:F3}");
            if (t.localRotation != Quaternion.identity) sb.Append(" r=" + t.localEulerAngles);
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c is Transform || c == null) continue;
                sb.Append(" | ").Append(c.GetType().Name);
                if (c is SpriteRenderer sr)
                    sb.Append($"[{(sr.enabled ? "" : "off ")}{sr.sprite?.name} b={sr.sprite?.bounds.size:F2} c={sr.sprite?.bounds.center:F2} rect={sr.sprite?.rect.size} ppu={sr.sprite?.pixelsPerUnit} col={sr.color} mat={sr.sharedMaterial?.name}/{sr.sharedMaterial?.shader?.name} sl={sr.sortingLayerName}/{sr.sortingOrder}]");
                else if (c is PlayMakerFSM fsm) sb.Append("[" + fsm.FsmName + "/" + fsm.ActiveStateName + "]");
                else if (c is RoughMapRoom rough) sb.Append($"[full={rough.fullSprite?.name} b={rough.fullSprite?.bounds.size:F2} shown={rough.fullSpriteDisplayed}]");
                else if (c is Renderer r) sb.Append($"[sl={r.sortingLayerName}/{r.sortingOrder} mat={r.sharedMaterial?.shader?.name}]");
            }
            sb.AppendLine();
            foreach (Transform child in t) DumpTree(child, depth + 1, sb);
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
