using System;
using GlobalEnums;
using HutongGames.PlayMaker;
using Modding;
using UnityEngine;
using UnityEngine.UI;

namespace CornifersCorner
{
    /// <summary>Owns the map copy, the camera that draws it and the panel on screen.</summary>
    internal class MinimapController : MonoBehaviour
    {
        private const float BaseViewHeight = 4.5f; // map units from top to bottom at 100 % zoom
        private const float Aspect = 4f / 3f;
        private const float RefreshInterval = 1f;
        private const float FadeSpeed = 6f;
        private const float Margin = 0.03f; // of the height of the game's picture
        private const float LoadingGrace = 0.5f; // seconds before the panel fades during a room change
        private const string SwitchedOff = "switched off";

        private Settings settings;
        private MapReplica map;
        private Camera view;
        private RenderTexture texture;
        private CanvasGroup group;
        private RectTransform panel;
        private RawImage image;
        private readonly RectTransform[] edges = new RectTransform[4];
        private KeyCode toggleKey;
        private float nextRefresh;
        private bool wasShown;
        private float lastPlaying;
        private float pictureHeight;

        private PlayMakerFSM inventory;
        private FsmBool inventoryOpen;
        private PlayMakerFSM quickMap;
        private GameObject hudObject;
        private PlayMakerFSM hudSlide;

        // The scene lookup is only repeated when one of these changes.
        private string placedScene;
        private object placedManager;
        private bool placedInRoom;
        private MapReplica.Room room;

        internal string HiddenBecause { get; private set; } = "starting";
        internal float Alpha => group.alpha;
#if CORNIFER_DEV
        internal RenderTexture Texture => texture;

        /// <summary>The panel in screen pixels, from the bottom left.</summary>
        internal Rect PanelOnScreen
        {
            get
            {
                var corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
        }
#endif
        internal MapReplica Map => map;
        internal MapReplica.Room Room => room;

        public void Init(Settings value)
        {
            settings = value;
            BuildCamera();
            BuildPanel();
            ApplySettings();
        }

        public void ApplySettings()
        {
            if (!Enum.TryParse(settings.ToggleKey, true, out toggleKey)) toggleKey = KeyCode.None;
            view.orthographicSize = BaseViewHeight / 2f * 100f / Mathf.Clamp(settings.ZoomPercent, 25, 400);
            nextRefresh = 0f;
            Layout();
        }

        private void OnDestroy()
        {
            map?.Destroy();
            if (view != null) Destroy(view.gameObject);
            if (texture != null) texture.Release();
        }

        // ---- set-up ---------------------------------------------------------------------------

        /// <summary>A layer without a name that none of the game's cameras draws.</summary>
        private static int FreeLayer()
        {
            int used = 0;
            GameCameras cameras = GameCameras.instance;
            if (cameras != null)
                foreach (Camera camera in cameras.GetComponentsInChildren<Camera>(true)) used |= camera.cullingMask;
            for (int i = 31; i >= 3; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i)) && (used & (1 << i)) == 0) return i;
            return 6;
        }

