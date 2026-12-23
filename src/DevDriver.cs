using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlobalEnums;
using HutongGames.PlayMaker;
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
            yield return new WaitForSecondsRealtime(limit > 0 ? limit : 150f);
            Log("time limit reached, quitting");
            Application.Quit();
        }

        private IEnumerator Run()
        {
            while (GameManager.instance == null || GameManager.instance.gameState != GameState.MAIN_MENU)
                yield return null;
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("menu");

            Log("loading slot " + Slot);
            GameManager.instance.LoadGameFromUI(Slot);
            yield return WaitForPlay();
            yield return new WaitForSecondsRealtime(2f);
            Log("in scene " + GameManager.instance.sceneName);
            yield return Shot("play");

            if (Env("CORNIFER_DEV_DUMP") != "") Dump();

            Log("done, quitting");
            Application.Quit();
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
                    && !fsm.name.StartsWith("pin", StringComparison.OrdinalIgnoreCase)) continue;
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
