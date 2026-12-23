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
    /// Unattended test run, only created when CORNIFER_DEV is set. Loads save slot 4 (never another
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
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private void Update() => AudioListener.volume = 0f;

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
            Log("stripped: every other mapped room, the City map and the bench pins");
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
            Set(4, 1);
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
            yield return new WaitForSecondsRealtime(1f);
            yield return WaitForPlay();
            yield return new WaitForSecondsRealtime(1.5f);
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
            CompareRooms();
            GameManager.instance.inventoryFSM.SendEvent("INVENTORY CANCEL");
            yield return new WaitForSecondsRealtime(2f);
            Report();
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
            Minimap.Map.Refresh(PlayerData.instance);
            int rooms = 0, shown = 0, pins = 0, wrong = 0;
            foreach (MapReplica.Area area in Minimap.Map.Areas)
            {
                if (area.Source.activeSelf != area.Copy.activeSelf) { wrong++; Log("area differs: " + area.Source.name); }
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
            Log($"compared {rooms} rooms ({shown} shown) and {pins} pins with the game's map, {wrong} differences");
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
                + $" | minimap {Minimap.HiddenBecause ?? "shown"} room {Minimap.Room?.Scene} at {Minimap.Room?.MapPosition:F2} size {Minimap.Room?.Size:F2} marker {Minimap.Map?.MarkerPosition:F3}");
        }

        private static IEnumerator WaitForPlay()
        {
            float until = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < until)
            {
                var gm = GameManager.instance;
                var hero = HeroController.SilentInstance;
                if (gm.gameState == GameState.PLAYING && !gm.IsInSceneTransition && hero != null && hero.acceptingInput)
                    yield break;
                yield return null;
            }
            Log("gave up waiting for gameplay, state " + GameManager.instance.gameState);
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
                    && !fsm.name.StartsWith("pin", StringComparison.OrdinalIgnoreCase) && fsm.FsmName != "map_altsprite") continue;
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
