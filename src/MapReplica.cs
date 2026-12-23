using System.Collections.Generic;
using HutongGames.PlayMaker;
using TMProOld;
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
            public readonly List<Label> Labels = new List<Label>();
            public readonly List<GrubMarker> Grubs = new List<GrubMarker>();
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

        /// <summary>An area or place name, drawn by the game's own text component.</summary>
        internal class Label
        {
            public Transform Owner; // the area or room it hangs under in the game's map
            public Transform Source;
            public GameObject Copy;
            public string RequiredBool;
            public TextMeshPro Text;
        }

        internal class GrubMarker
        {
            public GameObject Source;
            public GameObject Copy;
            public string Scene;
        }

        /// <summary>The markers of one colour, which the player buys and places on the map.</summary>
        internal class MarkerSet
        {
            public string Placed; // name of the list of positions in the save data
            public GameObject[] Source;
            public GameObject[] Copies; // holders; the animated marker hangs inside
        }

        public readonly GameMap Source;
        public readonly GameObject Root;
        public readonly List<Area> Areas = new List<Area>();
        public readonly List<MarkerSet> Markers = new List<MarkerSet>();

        private readonly Dictionary<string, Area> areaByZone = new Dictionary<string, Area>();
        private readonly Dictionary<string, Room> roomByScene = new Dictionary<string, Room>();
        private readonly List<float> heights = new List<float>();
        private readonly HashSet<string> mapped = new HashSet<string>();
        private GameObject marker;
        private GameObject shade;
        private readonly int layer;

        internal GameObject Shade => shade;

        public MapReplica(GameMap source, int layer)
        {
            Source = source;
            this.layer = layer;
            Root = new GameObject("CornifersCorner Map");
            Root.SetActive(false);
            Object.DontDestroyOnLoad(Root);
            try
            {
                Build(source);
            }
            catch
            {
                Destroy();
                throw;
            }
            Root.SetActive(true);
        }

        private void Build(GameMap source)
        {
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

            AddMarkers(source.mapMarkersBlue, "placedMarkers_b");
            AddMarkers(source.mapMarkersRed, "placedMarkers_r");
            AddMarkers(source.mapMarkersYellow, "placedMarkers_y");
            AddMarkers(source.mapMarkersWhite, "placedMarkers_w");

            marker = CopyIcon(source.compassIcon);
            shade = InHolder(source.shadeMarker, Root.transform);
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

            foreach (Transform child in source.transform) AddLabels(area, child, source.transform, area.Copy.transform);
            foreach (Room room in area.Rooms)
                foreach (Transform child in room.Source.transform) AddLabels(area, child, room.Source.transform, room.Copy.transform);
            foreach (GrubPin grub in source.GetComponentsInChildren<GrubPin>(true)) AddGrub(area, grub);
        }

        private void AddLabels(Area area, Transform source, Transform owner, Transform parent)
        {
            // Rooms look after their own labels; "Next Area" signs belong to the quick map only.
            if (source.GetComponent<MapNextAreaDisplay>() != null) return;
            foreach (Room room in area.Rooms)
                if (room.Source == source.gameObject) return;

            if (source.GetComponent<SetTextMeshProGameText>() != null)
            {
                GameObject copy = CopyWhole(source.gameObject, parent);
                foreach (DisplayOnWorldMapOnly rule in copy.GetComponentsInChildren<DisplayOnWorldMapOnly>(true)) Object.DestroyImmediate(rule);
                copy.GetComponent<MeshRenderer>().enabled = true;
                string required = null;
                foreach (PlayMakerFSM fsm in source.GetComponents<PlayMakerFSM>()) required = required ?? StringVariable(fsm, "playerData bool");
                area.Labels.Add(new Label
                {
                    Owner = owner,
                    Source = source,
                    Copy = copy,
                    RequiredBool = required,
                    Text = copy.GetComponent<TextMeshPro>(),
                });
                return;
            }
            if (source.GetComponentInChildren<SetTextMeshProGameText>(true) == null) return;
            GameObject between = Child(source, parent);
            foreach (Transform child in source) AddLabels(area, child, owner, between.transform);
        }

        private void AddMarkers(GameObject[] source, string placed)
        {
            if (source == null || source.Length == 0) return;
            GameObject group = Child(source[0].transform.parent, Root.transform);
            var set = new MarkerSet { Placed = placed, Source = source, Copies = new GameObject[source.Length] };
            for (int i = 0; i < source.Length; i++)
            {
                GameObject holder = InHolder(source[i], group.transform);
                // This part is how the map screen finds the marker under its cursor; a second one
                // would get in the way of removing the real marker.
                foreach (InvMarker target in holder.GetComponentsInChildren<InvMarker>(true)) Object.DestroyImmediate(target.gameObject);
                set.Copies[i] = holder;
            }
            Markers.Add(set);
        }

        private void AddGrub(Area area, GrubPin source)
        {
            var renderer = source.GetComponent<SpriteRenderer>();
            if (renderer == null) return;
            // The pins sit in a group of their own next to the rooms.
            GameObject group = Child(source.transform.parent, area.Copy.transform);
            GameObject copy = Child(source.transform, group.transform);
            CopySprite(renderer, copy);
            area.Grubs.Add(new GrubMarker { Source = source.gameObject, Copy = copy, Scene = source.name });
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
            GameObject copy = CopyWhole(source, Root.transform);
            copy.SetActive(false);
            return copy;
        }

        /// <summary>
        /// Copies an animated object into an empty holder. Place and size are set on the holder, so
        /// they do not get mixed up with what the animation does.
        /// </summary>
        private GameObject InHolder(GameObject source, Transform parent)
        {
            if (source == null) return null;
            var holder = new GameObject(source.name) { layer = layer };
            holder.transform.SetParent(parent, false);
            holder.SetActive(false);
            GameObject copy = CopyWhole(source, holder.transform);
            copy.transform.localPosition = Vector3.zero;
            copy.SetActive(true);
            return holder;
        }

        private GameObject CopyWhole(GameObject source, Transform parent)
        {
            GameObject copy = Object.Instantiate(source, parent, false);
            foreach (PlayMakerFSM fsm in copy.GetComponentsInChildren<PlayMakerFSM>(true)) Object.DestroyImmediate(fsm);
            foreach (EventRegister register in copy.GetComponentsInChildren<EventRegister>(true)) Object.DestroyImmediate(register);
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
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

        /// <summary>
        /// Applies the game's own rules: which maps are owned, which rooms are drawn in, which pins were
        /// bought. False when a name was only just switched on and has no measured text yet.
        /// </summary>
        public bool Refresh(PlayerData pd, bool areaNames, float textScale, float pinScale, bool evenNames = true)
        {
            mapped.Clear();
            foreach (string scene in pd.GetVariable<List<string>>("scenesMapped")) mapped.Add(scene);
            bool all = pd.GetBool("mapAllRooms");
            bool quill = pd.GetBool("hasQuill");
            bool grubMap = pd.GetBool("hasPinGrub");
            var freed = pd.GetVariable<List<string>>("scenesGrubRescued");

            bool measured = true;
            float usualHeight = UsualLetterHeight();
            foreach (Area area in Areas)
            {
                bool owned = area.MapBool == null || pd.GetBool(area.MapBool);
                area.Copy.SetActive(owned);
                foreach (Label label in area.Labels)
                {
                    label.Copy.SetActive(areaNames && LabelOn(label, pd));
                    ScaleText(label, evenNames ? textScale * EvenScale(label, usualHeight) : textScale);
                    if (label.Copy.activeInHierarchy && !VisibleText(label, out _)) measured = false;
                }
                foreach (GrubMarker grub in area.Grubs)
                {
                    grub.Copy.SetActive(grubMap && !GrubFreed(grub.Scene, freed));
                    Resize(grub.Copy, grub.Source.transform.localScale, pinScale);
                }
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
                        Resize(pin.Renderer.gameObject, pin.Source.transform.localScale, pinScale);
                        bool unpaid = pin.PaidBool != null && !pd.GetBool(pin.PaidBool);
                        pin.Renderer.color = unpaid ? Color.gray : Color.white;
                    }
                }
            }

            foreach (MarkerSet set in Markers)
            {
                var placed = pd.GetVariable<List<Vector3>>(set.Placed);
                for (int i = 0; i < set.Copies.Length; i++)
                {
                    bool used = placed != null && i < placed.Count;
                    if (used) set.Copies[i].transform.localPosition = placed[i];
                    set.Copies[i].SetActive(used);
                    Resize(set.Copies[i], Vector3.one, pinScale);
                }
            }

            if (shade != null)
            {
                shade.transform.localPosition = Source.shadeMarker.transform.localPosition;
                shade.SetActive(pd.GetBool("soulLimited"));
                Resize(shade, Vector3.one, pinScale);
            }
            return measured;
        }

        /// <summary>The art of all pins and markers is centred on its object, so they stay on their spot.</summary>
        private static void Resize(GameObject pin, Vector3 full, float scale)
        {
            pin.transform.localScale = new Vector3(full.x * scale, full.y * scale, full.z);
        }

        /// <summary>
        /// Height of the letters a name is mostly made of, in map units, as the game's map has it. The
        /// names of areas are set in small capitals, those of places in lower case; their first
        /// letters are equally high, but the rest is not, and that is what makes area names look big.
        /// </summary>
        internal static float LetterHeight(Label label)
        {
            TextMeshPro text = label.Text;
            FaceInfo face = text.font.fontInfo;
            float letter = face.PointSize; // scripts without upper and lower case
            if (HasLowerCase(text.text))
            {
                float capital = GlyphHeight(text.font, 'H', face.PointSize * 0.7f);
                letter = (text.fontStyle & FontStyles.SmallCaps) != 0 ? capital * SmallCapitals
                    : (text.fontStyle & FontStyles.UpperCase) != 0 ? capital
                    : GlyphHeight(text.font, 'x', capital * 0.65f);
            }
            // The factor of 0.1 is how the text component turns font sizes into units.
            float height = letter / face.PointSize * face.Scale * text.fontSize * 0.1f;
            for (Transform t = label.Source; t != null && t.GetComponent<GameMap>() == null; t = t.parent) height *= t.localScale.y;
            return height;
        }

        private const float SmallCapitals = 0.8f; // fixed in the text component

        private static float GlyphHeight(TMP_FontAsset font, char letter, float otherwise)
        {
            return font.characterDictionary != null && font.characterDictionary.TryGetValue(letter, out TMP_Glyph glyph) ? glyph.height : otherwise;
        }

        private static bool HasLowerCase(string text)
        {
            foreach (char c in text)
                if (char.IsLower(c)) return true;
            return false;
        }

        /// <summary>The usual letter height; most names are those of places, so it is theirs.</summary>
        private float UsualLetterHeight()
        {
            heights.Clear();
            foreach (Area area in Areas)
                foreach (Label label in area.Labels) heights.Add(LetterHeight(label));
            if (heights.Count == 0) return 0f;
            heights.Sort();
            return heights[heights.Count / 2];
        }

        /// <summary>Brings the big names down to the usual size; never makes one bigger.</summary>
        private static float EvenScale(Label label, float usual)
        {
            float own = LetterHeight(label);
            return usual > 0f && own > usual ? usual / own : 1f;
        }

        /// <summary>
        /// Scales a name around the middle of its text; the object's own origin is often far from it.
        /// The text only has a size once it was drawn, until then it stays as in the game's map.
        /// </summary>
        private static void ScaleText(Label label, float scale)
        {
            Transform copy = label.Copy.transform;
            Vector3 position = label.Source.localPosition, size = label.Source.localScale;
            if (VisibleText(label, out Vector2 middle))
            {
                position += new Vector3(middle.x * size.x, middle.y * size.y, 0f) * (1f - scale);
                size = new Vector3(size.x * scale, size.y * scale, size.z);
            }
            copy.localPosition = position;
            copy.localScale = size;
        }

        /// <summary>Middle of the letters. The mesh is no help, it has unused points at its origin.</summary>
        private static bool VisibleText(Label label, out Vector2 middle)
        {
            middle = Vector2.zero;
            TMP_TextInfo info = label.Text.textInfo;
            if (info == null || info.characterInfo == null) return false;
            bool any = false;
            Vector2 low = Vector2.zero, high = Vector2.zero;
            for (int i = 0; i < info.characterCount && i < info.characterInfo.Length; i++)
            {
                TMP_CharacterInfo letter = info.characterInfo[i];
                if (!letter.isVisible) continue;
                low = any ? Vector2.Min(low, letter.bottomLeft) : (Vector2)letter.bottomLeft;
                high = any ? Vector2.Max(high, letter.topRight) : (Vector2)letter.topRight;
                any = true;
            }
            middle = (low + high) / 2f;
            return any;
        }

        private static bool LabelOn(Label label, PlayerData pd)
        {
            if (label.RequiredBool != null && !pd.GetBool(label.RequiredBool)) return false;
            for (Transform t = label.Source; t != null && t != label.Owner; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        /// <summary>Same test as the game's GrubPin: one scene holds three grubs and counts when all are free.</summary>
        private static bool GrubFreed(string scene, List<string> freed)
        {
            if (scene != "Ruins2_11") return freed.Contains(scene);
            foreach (string id in new[] { "Grub Bottle", "Grub Bottle 2", "Grub Bottle 3" })
            {
                PersistentBoolData state = SceneData.instance.FindMyState(new PersistentBoolData { sceneName = scene, id = id });
                if (state == null || !state.activated) return false;
            }
            return true;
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