        private void BuildCamera()
        {
            var go = new GameObject("CornifersCorner Camera") { layer = FreeLayer() };
            DontDestroyOnLoad(go);
            view = go.AddComponent<Camera>();
            view.orthographic = true;
            view.aspect = Aspect;
            view.nearClipPlane = 0.1f;
            view.farClipPlane = 100f;
            view.cullingMask = 1 << go.layer;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.02f, 0.025f, 0.04f, 1f);
            view.depth = -50;
            view.allowHDR = false;
            view.allowMSAA = false;
            view.enabled = false;
        }

        private void BuildPanel()
        {
            var canvasObject = new GameObject("CornifersCorner Canvas") { layer = LayerMask.NameToLayer("UI") };
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0; // below the game's own overlays, which start at 1
            group = canvasObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            panel = new GameObject("Panel").AddComponent<RectTransform>();
            panel.SetParent(canvasObject.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;

            image = new GameObject("Map").AddComponent<RawImage>();
            image.raycastTarget = false;
            RectTransform inner = image.rectTransform;
            inner.SetParent(panel, false);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = inner.offsetMax = Vector2.zero;

            // Four thin lines and not one image behind the map: the panel is see-through, and a
            // plain image would shine through the whole map.
            edges[0] = Edge(new Vector2(0f, 1f), new Vector2(1f, 1f));
            edges[1] = Edge(new Vector2(0f, 0f), new Vector2(1f, 0f));
            edges[2] = Edge(new Vector2(0f, 0f), new Vector2(0f, 1f));
            edges[3] = Edge(new Vector2(1f, 0f), new Vector2(1f, 1f));
        }

        private RectTransform Edge(Vector2 from, Vector2 to)
        {
            var edge = new GameObject("Edge").AddComponent<Image>();
            edge.color = new Color(0.75f, 0.8f, 0.87f, 1f);
            edge.raycastTarget = false;
            edge.rectTransform.SetParent(panel, false);
            edge.rectTransform.anchorMin = from;
            edge.rectTransform.anchorMax = to;
            edge.rectTransform.pivot = (from + to) / 2f;
            edge.rectTransform.anchoredPosition = Vector2.zero;
            return edge.rectTransform;
        }

        private void Layout()
        {
            // On very wide or narrow windows the game leaves bars; stay inside its picture.
            Rect picture = GameCameras.instance != null ? GameCameras.instance.hudCamera.rect : new Rect(0, 0, 1, 1);
            pictureHeight = Screen.height * picture.height;
            int height = Mathf.RoundToInt(pictureHeight * Mathf.Clamp(settings.SizePercent, 10, 60) / 100f);
            int width = Mathf.RoundToInt(height * Aspect);
            float line = Mathf.Max(1f, Mathf.Round(pictureHeight / 720f));
            float margin = pictureHeight * Margin;
            panel.sizeDelta = new Vector2(width, height);
            // On whole pixels, or the map is drawn slightly blurred.
            panel.anchoredPosition = new Vector2(
                -Mathf.Round((1f - picture.xMax) * Screen.width + margin),
                -Mathf.Round((1f - picture.yMax) * Screen.height + margin));
            edges[0].sizeDelta = edges[1].sizeDelta = new Vector2(0f, line);
            edges[2].sizeDelta = edges[3].sizeDelta = new Vector2(line, 0f);

            if (texture == null || texture.width != width || texture.height != height)
            {
                if (texture != null)
                {
                    view.targetTexture = null;
                    texture.Release();
                    Destroy(texture);
                }
                texture = new RenderTexture(width, height, 16) { name = "CornifersCorner", filterMode = FilterMode.Bilinear };
            }
            view.targetTexture = texture;
            view.aspect = Aspect;
            image.texture = texture;
            laidOutFor = new Vector2Int(Screen.width, Screen.height);
            laidOutPicture = picture;
        }

        private Vector2Int laidOutFor;
        private Rect laidOutPicture;

        // ---- every frame ------------------------------------------------------------------------

        private bool failed;
        private int failedFor;

        private void LateUpdate()
        {
            GameManager gm = GameManager.UnsafeInstance;
            int current = gm != null && gm.gameMap != null ? gm.gameMap.GetInstanceID() : 0;
            if (failed)
            {
                if (current == 0 || current == failedFor) return;
                failed = false;
            }
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                // For example another mod taking the game's map apart. Go away quietly and try again
                // with the next map object, which comes with the next loaded save.
                failed = true;
                failedFor = current;
                CornifersCornerMod.Instance.LogError("Minimap switched off until a save is loaded again: " + e);
                HiddenBecause = "failed";
                TurnOff();
                map?.Destroy();
                map = null;
                room = null;
            }
        }

        private void TurnOff()
        {
            wasShown = false;
            group.alpha = 0f;
            view.enabled = false;
        }

        private void Tick()
        {
            // Quitting to the menu destroys the game's map, cameras and GameManager; let go of our copy too.
            if (map != null && !map.SourceAlive)
            {
                map.Destroy();
                map = null;
                room = null;
            }

            GameManager gm = GameManager.UnsafeInstance;
            if (gm == null)
            {
                HiddenBecause = "no game running";
                TurnOff();
                return;
            }

            // Only where the panel is on screen, or would be if it were switched on.
            bool usable = HiddenBecause == null || HiddenBecause == SwitchedOff;
            if (usable && toggleKey != KeyCode.None && gm.gameState == GameState.PLAYING && Input.GetKeyDown(toggleKey)) Toggle();

            HiddenBecause = WhyHidden(gm);
            bool show = HiddenBecause == null;
            if (show)
            {
                if (!wasShown || Time.unscaledTime >= nextRefresh)
                {
                    bool settled = map.Refresh(gm.playerData, settings.AreaNames, TextScale(),
                        Mathf.Clamp(settings.PinPercent, 25, 150) / 100f);
                    nextRefresh = Time.unscaledTime + (settled ? RefreshInterval : 0.05f);
                }
                Follow(gm);
                if (laidOutFor.x != Screen.width || laidOutFor.y != Screen.height
                    || GameCameras.instance.hudCamera.rect != laidOutPicture) Layout();
            }
            wasShown = show;

            // A quick step through a door keeps the panel; a longer black screen does not.
            if (gm.gameState == GameState.PLAYING) lastPlaying = Time.unscaledTime;
            bool black = Time.unscaledTime - lastPlaying > LoadingGrace;
            float target = show && !black ? Mathf.Clamp(settings.OpacityPercent, 5, 100) / 100f : 0f;
            // Going away is instant, so the panel never lies over a menu; coming back is a short fade.
            group.alpha = show ? Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime * FadeSpeed) : 0f;
            view.enabled = show;
        }

        /// <summary>
        /// Keeps names at about the size they have at the default settings, however far the map is
        /// zoomed: legible when far out, not overwhelming when close.
        /// </summary>
        private float TextScale()
        {
            float pixelsPerUnit = texture.height / (view.orthographicSize * 2f);
            return Mathf.Clamp(pictureHeight * 0.28f / BaseViewHeight / pixelsPerUnit, 0.6f, 2f);
        }

        internal void Toggle()
        {
            settings.Enabled = !settings.Enabled;
            // The menu reads its values only when it is built, so tell it.
            if (ModHooks.BuiltModMenuScreens.TryGetValue(CornifersCornerMod.Instance, out MenuScreen screen) && screen != null)
                foreach (MenuSetting option in screen.GetComponentsInChildren<MenuSetting>(true)) option.RefreshValueFromGameSettings();
        }

        /// <summary>Null when the minimap should be on screen, otherwise the reason it is not.</summary>
        private string WhyHidden(GameManager gm)
        {
            switch (gm.gameState)
            {
                case GameState.PLAYING:
                    break;
                case GameState.EXITING_LEVEL:
                case GameState.LOADING:
                case GameState.ENTERING_LEVEL:
                    // Walking from room to room: stay as we were until the next room is there.
                    if (!wasShown) return "loading";
                    break;
                default:
                    return "not playing";
            }

            if (gm.gameMap == null) return "no map object yet";
            if (map == null || map.Source.gameObject != gm.gameMap)
            {
                map?.Destroy();
                map = new MapReplica(gm.gameMap.GetComponent<GameMap>(), view.gameObject.layer);
                room = null;
                placedScene = null;
            }
            if (!gm.playerData.GetBool("hasMap")) return "no map owned";
            if (InGameCutsceneInfo.IsInCutscene) return "cutscene";
            if (InventoryOpen(gm)) return "inventory open";
            if (GameMapOpen()) return "game map open";
            if (HudGlobalHide.IsHidden) return "HUD switched off in the game's options";
            if (HudAway()) return "game has put its HUD away";
            if (gm.gameState == GameState.PLAYING && !gm.IsInSceneTransition) FindRoom(gm);
            if (room == null) return "scene has no place on the map";
            // The game's quick map says "No Map" here, so do not give more away than it does.
            if (room.Area.MapBool != null && !gm.playerData.GetBool(room.Area.MapBool)) return "area map not owned";
            return settings.Enabled ? null : SwitchedOff;
        }

        private bool InventoryOpen(GameManager gm)
        {
            if (inventory != gm.inventoryFSM)
            {
                inventory = gm.inventoryFSM;
                inventoryOpen = inventory == null ? null : inventory.FsmVariables.FindFsmBool("Open");
            }
            return inventoryOpen != null && inventoryOpen.Value;
        }

        /// <summary>The game slides its HUD out for shops, conversations and staged scenes; go with it.</summary>
        private bool HudAway()
        {
            GameObject hud = GameCameras.instance.hudCanvas;
            if (hud != hudObject || hudSlide == null)
            {
                hudObject = hud;
                hudSlide = hud == null ? null : PlayMakerFSM.FindFsmOnGameObject(hud, "Slide Out");
            }
            return hudSlide != null && hudSlide.ActiveStateName == "Out";
        }

        /// <summary>
        /// The game switches area objects on while the quick map or the world map is up. The quick map
        /// can also be up without any area, with its "No Map" message, so ask its state machine too.
        /// </summary>
        private bool GameMapOpen()
        {
            if (quickMap == null)
            {
                Transform found = GameCameras.instance.hudCamera.transform.Find("Quick Map");
                if (found != null) quickMap = PlayMakerFSM.FindFsmOnGameObject(found.gameObject, "Quick Map");
            }
            if (quickMap != null)
            {
                switch (quickMap.ActiveStateName)
                {
                    case null:
                    case "":
                    case "Globalise":
                    case "Init":
                    case "Idle":
                    case "Reset Override":
                    case "Check State":
                    case "Pin On":
                    case "Pin Off":
                    case "Close": // it rests here after it was closed
                        break;
                    default:
                        return true;
                }
            }
            foreach (MapReplica.Area area in map.Areas)
                if (area.Source.activeSelf) return true;
            return false;
        }

        private void FindRoom(GameManager gm)
        {
            GameMap source = map.Source;
            string scene = source.inRoom ? source.doorScene : gm.sceneName;
            if (scene == placedScene && source.inRoom == placedInRoom && ReferenceEquals(gm.sm, placedManager)) return;
            if (gm.sm == null) return;
            placedScene = scene;
            placedInRoom = source.inRoom;
            placedManager = gm.sm;

            // The dream check uses the zone we are really in, like the game does.
            string zone = gm.GetCurrentMapZone();
            room = gm.IsGameplayScene() ? map.FindRoom(zone, scene) : null;
            if (room != null && source.inRoom) room = map.FindRoom(source.doorMapZone, scene) ?? room;
            nextRefresh = 0f;
        }

        private void Follow(GameManager gm)
        {
            Vector2 position = room.MapPosition;
            bool marker = !settings.MarkerNeedsCompass || gm.playerData.GetBool("equippedCharm_2");
            if (gm.gameState == GameState.PLAYING && !gm.IsInSceneTransition || !marker)
            {
                // Without the marker the view rests on the room, so it does not give the position away.
                if (marker) position = KnightOnMap();
                map.SetMarker(marker, position);
                view.transform.position = new Vector3(position.x, position.y, -50f);
            }
        }

        /// <summary>
        /// The game stretches each room's sprite over the whole tile map of the scene, so the
        /// position inside the scene, as a fraction, is the position inside the sprite.
        /// </summary>
        private Vector2 KnightOnMap()
        {
            GameMap source = map.Source;
            float x, y, offsetX, offsetY, width, height;
            if (source.inRoom)
            {
                // Indoors: the game shows the door we came in by.
                x = source.doorX;
                y = source.doorY;
                offsetX = source.doorOriginOffsetX;
                offsetY = source.doorOriginOffsetY;
                width = source.doorSceneWidth;
                height = source.doorSceneHeight;
            }
            else
            {
                HeroController hero = HeroController.UnsafeInstance;
                if (hero == null) return room.MapPosition;
                Vector3 position = hero.transform.position;
                x = position.x;
                y = position.y;
                offsetX = ReflectionHelper.GetField<GameMap, float>(source, "originOffsetX");
                offsetY = ReflectionHelper.GetField<GameMap, float>(source, "originOffsetY");
                width = ReflectionHelper.GetField<GameMap, float>(source, "sceneWidth");
                height = ReflectionHelper.GetField<GameMap, float>(source, "sceneHeight");
            }
            if (width <= 0f || height <= 0f) return room.MapPosition;
            Vector2 size = room.Size;
            return room.MapPosition + new Vector2(
                ((x + offsetX) / width - 0.5f) * size.x,
                ((y + offsetY) / height - 0.5f) * size.y);
        }
    }
}
