using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;

namespace CornifersCorner
{
    /// <summary>
    /// Our own copy of the game's map: plain sprite renderers that point at the sprites the game has
    /// already loaded, kept on a layer that no other camera draws. The game's own map object is only
    /// read, never changed.
    /// </summary>
    internal class MapReplica
    {
        internal class Area
        {
            public GameObject Source;
            public GameObject Copy;
            public string MapBool; // null: always owned, like Dirtmouth on the world map
            public readonly List<Room> Rooms = new List<Room>();
        }

        internal class Room
        {
            public Area Area;
            public string Scene;
            public GameObject Source;
            public GameObject Copy;
            public SpriteRenderer Renderer; // null for the few entries that only mark a position
            public Sprite FirstSprite;
            public Sprite FullSprite;
            public PlayMakerFSM AltSprite;
            public readonly List<Pin> Pins = new List<Pin>();

            /// <summary>Position in map space, the way the game's compass code computes it.</summary>
            public Vector2 MapPosition => (Vector2)Copy.transform.localPosition + (Vector2)Area.Copy.transform.localPosition;

            public Vector2 Size => Renderer != null && Renderer.sprite != null ? (Vector2)Renderer.sprite.bounds.size : Vector2.zero;
        }

        internal class Pin
        {
            public GameObject Source;
            public SpriteRenderer Renderer;
            public string TypeBool, SpecificBool, CompletedBool, PaidBool;
        }

        public readonly GameMap Source;
        public readonly GameObject Root;
        public readonly List<Area> Areas = new List<Area>();

        private readonly Dictionary<string, Area> areaByZone = new Dictionary<string, Area>();
        private readonly Dictionary<string, Room> roomByScene = new Dictionary<string, Room>();
        private readonly HashSet<string> mapped = new HashSet<string>();
        private readonly GameObject marker;
        private readonly GameObject shade;
        private readonly int layer;

        public MapReplica(GameMap source, int layer)
        {
            Source = source;
            this.layer = layer;
            Root = new GameObject("CornifersCorner Map");
            Root.SetActive(false);
            Object.DontDestroyOnLoad(Root);

            AddArea(source.areaAncientBasin, "mapAbyss", "ABYSS");
            AddArea(source.areaCity, "mapCity", "CITY", "KINGS_STATION", "SOUL_SOCIETY", "LURIENS_TOWER");
            AddArea(source.areaCliffs, "mapCliffs", "CLIFFS");
            AddArea(source.areaCrossroads, "mapCrossroads", "CROSSROADS", "SHAMAN_TEMPLE");
            AddArea(source.areaCrystalPeak, "mapMines", "MINES");
            AddArea(source.areaDeepnest, "mapDeepnest", "DEEPNEST", "BEASTS_DEN");
            AddArea(source.areaFogCanyon, "mapFogCanyon", "FOG_CANYON", "MONOMON_ARCHIVE");
            AddArea(source.areaFungalWastes, "mapFungalWastes", "WASTES", "QUEENS_STATION");
            AddArea(source.areaGreenpath, "mapGreenpath", "GREEN_PATH");
            AddArea(source.areaKingdomsEdge, "mapOutskirts", "OUTSKIRTS", "HIVE", "COLOSSEUM");
            AddArea(source.areaQueensGardens, "mapRoyalGardens", "ROYAL_GARDENS");
            AddArea(source.areaRestingGrounds, "mapRestingGrounds", "RESTING_GROUNDS");
            AddArea(source.areaDirtmouth, null, "TOWN", "KINGS_PASS");
            AddArea(source.areaWaterways, "mapWaterways", "WATERWAYS", "GODSEEKER_WASTE");

            marker = CopyIcon(source.compassIcon);
            shade = CopyIcon(source.shadeMarker);
            Root.SetActive(true);
        }

