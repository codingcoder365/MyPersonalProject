using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Original, runtime-built casino set. Owns its generated art and leaves the table/seat contract intact.</summary>
    public sealed class CasinoAtmosphere : MonoBehaviour
    {
        const string RootName = "Casino Atmosphere";
        const float WindowIdleIntensity = 2f, WindowFlashIntensity = 3f;
        readonly List<Object> owned = new List<Object>();
        readonly List<GameObject> hidden = new List<GameObject>();
        readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        readonly List<Transform> dust = new List<Transform>();
        readonly List<Vector3> dustHomes = new List<Vector3>();
        readonly List<Light> practicals = new List<Light>();
        readonly List<float> practicalLevels = new List<float>();
        readonly List<Transform> pendants = new List<Transform>();
        readonly List<Quaternion> pendantRotations = new List<Quaternion>();
        readonly Dictionary<string, Material> propMaterials = new Dictionary<string, Material>();
        readonly List<LightState> oldLights = new List<LightState>();
        struct LightState { public Light Light; public Color Color; public float Intensity; public bool Enabled; }
        AmbientMode oldAmbientMode;
        Color oldAmbient;
        Material ink, wall, panel, velvet, wood, brass, ivory, warm, felt, redChip, tealChip, iron, moon;
        Material[] boardWood;
        Shader feltLitShader, feltClothShader;
        GameObject propKit;
        Material jukeboxGlow;
        Color jukeboxGlowColor;
        Light windowLight;
        Color windowColor;
        readonly System.Random stormRandom = new System.Random(4521);
        float nextStorm, flashStart = -100, thunderAt = -1;
        Sfx stormSfx;
        Transform bell;
        Collider bellHit;
        Vector3 bellHome;
        float bellSpring, hover;
        float dangerTarget, danger, breath, toyStarted = -100, jukeboxBump;
        bool holdingBreath;
        Light roomLight, jukeboxLight;
        AdaptiveMusic adaptiveMusic;
        Transform jukebox;
        Quaternion jukeboxHome;
        Collider jukeboxHit, diceHit;
        readonly Transform[] toyDice = new Transform[2];
        readonly Quaternion[] diceFrom = new Quaternion[2], diceTo = new Quaternion[2];
        readonly Vector3[] diceHomes = new Vector3[2];
        readonly System.Random toyRandom = new System.Random(7651);
        int diceRolls;
        bool toysAllowed = true;
        float bellReadyAt, hintUntil = -1;
        Text toyHint;
        CanvasGroup toyHintGroup;
        RectTransform hintCanvasRoot;
        Canvas hintCanvas;
        Vector3 hintPoint;
        string hintMessage;
        public float Tension => danger;
        public bool ToysAvailable => toysAllowed;
        /// <summary>Local material comparison switch; preserves the same felt colour/texture and all lighting.</summary>
        public bool FeltSheenEnabled
        {
            get => felt && feltClothShader && felt.shader == feltClothShader;
            set
            {
                if (!felt || !feltLitShader) return;
                felt.shader = value && feltClothShader && feltClothShader.isSupported ? feltClothShader : feltLitShader;
            }
        }

        public void Apply(GameView view)
        {
            dangerTarget = PublicStakes.Danger(view);
            holdingBreath = PublicStakes.HoldingBreath(view);
            if (view == null)
            {
                hintUntil = -1; hintMessage = null;
                if (toyHintGroup) toyHintGroup.alpha = 0;
            }
            bool allowed = view == null || (!view.Over && view.Scene == null);
            if (toysAllowed && !allowed)
            {
                hintUntil = -1; hintMessage = null;
                if (toyHintGroup) toyHintGroup.alpha = 0;
                if (!stormSfx) stormSfx = FindAnyObjectByType<Sfx>();
                if (stormSfx) stormSfx.StopToySounds();
            }
            toysAllowed = allowed;
        }
        int advice;
        readonly string[] adviceLines = {
            "The House: trust absolutely nobody.", "The House: confidence is free. Being wrong isn't.",
            "The House: excellent service. Terrible odds.", "The House: your poker face needs a poker face."
        };

        public static CasinoAtmosphere Ensure()
        {
            var existing = GameObject.Find(RootName);
            if (existing) return existing.GetComponent<CasinoAtmosphere>();
            var set = new GameObject(RootName).AddComponent<CasinoAtmosphere>();
            set.Build();
            return set;
        }

        void Build()
        {
            ink = Mat("Ink", "17191f"); wall = Mat("Cold barn shadows", "25303c");
            panel = Mat("Flaking green paint", "3d5148"); velvet = Mat("Salvaged burgundy fabric", "563641");
            wood = Mat("Old walnut", "624936"); brass = Mat("Tarnished brass", "94764e", .35f, .22f);
            ivory = Mat("Stained paper", "cdbb94"); warm = Mat("Warm bulb glass", "d3aa72", 0, 0, true);
            iron = Mat("Rusted iron", "3c3d40", .25f, .18f); moon = Mat("Moonlit opening", "43586b", 0, 0, true);
            felt = Mat("Worn green felt", "496c57");
            feltLitShader = felt.shader;
            feltClothShader = Resources.Load<Shader>("Shaders/FeltCloth");
            FeltSheenEnabled = true;
            redChip = Mat("Red enamel", "b5524f", .1f, .3f); tealChip = Mat("Teal enamel", "40998e", .1f, .3f);
            BuildSurfaceTextures();
            propKit = Resources.Load<GameObject>("Environment/CasinoProps");
            var weave = Texture("Felt weave", 128, (x, y) => {
                float v = .80f + ((x * 13 + y * 37) % 19) / 95f;
                if (x % 4 == 0 || y % 4 == 0) v *= .94f;
                return new Color(v, v, v);
            });
            felt.SetTexture("_BaseMap", weave); felt.SetTextureScale("_BaseMap", new Vector2(8, 8));
            Replace("TableTop", felt); Replace("TableRim", wood); Replace("TableBase", ink);
            Hide("BackWall"); Hide("LeftWall"); Hide("RightWall");
            Hide("NeonSign"); Hide("NeonSignLow"); Hide("BarCounter");
            oldAmbientMode = RenderSettings.ambientMode; oldAmbient = RenderSettings.ambientLight;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.27f, .29f, .33f);
            TuneLight("Room Light", new Color(.74f, .77f, .82f), .65f);
            var room = GameObject.Find("Room Light"); if (room) roomLight = room.GetComponent<Light>();
            TuneLight("Table Lamp", new Color(1, .82f, .58f), 0, false);
            TuneLight("Neon Glow Left", new Color(.45f, .60f, .8f), 0);
            TuneLight("Neon Glow Right", new Color(.45f, .60f, .8f), 0);
            BuildFloor(); BuildWalls(); BuildSalvage(); BuildTable(); BuildDetails();
            nextStorm = Time.unscaledTime + 26 + (float)stormRandom.NextDouble() * 14;
        }

        void BuildSurfaceTextures()
        {
            var grain = Texture("Worn walnut grain", 256, (x, y) => {
                float warp = Mathf.Sin(y * .043f) * 7 + Mathf.Sin(y * .017f + 2) * 4;
                float streak = Mathf.Sin((x + warp) * .18f) * .045f;
                float pores = ((x * 29 + y * 11) % 37) / 740f;
                float v = .79f + streak + pores + Mathf.PerlinNoise(x * .036f, y * .008f) * .21f;
                return new Color(v, v, v, 1);
            });
            wood.SetTexture("_BaseMap", grain); wood.SetTextureScale("_BaseMap", new Vector2(2, 3));
            boardWood = new[] { wood, Mat("Grey weathered board", "4c4841"), Mat("Dry oak board", "6c5842"), Mat("Smoke stained board", "493b31"), Mat("Faded painted board", "4d5149") };
            foreach (var board in boardWood) { board.SetTexture("_BaseMap", grain); board.SetTextureScale("_BaseMap", new Vector2(1, 4)); }
            var textile = Texture("Worn velvet nap", 128, (x, y) => {
                float v = .82f + ((x * 17 + y * 31) % 23) / 170f;
                v += Mathf.Sin(x * .14f) * .035f;
                return new Color(v, v, v, 1);
            });
            velvet.SetTexture("_BaseMap", textile); velvet.SetTextureScale("_BaseMap", new Vector2(3, 3));
            panel.SetTexture("_BaseMap", grain); panel.SetTextureScale("_BaseMap", new Vector2(1, 3));
        }

        void TuneLight(string name, Color color, float intensity, bool enabled = true)
        {
            var go = GameObject.Find(name);
            if (!go || !go.TryGetComponent<Light>(out var light)) return;
            oldLights.Add(new LightState { Light = light, Color = light.color, Intensity = light.intensity, Enabled = light.enabled });
            light.color = color; light.intensity = intensity; light.enabled = enabled;
        }

        Material Mat(string name, string hex, float metal = 0, float smoothness = .16f, bool unlit = false)
        {
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = "Casino / " + name, enableInstancing = true };
            var c = PlaceholderArt.Hex(hex);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            owned.Add(m); return m;
        }

        Texture2D Texture(string name, int size, System.Func<int, int, Color> pixel)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Repeat };
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) colors[y * size + x] = pixel(x, y);
            t.SetPixels(colors); t.Apply(false, true); owned.Add(t); return t;
        }

        void Hide(string name)
        {
            var go = GameObject.Find(name);
            if (go) { hidden.Add(go); go.SetActive(false); }
        }

        void Replace(string name, Material mat)
        {
            var go = GameObject.Find(name);
            if (!go || !go.TryGetComponent<Renderer>(out var r)) return;
            originalMaterials[r] = r.sharedMaterials; r.sharedMaterial = mat;
        }

        GameObject Shape(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Transform parent = null, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name;
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var hit = go.GetComponent<Collider>(); if (hit && !collider) { hit.enabled = false; Destroy(hit); }
            return go;
        }

        GameObject Box(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent = null) => Shape(name, PrimitiveType.Cube, pos, scale, mat, parent);

        void Path(string name, IList<Vector3> points, float width, Material mat, bool loop = false, Transform parent = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent ? parent : transform, false);
            var line = go.AddComponent<LineRenderer>(); line.useWorldSpace = false;
            line.generateLightingData = true;
            line.sharedMaterial = mat; line.loop = loop; line.widthMultiplier = width;
            line.numCapVertices = 3; line.numCornerVertices = 3;
            line.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) line.SetPosition(i, points[i]);
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
        }

        void Oval(string name, Vector3 center, float rx, float rz, float width, Material mat, int count = 96)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i < count; i++) { float a = i * Mathf.PI * 2 / count; pts.Add(center + new Vector3(Mathf.Cos(a) * rx, 0, Mathf.Sin(a) * rz)); }
            Path(name, pts, width, mat, true);
        }

        void BuildFloor()
        {
            Box("Dark gaps under floorboards", new Vector3(0, -.065f, .5f), new Vector3(14, .035f, 15), ink);
            for (int x = -12; x <= 12; x++)
                for (int row = 0; row < 3; row++)
                {
                    float offset = (x % 2 == 0 ? 0 : .38f);
                    var plank = Box("Uneven reclaimed floorboard", new Vector3(x * .52f, -.018f + Mathf.Sin(x * 13 + row) * .003f, -4.2f + row * 4.52f + offset), new Vector3(.509f, .065f, 4.50f), boardWood[Mathf.Abs(x * 7 + row * 3) % boardWood.Length]);
                    plank.transform.localRotation = Quaternion.Euler(0, Mathf.Sin(x + row) * .12f, 0);
                }
            var rug = Mat("Stained casino carpet", "ffffff");
            var weave = Texture("Threadbare rug pattern", 256, (x, y) => {
                float dx = (x - 127.5f) / 256, dy = (y - 127.5f) / 256;
                float radius = Mathf.Sqrt(dx * dx + dy * dy), angle = Mathf.Atan2(dy, dx);
                Color c = PlaceholderArt.Hex(radius > .40f ? "352c31" : "583440");
                if (radius > .405f && radius < .45f && Mathf.Abs(Mathf.Sin(angle * 17)) < .27f) c = PlaceholderArt.Hex("826247");
                float wear = .65f + Mathf.PerlinNoise(x * .035f, y * .035f) * .36f;
                c *= wear + ((x * 23 + y * 7) % 19) / 210f; c.a = 1; return c;
            });
            rug.SetTexture("_BaseMap", weave);
            Shape("Salvaged oval casino carpet", PrimitiveType.Cylinder, new Vector3(0, .027f, .2f), new Vector3(6.5f, .007f, 4.8f), rug);
            Oval("Frayed rug binding", new Vector3(0, .037f, .2f), 3.12f, 2.27f, .023f, wood);
            for (int i = 0; i < 13; i++)
            {
                float x = -4.5f + (i % 5) * .12f, z = 2.8f + (i / 5) * .11f;
                Path("Straw caught between planks", new[] { new Vector3(x, .028f, z), new Vector3(x + .20f, .03f, z + Mathf.Sin(i) * .17f) }, .009f, ivory);
            }
        }

        void BuildWalls()
        {
            // The room is an improvised casino inside a tired barn, with cold light through its gaps.
            Box("Night behind barn boards", new Vector3(0, 2.2f, 4.62f), new Vector3(14, 4.5f, .03f), wall);
            for (int i = 0; i < 27; i++)
            {
                float x = (i - 13) * .49f;
                var material = boardWood[(i * 7) % boardWood.Length];
                if (x > 2.65f && x < 4.45f)
                {
                    Board("Short board below broken window", new Vector3(x, .62f, 4.38f), .474f, 1.24f, .075f, material, i);
                    Board("Broken board above window", new Vector3(x, 3.62f, 4.38f), .474f, 1.03f + Mathf.Sin(i) * .12f, .075f, material, i);
                }
                else Board("Weathered barn wall plank", new Vector3(x, 2.02f, 4.38f), .474f, 4.05f + Mathf.Sin(i * 1.7f) * .10f, .075f, material, i);
                for (int j = 0; j < 2; j++)
                    Box("Old square nail head", new Vector3(x + .13f, .36f + j * 2.83f, 4.325f), new Vector3(.021f, .021f, .012f), iron);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 15; i++)
                {
                    var board = Board("Side wall timber", new Vector3(side * 6.43f, 2, -2.6f + i * .49f), .478f, 4.05f, .085f, boardWood[(i * 3 + 1) % boardWood.Length], i);
                    board.localRotation = Quaternion.Euler(0, side * 90, 0);
                }
                Beam("Heavy rear upright", new Vector3(side * 2.72f, 0, 4.12f), new Vector3(side * 2.74f, 3.43f, 4.12f), .24f, .28f, boardWood[3]);
                Beam("Crooked diagonal brace", new Vector3(side * 5.95f, 2.05f, 4.11f), new Vector3(side * 3.8f, 3.14f, 4.11f), .13f, .14f, boardWood[1]);
            }
            Beam("Sagging rear crossbeam", new Vector3(-6.45f, 3.13f, 4.08f), new Vector3(6.45f, 3.04f, 4.08f), .22f, .30f, boardWood[3]);
            for (int i = 0; i < 3; i++)
            {
                float z = -.8f + i * 2.5f;
                Beam("Left roof rafter", new Vector3(-6.4f, 3.2f, z), new Vector3(0, 5.05f, z), .20f, .25f, boardWood[3]);
                Beam("Right roof rafter", new Vector3(0, 5.05f, z), new Vector3(6.4f, 3.2f, z), .20f, .25f, boardWood[3]);
            }
            BrokenWindow();
            MakeshiftSign();
            Poster("No-credit notice", "NO CREDIT", "YES, THAT MEANS YOU.", new Vector3(-2.12f, 2.12f, 4.17f), .62f, -6);
            Poster("Refund policy", "NO REFUNDS", "THE ROOF IS NOT INSURED.", new Vector3(5.25f, 1.95f, 4.24f), .77f, 5);
            BuildChairs();
        }

        Transform Board(string name, Vector3 position, float width, float height, float depth, Material material, int seed)
        {
            const int count = 5;
            var vertices = new Vector3[count * 4]; var uv = new Vector2[vertices.Length]; var triangles = new List<int>();
            for (int face = 0; face < 2; face++)
                for (int i = 0; i < count; i++)
                {
                    float t = i / (count - 1f), bend = Mathf.Sin(t * Mathf.PI + seed) * .014f;
                    int n = face * count * 2 + i * 2;
                    vertices[n] = new Vector3(-width * .5f + Mathf.Sin(i + seed) * .008f, (t - .5f) * height, (face == 0 ? -depth : depth) * .5f + bend);
                    vertices[n + 1] = new Vector3(width * .5f + Mathf.Sin(i * 2 + seed) * .009f, (t - .5f) * height, vertices[n].z);
                    uv[n] = new Vector2(0, t); uv[n + 1] = new Vector2(1, t);
                }
            for (int i = 0; i < count - 1; i++)
            {
                int a = i * 2, b = a + count * 2;
                Quad(triangles, a, a + 2, a + 3, a + 1); Quad(triangles, b, b + 1, b + 3, b + 2);
                Quad(triangles, a, b, b + 2, a + 2); Quad(triangles, a + 1, a + 3, b + 3, b + 1);
            }
            Quad(triangles, 0, 1, count * 2 + 1, count * 2);
            Quad(triangles, count * 2 - 2, count * 4 - 2, count * 4 - 1, count * 2 - 1);
            var mesh = new Mesh { name = name, vertices = vertices, uv = uv, triangles = triangles.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(transform, false); go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(seed * 2.3f) * .5f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        static void Quad(List<int> triangles, int a, int b, int c, int d)
        { triangles.Add(a); triangles.Add(b); triangles.Add(c); triangles.Add(a); triangles.Add(c); triangles.Add(d); }

        Transform Beam(string name, Vector3 from, Vector3 to, float width, float depth, Material material)
        {
            var beam = Box(name, (from + to) * .5f, new Vector3(width, Vector3.Distance(from, to), depth), material).transform;
            beam.localRotation = Quaternion.FromToRotation(Vector3.up, to - from); return beam;
        }

        void BrokenWindow()
        {
            var p = new Vector3(3.53f, 2.13f, 4.49f);
            Box("Cold open window", p, new Vector3(1.8f, 1.75f, .02f), moon);
            var moonDisc = Mat("Distant hazy moon", "718391", 0, 0, true);
            Shape("Moon through a missing pane", PrimitiveType.Sphere, p + new Vector3(.43f, .42f, -.035f), new Vector3(.24f, .24f, .012f), moonDisc);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Rough window jamb", p + new Vector3(side * .95f, 0, -.19f), new Vector3(.105f, 1.87f, .13f), boardWood[2]).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
                Box("Rough window lintel", p + new Vector3(0, side * .91f, -.19f), new Vector3(2.02f, .10f, .17f), boardWood[2]).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
            Beam("Broken diagonal shutter", p + new Vector3(-.87f, -.77f, -.24f), p + new Vector3(.48f, .47f, -.24f), .16f, .055f, boardWood[1]).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            Box("Last surviving window slat", p + new Vector3(.46f, -.01f, -.22f), new Vector3(.07f, 1.65f, .05f), wood).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            Box("Window sill", p + new Vector3(0, -.96f, -.32f), new Vector3(2.08f, .09f, .4f), boardWood[2]).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            windowColor = moon.color;
            var lightGo = new GameObject("Cool light through barn window", typeof(Light)); lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = p + new Vector3(0, .30f, 1.10f);
            lightGo.transform.localRotation = Quaternion.LookRotation(new Vector3(-.28f, -.22f, -1));
            windowLight = lightGo.GetComponent<Light>(); windowLight.type = LightType.Spot; windowLight.color = new Color(.48f, .65f, .90f);
            windowLight.range = 9.2f; windowLight.spotAngle = 58; windowLight.innerSpotAngle = 38; windowLight.intensity = WindowIdleIntensity;
            windowLight.shadows = LightShadows.Soft; windowLight.shadowStrength = .80f; windowLight.shadowBias = .035f; windowLight.shadowNormalBias = .10f; windowLight.shadowNearPlane = .08f;
        }

        void MakeshiftSign()
        {
            var sign = new GameObject("Crooked makeshift casino sign").transform; sign.SetParent(transform, false);
            sign.localPosition = new Vector3(.1f, 2.5f, 4.04f); sign.localRotation = Quaternion.Euler(0, 0, -3.2f);
            for (int i = 0; i < 3; i++)
            {
                var board = Board("Scavenged sign plank", Vector3.zero, .24f, 3.18f + i * .045f, .07f, i == 1 ? boardWood[3] : boardWood[0], i + 17);
                board.SetParent(sign, false); board.localPosition = new Vector3((i - 1) * .025f, (i - 1) * .245f, 0); board.localRotation = Quaternion.Euler(0, 0, 90 + (i - 1) * .6f);
            }
            var lettering = Sign("Painted sign lettering", "THE RACKET", "FINE ESTABLISHMENT. IGNORE THE ROOF.", Vector3.zero, 2.87f);
            lettering.SetParent(sign, false); lettering.localPosition = new Vector3(0, 0, -.055f);
            for (int side = -1; side <= 1; side += 2)
                Path("Sign hanging wire", new[] { new Vector3(side * 1.17f + .1f, 3.08f, 4.02f), new Vector3(side * 1.17f + .1f, 2.83f - side * .06f, 4.01f) }, .011f, iron);
        }

        void BuildChairs()
        {
            var centers = new[] { new Vector3(-2.35f, 0, 1.01f), new Vector3(-.85f, 0, 1.91f), new Vector3(.85f, 0, 1.91f), new Vector3(2.35f, 0, 1.01f) };
            for (int i = 0; i < centers.Length; i++)
            {
                var chair = new GameObject("Mismatched scavenged chair " + i).transform; chair.SetParent(transform, false); chair.localPosition = centers[i];
                chair.localRotation = Quaternion.Euler(0, i == 0 ? 9 : i == 3 ? -8 : i == 1 ? -3 : 5, 0);
                Material frame = i == 3 ? iron : boardWood[i];
                Box("Worn chair seat", new Vector3(0, .37f, 0), new Vector3(.72f, .085f, .61f), i == 2 ? velvet : frame, chair);
                for (int side = -1; side <= 1; side += 2)
                {
                    Box("Rear chair upright", new Vector3(side * .32f, .67f, .25f), new Vector3(.065f, 1.30f, .065f), frame, chair);
                    Box("Front chair leg", new Vector3(side * .31f, .19f, -.23f), new Vector3(.065f, .38f, .065f), frame, chair);
                }
                if (i == 2) Shape("Torn upholstered chair back", PrimitiveType.Cube, new Vector3(0, .96f, .26f), new Vector3(.58f, .54f, .09f), velvet, chair);
                else for (int j = 0; j < (i == 1 ? 2 : 3); j++)
                    Box("Unequal chair back slat", new Vector3(0, .77f + j * .18f, .26f), new Vector3(.63f, i == 1 ? .13f : .09f, .055f), i == 3 ? panel : frame, chair).transform.localRotation = Quaternion.Euler(0, 0, j == 1 ? 2 : -1);
            }
        }

        void Arch(string name, float x, float bottom, float z, float width, float height, Material mat)
        {
            float r = width * .5f, shoulder = bottom + height - r;
            var edge = new List<Vector3> { new Vector3(x - r, bottom, z), new Vector3(x + r, bottom, z) };
            for (int i = 0; i <= 40; i++) { float a = i * Mathf.PI / 40; edge.Add(new Vector3(x + Mathf.Cos(a) * r, shoulder + Mathf.Sin(a) * r, z)); }
            var verts = new List<Vector3> { new Vector3(x, bottom + height * .45f, z) }; verts.AddRange(edge);
            var tris = new List<int>();
            for (int i = 0; i < edge.Count; i++) { tris.Add(0); tris.Add((i + 1) % edge.Count + 1); tris.Add(i + 1); }
            var uv = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++) uv[i] = new Vector2(verts[i].x * .5f, verts[i].y * .5f);
            var mesh = new Mesh { name = name }; mesh.SetVertices(verts); mesh.uv = uv; mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Path(name + " brass outline", edge, .045f, brass, true);
        }

        Transform Sign(string name, string title, string subtitle, Vector3 pos, float width)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas)); go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; rt.localPosition = pos; rt.sizeDelta = new Vector2(1000, 220); rt.localScale = Vector3.one * (width / 1000f);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var t = Ui.Label(rt, "Title", title, title.Length > 11 ? 90 : 116, PlaceholderArt.Hex("f4d694"), TextAnchor.MiddleCenter, FontStyle.Bold);
            t.font = Ui.DisplayFont; t.fontStyle = FontStyle.Normal;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 50; t.resizeTextMaxSize = title.Length > 11 ? 90 : 116;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 27), new Vector2(1000, 150));
            var sub = Ui.Label(rt, "Subtitle", subtitle, 29, PlaceholderArt.Hex("d1a77a"), TextAnchor.MiddleCenter, FontStyle.Bold);
            sub.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -64), new Vector2(1000, 45));
            return rt;
        }

        void Poster(string name, string title, string subtitle, Vector3 pos, float width, float tilt)
        {
            var root = new GameObject(name).transform; root.SetParent(transform, false); root.localPosition = pos; root.localRotation = Quaternion.Euler(0, 0, tilt);
            Box("Tattered backing board", Vector3.zero, new Vector3(width, width * .50f, .022f), boardWood[1], root);
            Box("Yellowed notice paper", new Vector3(0, 0, -.015f), new Vector3(width * .92f, width * .42f, .007f), ivory, root);
            var canvasGo = new GameObject("Printed house notice", typeof(RectTransform), typeof(Canvas)); canvasGo.transform.SetParent(root, false);
            var rt = (RectTransform)canvasGo.transform; rt.localPosition = new Vector3(0, 0, -.023f); rt.localScale = Vector3.one * (width / 1000f); rt.sizeDelta = new Vector2(1000, 420);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var titleLabel = Ui.Label(rt, "Title", title, 104, PlaceholderArt.Hex("3b302b"), TextAnchor.MiddleCenter, FontStyle.Bold);
            titleLabel.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 52), new Vector2(920, 170));
            var sub = Ui.Label(rt, "Small print", subtitle, 38, PlaceholderArt.Hex("5b4736"), TextAnchor.MiddleCenter, FontStyle.Bold);
            sub.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -92), new Vector2(860, 80));
            Shape("Rusty notice tack", PrimitiveType.Sphere, new Vector3(0, width * .20f, -.026f), new Vector3(.025f, .025f, .012f), iron, root);
        }

        void BuildSalvage()
        {
            SpawnProp("BackBarCabinet", new Vector3(-4.15f, .035f, 3.85f), new Vector3(0, 169, 0), 1);
            jukebox = SpawnProp("Jukebox", new Vector3(4.94f, .035f, 3.44f), new Vector3(0, 195, -1.2f), 1.05f);
            if (jukebox)
            {
                jukeboxHome = jukebox.localRotation;
                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var mesh in jukebox.GetComponentsInChildren<MeshFilter>())
                    if (mesh.sharedMesh) foreach (var corner in new[] { mesh.sharedMesh.bounds.min, mesh.sharedMesh.bounds.max })
                        bounds.Encapsulate(jukebox.InverseTransformPoint(mesh.transform.TransformPoint(corner)));
                var hit = jukebox.gameObject.AddComponent<BoxCollider>(); hit.center = bounds.center; hit.size = bounds.size;
                jukeboxHit = hit;
                var glow = new GameObject("Jukebox amber spill", typeof(Light)); glow.transform.SetParent(jukebox, false);
                glow.transform.localPosition = new Vector3(0, .65f, .28f);
                jukeboxLight = glow.GetComponent<Light>(); jukeboxLight.type = LightType.Point;
                jukeboxLight.color = new Color(1, .58f, .26f); jukeboxLight.range = 2.3f; jukeboxLight.intensity = .40f;
                // This material belongs only to this indicator. The imported GlowAmber is the pendant bulb.
                jukeboxGlow = Mat("Jukebox amber indicator", "bc945a", 0, 0, true);
                jukeboxGlowColor = jukeboxGlow.color;
                Shape("Jukebox indicator bezel", PrimitiveType.Sphere, new Vector3(.25f, .75f, .277f),
                    new Vector3(.063f, .063f, .022f), brass, jukebox);
                Shape("Jukebox amber indicator", PrimitiveType.Sphere, new Vector3(.25f, .75f, .290f),
                    new Vector3(.042f, .042f, .021f), jukeboxGlow, jukebox);
            }
            SpawnProp("FramedPortrait", new Vector3(-5.58f, 1.63f, 4.14f), new Vector3(0, 180, 8), .76f);
            SpawnProp("WoodCrate", new Vector3(-4.90f, .025f, 2.71f), new Vector3(0, 163, 0), 1);
            SpawnProp("Barrel", new Vector3(-3.73f, .025f, 3.02f), new Vector3(0, 182, 0), 1);
            SpawnProp("CuriosityTray", new Vector3(-3.73f, .95f, 3.02f), new Vector3(0, 161, 0), .78f);
            SpawnProp("WoodCrate", new Vector3(5.64f, .025f, 2.54f), new Vector3(0, 193, 0), .94f);
            SpawnProp("WoodCrate", new Vector3(5.59f, .65f, 2.56f), new Vector3(0, 211, -2), .83f);

            var lampPos = new Vector3(-1.70f, 2.60f, 2.30f);
            var lamp = SpawnProp("PendantLamp", lampPos, new Vector3(0, 180, 0), .85f);
            if (lamp)
            {
                var pivot = new GameObject("Loose pendant suspension").transform; pivot.SetParent(transform, false); pivot.localPosition = lampPos + Vector3.up * .63f;
                lamp.SetParent(pivot, true); pendants.Add(pivot); pendantRotations.Add(pivot.localRotation);
                Path("Pendant electrical cord", new[] { pivot.localPosition, new Vector3(-1.67f, 4.53f, 2.30f) }, .012f, iron);
                var lightGo = new GameObject("Warm salvage lamp", typeof(Light)); lightGo.transform.SetParent(pivot, false); lightGo.transform.localPosition = new Vector3(0, -.68f, 0);
                lightGo.transform.localRotation = Quaternion.LookRotation(pivot.InverseTransformPoint(new Vector3(0, .8f, .2f)) - lightGo.transform.localPosition);
                var light = lightGo.GetComponent<Light>(); light.type = LightType.Spot; light.color = new Color(1, .82f, .58f);
                light.range = 7.2f; light.spotAngle = 84; light.innerSpotAngle = 53; light.intensity = 11;
                light.shadows = LightShadows.Soft; light.shadowStrength = .78f; light.shadowBias = .035f; light.shadowNormalBias = .12f; light.shadowNearPlane = .08f;
                practicals.Add(light); practicalLevels.Add(11);
            }
            else Sconce(lampPos);

            var sack = Mat("Dusty burlap", "7b7059");
            var weave = Texture("Burlap threads", 64, (x, y) => { float v = x % 4 < 1 || y % 4 < 1 ? .68f : .93f; return new Color(v, v, v, 1); });
            sack.SetTexture("_BaseMap", weave); sack.SetTextureScale("_BaseMap", new Vector2(3, 3));
            Shape("Forgotten burlap sack", PrimitiveType.Sphere, new Vector3(4.14f, .31f, 3.52f), new Vector3(.55f, .65f, .44f), sack).transform.localRotation = Quaternion.Euler(0, 10, -8);
            Shape("Tied sack neck", PrimitiveType.Cylinder, new Vector3(4.09f, .64f, 3.52f), new Vector3(.13f, .05f, .12f), sack);
            Oval("Sack string", new Vector3(4.09f, .64f, 3.52f), .071f, .065f, .013f, wood, 16);
        }

        Transform SpawnProp(string module, Vector3 position, Vector3 rotation, float scale)
        {
            if (!propKit) return null;
            var source = FindModule(propKit.transform, module);
            if (!source) return null;
            var instance = Instantiate(source.gameObject, transform, false); instance.name = "Salvaged " + module;
            instance.transform.localPosition = position; instance.transform.localRotation = Quaternion.Euler(rotation); instance.transform.localScale = Vector3.one * scale;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = RemapPropMaterial(materials[i]);
                renderer.sharedMaterials = materials; renderer.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (var hit in instance.GetComponentsInChildren<Collider>(true)) { hit.enabled = false; Destroy(hit); }
            return instance.transform;
        }

        static Transform FindModule(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root) { var found = FindModule(child, name); if (found) return found; }
            return null;
        }

        Material RemapPropMaterial(Material source)
        {
            if (!source) return wood;
            if (propMaterials.TryGetValue(source.name, out var existing)) return existing;
            string name = source.name, lower = name.ToLowerInvariant(), hex = "79634b";
            int split = name.LastIndexOf('_');
            if (split >= 0 && name.Length >= split + 7)
            {
                string candidate = name.Substring(split + 1, 6);
                if (ColorUtility.TryParseHtmlString("#" + candidate, out var parsed)) hex = candidate;
            }
            bool glow = lower.Contains("glow");
            var material = Mat("Salvage / " + name, glow ? "bc945a" : hex, lower.Contains("brass") || lower.Contains("rust") ? .25f : 0, .18f, glow);
            if (lower.Contains("wood"))
            {
                material.SetTexture("_BaseMap", wood.GetTexture("_BaseMap")); material.SetTextureScale("_BaseMap", new Vector2(1, 2));
            }
            propMaterials[name] = material; return material;
        }

        void Diamond(string name, Vector3 pos, float size, Material mat)
        {
            var d = Box(name, pos, new Vector3(size, size, .025f), mat); d.transform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        void Sconce(Vector3 p)
        {
            Box("Sconce backplate", p, new Vector3(.24f, .65f, .07f), brass);
            Shape("Sconce arm", PrimitiveType.Cylinder, p + new Vector3(0, -.13f, -.20f), new Vector3(.035f, .16f, .035f), brass).transform.localRotation = Quaternion.Euler(90, 0, 0);
            Shape("Lamp shade", PrimitiveType.Cylinder, p + new Vector3(0, .09f, -.29f), new Vector3(.48f, .16f, .48f), ivory);
            Shape("Lamp lower rim", PrimitiveType.Cylinder, p + new Vector3(0, -.08f, -.29f), new Vector3(.5f, .017f, .5f), brass);
            Shape("Lamp bulb", PrimitiveType.Sphere, p + new Vector3(0, -.10f, -.29f), Vector3.one * .12f, warm);
            var lightGo = new GameObject("Warm wall light", typeof(Light)); lightGo.transform.SetParent(transform, false); lightGo.transform.localPosition = p + new Vector3(0, -.1f, -.65f);
            var light = lightGo.GetComponent<Light>(); light.type = LightType.Point; light.color = new Color(1, .74f, .43f); light.range = 3.5f; light.intensity = .23f; light.shadows = LightShadows.None; practicals.Add(light); practicalLevels.Add(.23f);
        }

        void BuildTable()
        {
            Oval("Leather table rail", new Vector3(0, .805f, .2f), 2.31f, 1.41f, .10f, wood);
            Oval("Brass rail inlay", new Vector3(0, .821f, .2f), 2.26f, 1.36f, .014f, brass);
            Oval("Felt stitched edge", new Vector3(0, .807f, .2f), 2.12f, 1.22f, .009f, brass);
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI * 2 / 36;
                Shape("Rail tack", PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 2.31f, .838f, .2f + Mathf.Sin(a) * 1.41f), new Vector3(.027f, .012f, .027f), brass);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Chips(new Vector3(side * 1.37f, .82f, .59f), side < 0 ? redChip : tealChip, 6);
                Chips(new Vector3(side * 1.15f, .82f, .75f), side < 0 ? tealChip : redChip, 3);
                Shape("Drink coaster", PrimitiveType.Cylinder, new Vector3(side * 1.98f, .816f, .12f), new Vector3(.28f, .004f, .28f), ivory);
                Shape("Glass foot", PrimitiveType.Cylinder, new Vector3(side * 1.98f, .829f, .12f), new Vector3(.14f, .008f, .14f), brass);
                Shape("Glass stem", PrimitiveType.Cylinder, new Vector3(side * 1.98f, .91f, .12f), new Vector3(.025f, .08f, .025f), brass);
                Shape("Cocktail cup", PrimitiveType.Sphere, new Vector3(side * 1.98f, 1.02f, .12f), new Vector3(.18f, .13f, .18f), side < 0 ? tealChip : redChip);
                Shape("Cherry", PrimitiveType.Sphere, new Vector3(side * 1.95f, 1.08f, .12f), Vector3.one * .045f, redChip);
            }
            var patch = new GameObject("Badly repaired felt patch").transform; patch.SetParent(transform, false);
            patch.localPosition = new Vector3(1.80f, .809f, -.10f); patch.localRotation = Quaternion.Euler(0, 14, 0);
            Box("Old replacement felt", Vector3.zero, new Vector3(.21f, .002f, .30f), panel, patch);
            for (int i = 0; i < 5; i++)
                for (int side = -1; side <= 1; side += 2)
                    Box("Uneven hand stitching", new Vector3(side * .102f, .002f, -.12f + i * .06f), new Vector3(.032f, .002f, .008f), ivory, patch).transform.localRotation = Quaternion.Euler(0, -12 + i * 6, 0);
            Bell();
            BuildLuckyDice();
        }

        void BuildLuckyDice()
        {
            var tray = new GameObject("Lucky dice - click to tempt fate").transform; tray.SetParent(transform, false);
            tray.localPosition = new Vector3(.72f, .82f, -.48f);
            Shape("Old dice coaster", PrimitiveType.Cylinder, Vector3.zero, new Vector3(.43f, .004f, .31f), velvet, tray);
            var hit = tray.gameObject.AddComponent<BoxCollider>(); hit.center = Vector3.up * .07f; hit.size = new Vector3(.48f, .20f, .36f); diceHit = hit;
            Vector3[] normals = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            int[] values = { 1, 6, 2, 5, 3, 4 };
            for (int i = 0; i < 2; i++)
            {
                var die = new GameObject("Lucky die " + i).transform; die.SetParent(tray, false);
                diceHomes[i] = new Vector3(i == 0 ? -.09f : .09f, .063f, i == 0 ? -.025f : .03f);
                die.localPosition = diceHomes[i]; toyDice[i] = die;
                Box("Worn ivory die", Vector3.zero, Vector3.one * .112f, ivory, die);
                for (int f = 0; f < 6; f++)
                {
                    var face = new GameObject("Pips " + values[f]).transform; face.SetParent(die, false);
                    face.localPosition = normals[f] * .057f; face.localRotation = Quaternion.LookRotation(normals[f]);
                    for (int p = 0; p < 9; p++)
                    {
                        int x = p % 3 - 1, y = p / 3 - 1, n = values[f];
                        bool dot = (n % 2 == 1 && p == 4) || (n >= 2 && (p == 0 || p == 8)) ||
                            (n >= 4 && (p == 2 || p == 6)) || (n == 6 && (p == 3 || p == 5));
                        if (dot) Shape("Ink pip", PrimitiveType.Sphere, new Vector3(x * .032f, y * .032f, 0), new Vector3(.017f, .017f, .003f), ink, face);
                    }
                }
                die.localRotation = Quaternion.Euler(0, i == 0 ? 12 : -16, 0);
                diceFrom[i] = die.localRotation;
                diceTo[i] = die.localRotation;
            }
        }

        void Chips(Vector3 p, Material color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var c = p + new Vector3(Mathf.Sin(i * 1.7f) * .009f, i * .026f, 0);
                Shape("Casino chip", PrimitiveType.Cylinder, c, new Vector3(.17f, .011f, .17f), color);
                Shape("Chip ivory center", PrimitiveType.Cylinder, c + Vector3.up * .0115f, new Vector3(.105f, .001f, .105f), ivory);
                for (int s = 0; s < 4; s++)
                {
                    float a = s * Mathf.PI * .5f + i * .12f;
                    Box("Chip edge mark", c + new Vector3(Mathf.Cos(a) * .07f, .012f, Mathf.Sin(a) * .07f), new Vector3(.026f, .002f, .026f), ivory);
                }
            }
        }

        void Bell()
        {
            bell = new GameObject("Service bell - click for bad advice").transform; bell.SetParent(transform, false);
            bellHome = new Vector3(-1.17f, .825f, -.39f); bell.localPosition = bellHome;
            Shape("Bell foot", PrimitiveType.Cylinder, Vector3.zero, new Vector3(.34f, .015f, .34f), ink, bell);
            Shape("Brass bell", PrimitiveType.Sphere, new Vector3(0, .055f, 0), new Vector3(.29f, .15f, .29f), brass, bell);
            Shape("Bell button", PrimitiveType.Cylinder, new Vector3(0, .14f, 0), new Vector3(.055f, .018f, .055f), warm, bell);
            bellHit = bell.gameObject.AddComponent<SphereCollider>(); ((SphereCollider)bellHit).radius = .19f; ((SphereCollider)bellHit).center = new Vector3(0, .07f, 0);
        }

        void BuildDetails()
        {
            var rng = new System.Random(1042);
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector3((float)rng.NextDouble() * 7 - 3.5f, 1.6f + (float)rng.NextDouble() * 1.8f, 2.6f + (float)rng.NextDouble() * 1.1f);
                var mote = Shape("Warm dust mote", PrimitiveType.Sphere, p, Vector3.one * (.008f + (float)rng.NextDouble() * .009f), warm).transform;
                dust.Add(mote); dustHomes.Add(p);
            }
        }

        void Update()
        {
            float t = Time.unscaledTime;
            float ease = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 2.1f);
            danger = Mathf.Lerp(danger, dangerTarget, ease);
            breath = Mathf.Lerp(breath, holdingBreath ? 1 : 0, ease);
            if (roomLight) roomLight.intensity = .65f * (1 - danger * .15f - breath * .18f);
            UpdateStorm(t);
            for (int i = 0; i < dust.Count; i++)
                dust[i].localPosition = dustHomes[i] + new Vector3(Mathf.Sin(t * .17f + i * 1.7f) * .09f, Mathf.Sin(t * .24f + i * .8f) * .08f, 0);
            for (int i = 0; i < practicals.Count; i++)
            {
                practicals[i].intensity = practicalLevels[i] * (1 - breath * .10f) + Mathf.Sin(t * .8f + i) * .012f;
                practicals[i].color = Color.Lerp(new Color(1, .82f, .58f), new Color(1, .70f, .42f), danger * .65f);
            }
            for (int i = 0; i < pendants.Count; i++) pendants[i].localRotation = pendantRotations[i] * Quaternion.Euler(Mathf.Sin(t * .31f) * .35f, 0, Mathf.Sin(t * .43f) * .65f);
            if (jukeboxGlow)
            {
                if (!adaptiveMusic) adaptiveMusic = FindAnyObjectByType<AdaptiveMusic>();
                float on = adaptiveMusic && !adaptiveMusic.JukeboxEnabled ? .32f : 1;
                var color = jukeboxGlowColor * (.96f + Mathf.Sin(t * .72f) * .025f) * on; color.a = 1;
                jukeboxGlow.color = color; if (jukeboxGlow.HasProperty("_BaseColor")) jukeboxGlow.SetColor("_BaseColor", color);
            }
            jukeboxBump = Mathf.MoveTowards(jukeboxBump, 0, Time.unscaledDeltaTime * 1.6f);
            if (jukebox) jukebox.localRotation = jukeboxHome * Quaternion.Euler(0, 0, Mathf.Sin(jukeboxBump * 19) * jukeboxBump * 1.6f);
            if (jukeboxLight) jukeboxLight.intensity = .40f * (1 - breath * .45f) * (adaptiveMusic && !adaptiveMusic.JukeboxEnabled ? .20f : 1) + jukeboxBump * .22f;
            UpdateLuckyDice(t);
            bool over = false;
            string hoverText = null;
            Vector3 hoverPoint = Vector3.zero;
            var mouse = Mouse.current; var cam = Camera.main;
            if (toysAllowed && mouse != null && cam && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                // Set dressing has coarse primitive colliders. Pick the interactive prop's own shape.
                over = bellHit && bellHit.Raycast(ray, out var hit, 30);
                if (jukeboxHit && jukeboxHit.Raycast(ray, out hit, 30))
                { hoverText = adaptiveMusic && !adaptiveMusic.JukeboxEnabled ? "Click · wake the jukebox" : "Click · pause the jukebox"; hoverPoint = jukeboxHit.bounds.center; }
                else if (diceHit && diceHit.Raycast(ray, out hit, 30))
                { hoverText = "Click · roll the lucky dice"; hoverPoint = diceHit.bounds.center; }
                else if (over) { hoverText = "Click · ask the House"; hoverPoint = bellHit.bounds.center; }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (!TryToggleJukebox(ray) && !TryRollDice(ray) && over) TryRingBell(ray);
                }
            }
            UpdateToyHint(hoverText, hoverPoint, t);
            hover = Mathf.MoveTowards(hover, over ? 1 : 0, Time.unscaledDeltaTime * 5);
            bellSpring = Mathf.MoveTowards(bellSpring, 0, Time.unscaledDeltaTime * 1.8f);
            if (bell)
            {
                bell.localPosition = bellHome + Vector3.up * hover * .018f;
                bell.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(bellSpring * 32) * bellSpring * 12);
                bell.localScale = Vector3.one * (1 + hover * .06f);
            }
        }

        /// <summary>One slow outside pulse; useful for checking the atmosphere without waiting for the next storm.</summary>
        public void PreviewDistantStorm()
        {
            float now = Time.unscaledTime;
            flashStart = now; thunderAt = now + 2.4f + (float)stormRandom.NextDouble() * .9f;
            nextStorm = now + 45 + (float)stormRandom.NextDouble() * 35;
        }

        void UpdateStorm(float now)
        {
            if (now >= nextStorm && !holdingBreath) PreviewDistantStorm();
            float age = now - flashStart;
            float pulse = age >= 0 && age < 1.35f ? Mathf.Sin(age / 1.35f * Mathf.PI) : 0;
            pulse *= pulse;
            if (windowLight) windowLight.intensity = WindowIdleIntensity + pulse * WindowFlashIntensity;
            if (moon)
            {
                var color = Color.Lerp(windowColor, new Color(.64f, .74f, .86f), pulse * .42f);
                moon.color = color; if (moon.HasProperty("_BaseColor")) moon.SetColor("_BaseColor", color);
            }
            if (thunderAt > 0 && now >= thunderAt)
            {
                thunderAt = -1;
                // A previously scheduled roll yields to a punishment moment instead of masking its quiet beat.
                if (!holdingBreath)
                {
                    if (!stormSfx) stormSfx = FindAnyObjectByType<Sfx>();
                    if (stormSfx) stormSfx.DistantThunder(.85f + (float)stormRandom.NextDouble() * .15f);
                }
            }
        }

        public bool TryRingBell(Ray ray)
        {
            if (!toysAllowed || !bellHit || !bellHit.Raycast(ray, out var hit, 30)) return false;
            if (Time.unscaledTime < bellReadyAt) return true;
            bellReadyAt = Time.unscaledTime + .8f;
            bellSpring = 1;
            ShowToyHint(adviceLines[advice++ % adviceLines.Length], bellHit.bounds.center);
            var sfx = FindAnyObjectByType<Sfx>(); if (sfx) sfx.Bell();
            return true;
        }

        public bool TryToggleJukebox(Ray ray)
        {
            if (!toysAllowed || !jukeboxHit || !jukeboxHit.Raycast(ray, out var hit, 30)) return false;
            var music = FindAnyObjectByType<AdaptiveMusic>();
            if (!music) return false;
            music.SetJukeboxEnabled(!music.JukeboxEnabled); jukeboxBump = 1;
            ShowToyHint(music.JukeboxEnabled ? "The jukebox: one more bad decision." : "The jukebox takes a smoke break.", jukeboxHit.bounds.center);
            var sound = FindAnyObjectByType<Sfx>(); if (sound) sound.Tap();
            return true;
        }

        public bool TryRollDice(Ray ray)
        {
            if (!toysAllowed || !diceHit || !diceHit.Raycast(ray, out var hit, 30)) return false;
            if (Time.unscaledTime - toyStarted < .85f) return true;
            toyStarted = Time.unscaledTime;
            for (int i = 0; i < 2; i++)
            {
                diceFrom[i] = toyDice[i].localRotation;
                diceTo[i] = Quaternion.Euler(toyRandom.Next(4) * 90, toyRandom.Next(4) * 90 + (i == 0 ? 12 : -16), toyRandom.Next(4) * 90);
            }
            string[] lines = { "Lucky dice. Unlucky owner.", "The House: purely decorative luck.", "Still better odds than the roof.", "These dice have seen things." };
            ShowToyHint(lines[diceRolls++ % lines.Length], diceHit.bounds.center);
            var sound = FindAnyObjectByType<Sfx>(); if (sound) sound.Tap();
            return true;
        }

        void UpdateLuckyDice(float now)
        {
            float age = now - toyStarted;
            for (int i = 0; i < toyDice.Length; i++)
            {
                if (!toyDice[i]) continue;
                float a = Mathf.Clamp01((age - i * .045f) / .78f);
                float hop = Mathf.Sin(a * Mathf.PI) * .15f + Mathf.Abs(Mathf.Sin(a * Mathf.PI * 3)) * (1 - a) * .025f;
                toyDice[i].localPosition = diceHomes[i] + Vector3.up * hop;
                toyDice[i].localRotation = Quaternion.Slerp(diceFrom[i], diceTo[i], Mathf.SmoothStep(0, 1, a)) * Quaternion.Euler((1 - a) * 360, (1 - a) * 180, 0);
            }
        }

        void ShowToyHint(string text, Vector3 point)
        {
            hintMessage = text; hintPoint = point; hintUntil = Time.unscaledTime + 2.1f;
            UpdateToyHint(null, point, Time.unscaledTime);
        }

        TextBacking toyHintPill;

        void UpdateToyHint(string hoverText, Vector3 hoverPoint, float now)
        {
            bool response = now < hintUntil;
            string text = toysAllowed ? response ? hintMessage : hoverText : null;
            if (text != null && !toyHint)
            {
                var ui = GameObject.Find("UI");
                if (!ui || !ui.TryGetComponent<Canvas>(out hintCanvas)) return;
                hintCanvasRoot = (RectTransform)ui.transform;
                toyHint = Ui.Label(hintCanvasRoot, "Room interaction hint", "", 20, PlaceholderArt.Bone,
                    TextAnchor.MiddleCenter, FontStyle.Normal, true);
                toyHint.supportRichText = false;
                toyHint.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, new Vector2(380, 52));
                toyHintGroup = toyHint.gameObject.AddComponent<CanvasGroup>();
                toyHintGroup.blocksRaycasts = toyHintGroup.interactable = false; toyHintGroup.alpha = 0;
                toyHintPill = TextBacking.Attach(toyHint, TextBacking.Dark, 14, 6); // No bare text over the barn; fades with the hint.
            }
            if (!toyHint || !toyHintGroup) return;
            if (text != null && toyHint.text != text) toyHint.text = text;
            var cam = Camera.main;
            var point = cam ? cam.WorldToScreenPoint(response ? hintPoint : hoverPoint) : Vector3.zero;
            bool show = text != null && cam && point.z > 0;
            toyHintGroup.alpha = Mathf.MoveTowards(toyHintGroup.alpha, show ? 1 : 0, Time.unscaledDeltaTime * 8);
            if (!show) return;
            var uiCamera = hintCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : hintCanvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hintCanvasRoot, point, uiCamera, out var local))
            {
                var bounds = hintCanvasRoot.rect;
                local.x = Mathf.Clamp(local.x, bounds.xMin + 200, bounds.xMax - 200);
                local.y = Mathf.Clamp(local.y + 28, bounds.yMin + 18, bounds.yMax - 68);
                toyHint.rectTransform.anchoredPosition = local;
            }
        }

        void OnDisable() { if (toyHintGroup) toyHintGroup.alpha = 0; }

        void OnDestroy()
        {
            if (toyHint) Destroy(toyHint.gameObject);
            if (toyHintPill) Destroy(toyHintPill.gameObject);
            RenderSettings.ambientMode = oldAmbientMode; RenderSettings.ambientLight = oldAmbient;
            foreach (var state in oldLights) if (state.Light) { state.Light.color = state.Color; state.Light.intensity = state.Intensity; state.Light.enabled = state.Enabled; }
            foreach (var pair in originalMaterials) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            foreach (var go in hidden) if (go) go.SetActive(true);
            foreach (var asset in owned) if (asset) Destroy(asset);
        }
    }
}