        public bool SourceAlive => Source != null;

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root);
        }

        // ---- building -----------------------------------------------------------------------

        private void AddArea(GameObject source, string mapBool, params string[] zones)
        {
            if (source == null) return;
            var area = new Area { Source = source, MapBool = mapBool, Copy = Child(source.transform, Root.transform) };
            Areas.Add(area);
            foreach (string zone in zones) areaByZone[zone] = area;

            foreach (Transform child in source.transform)
            {
                var renderer = child.GetComponent<SpriteRenderer>();
                // What is left without a sprite is text, the group of grub pins, and a few entries
                // that are only there to give a scene a position.
                if (renderer == null && (child.childCount > 0 || child.GetComponent<MeshRenderer>() != null)) continue;
                AddRoom(area, child, renderer);
            }
        }

        private void AddRoom(Area area, Transform source, SpriteRenderer renderer)
        {
            var room = new Room
            {
                Area = area,
                Scene = source.name,
                Source = source.gameObject,
                Copy = Child(source, area.Copy.transform),
            };
            if (renderer != null)
            {
                room.Renderer = CopySprite(renderer, room.Copy);
                room.FirstSprite = renderer.sprite;
                var rough = source.GetComponent<RoughMapRoom>();
                if (rough != null) room.FullSprite = rough.fullSprite;
                room.AltSprite = FindFsm(source.gameObject, "map_altsprite");
            }
            area.Rooms.Add(room);
            if (!roomByScene.ContainsKey(room.Scene)) roomByScene[room.Scene] = room;

            foreach (Transform child in source)
            {
                if (!child.name.StartsWith("pin", System.StringComparison.OrdinalIgnoreCase)) continue;
                var pinRenderer = child.GetComponent<SpriteRenderer>();
                if (pinRenderer == null) continue;
                AddPin(room, child, pinRenderer);
            }
        }

        private void AddPin(Room room, Transform source, SpriteRenderer renderer)
        {
            var pin = new Pin
            {
                Source = source.gameObject,
                Renderer = CopySprite(renderer, Child(source, room.Copy.transform)),
            };
            foreach (PlayMakerFSM fsm in source.GetComponents<PlayMakerFSM>())
            {
                pin.TypeBool = pin.TypeBool ?? StringVariable(fsm, "Pin Type Bool");
                pin.SpecificBool = pin.SpecificBool ?? StringVariable(fsm, "Specific Bool");
                pin.CompletedBool = pin.CompletedBool ?? StringVariable(fsm, "Completed Bool");
                pin.PaidBool = pin.PaidBool ?? StringVariable(fsm, "PlayerData Bool");
            }
            if (source.name == "Pin_Black_Egg") pin.TypeBool = "hasPinBlackEgg";
            room.Pins.Add(pin);
        }

        private GameObject Child(Transform source, Transform parent)
        {
            var copy = new GameObject(source.name) { layer = layer };
            copy.transform.SetParent(parent, false);
            copy.transform.localPosition = source.localPosition;
            copy.transform.localRotation = source.localRotation;
            copy.transform.localScale = source.localScale;
            return copy;
        }

        private static SpriteRenderer CopySprite(SpriteRenderer source, GameObject target)
        {
            var copy = target.AddComponent<SpriteRenderer>();
            copy.sprite = source.sprite;
            copy.color = source.color;
            copy.sharedMaterial = source.sharedMaterial;
            copy.flipX = source.flipX;
            copy.flipY = source.flipY;
            copy.sortingLayerID = source.sortingLayerID;
            copy.sortingOrder = source.sortingOrder;
            return copy;
        }

        /// <summary>
        /// Copies an animated icon as it is, without the state machines that would switch it off. Root
        /// is inactive at this point, so none of the copied components has started yet.
        /// </summary>
        private GameObject CopyIcon(GameObject source)
        {
            if (source == null) return null;
            GameObject copy = Object.Instantiate(source, Root.transform, false);
            foreach (PlayMakerFSM fsm in copy.GetComponentsInChildren<PlayMakerFSM>(true)) Object.DestroyImmediate(fsm);
            foreach (EventRegister register in copy.GetComponentsInChildren<EventRegister>(true)) Object.DestroyImmediate(register);
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            copy.SetActive(false);
            return copy;
        }

        private static PlayMakerFSM FindFsm(GameObject go, string name)
        {
            foreach (PlayMakerFSM fsm in go.GetComponents<PlayMakerFSM>())
                if (fsm.FsmName == name) return fsm;
            return null;
        }

        private static string StringVariable(PlayMakerFSM fsm, string name)
        {
            foreach (FsmString variable in fsm.FsmVariables.StringVariables)
                if (variable.Name == name) return string.IsNullOrEmpty(variable.Value) ? null : variable.Value;
            return null;
        }

        // ---- what is shown --------------------------------------------------------------------

        /// <summary>Applies the game's own rules: which maps are owned, which rooms are drawn in, which pins were bought.</summary>
        public void Refresh(PlayerData pd)
        {
            mapped.Clear();
            foreach (string scene in pd.GetVariable<List<string>>("scenesMapped")) mapped.Add(scene);
            bool all = pd.GetBool("mapAllRooms");
            bool quill = pd.GetBool("hasQuill");

            foreach (Area area in Areas)
            {
                bool owned = area.MapBool == null || pd.GetBool(area.MapBool);
                area.Copy.SetActive(owned);
                foreach (Room room in area.Rooms)
                {
                    bool isMapped = all || mapped.Contains(room.Scene);
                    // The rooms Cornifer has already sketched are switched on in the game's map from
                    // the start; the others are switched on once they are mapped.
                    bool visible = room.Source.activeSelf || (isMapped && quill);
                    room.Copy.SetActive(visible);
                    if (room.Renderer != null)
                    {
                        room.Renderer.sprite = AltSpriteFor(room, pd)
                            ?? (isMapped && room.FullSprite != null ? room.FullSprite : room.FirstSprite);
                    }
                    if (!owned || !visible) continue;
                    foreach (Pin pin in room.Pins)
                    {
                        pin.Renderer.enabled = PinVisible(pin, pd);
                        bool unpaid = pin.PaidBool != null && !pd.GetBool(pin.PaidBool);
                        pin.Renderer.color = unpaid ? Color.gray : Color.white;
                    }
                }
            }

            if (shade != null)
            {
                shade.transform.localPosition = Source.shadeMarker.transform.localPosition;
                shade.SetActive(pd.GetBool("soulLimited"));
            }
        }

        private static bool PinVisible(Pin pin, PlayerData pd)
        {
            if (!pin.Source.activeSelf) return false;
            if (pin.CompletedBool != null && pd.GetBool(pin.CompletedBool)) return false;
            if (pin.TypeBool != null && !pd.GetBool(pin.TypeBool)) return false;
            return pin.SpecificBool == null || pd.GetBool(pin.SpecificBool);
        }

        private static Sprite AltSpriteFor(Room room, PlayerData pd)
        {
            if (room.AltSprite == null) return null;
            string flag = StringVariable(room.AltSprite, "PD Bool");
            string scene = StringVariable(room.AltSprite, "Other Scene Visited");
            string id = StringVariable(room.AltSprite, "PB ID");
            bool changed = flag != null && pd.GetBool(flag)
                || scene != null && pd.GetVariable<List<string>>("scenesVisited").Contains(scene);
            if (!changed && id != null)
            {
                PersistentBoolData state = SceneData.instance.FindMyState(new PersistentBoolData
                {
                    id = id,
                    sceneName = StringVariable(room.AltSprite, "PB SceneName"),
                });
                changed = state != null && state.activated;
            }
            if (!changed) return null;
            foreach (FsmObject variable in room.AltSprite.FsmVariables.ObjectVariables)
                if (variable.Name == "Sprite") return variable.Value as Sprite;
            return null;
        }

        // ---- positions --------------------------------------------------------------------------

        /// <summary>The map entry of a scene, or null when the scene has no place on the map.</summary>
        public Room FindRoom(string zone, string scene)
        {
            switch (zone)
            {
                case "DREAM_WORLD":
                case "WHITE_PALACE":
                case "GODS_GLORY":
                    return null;
            }
            if (string.IsNullOrEmpty(scene)) return null;
            if (zone != null && areaByZone.TryGetValue(zone, out Area area))
            {
                foreach (Room room in area.Rooms)
                    if (room.Scene == scene) return room;
            }
            // Some scenes carry a map zone the game's compass does not know, or sit in a neighbour's map.
            return roomByScene.TryGetValue(scene, out Room found) ? found : null;
        }

        public void SetMarker(bool visible, Vector2 position)
        {
            if (marker == null) return;
            if (marker.activeSelf != visible) marker.SetActive(visible);
            marker.transform.localPosition = new Vector3(position.x, position.y, -1f);
        }

        public Vector2 MarkerPosition => marker == null ? Vector2.zero : (Vector2)marker.transform.localPosition;
    }
}
