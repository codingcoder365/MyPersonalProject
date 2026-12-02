using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The same public pull, acted with bad homemade liquor. The spin never reads a hidden outcome.
    /// Owns original lathed ceramic geometry and comic effects; never touches game rules or random state.
    /// </summary>
    public sealed class MoonshineView : MonoBehaviour
    {
        readonly List<Object> owned = new List<Object>();
        readonly List<Transform> clouds = new List<Transform>();
        readonly List<SpriteRenderer> cloudInk = new List<SpriteRenderer>(), cloudFill = new List<SpriteRenderer>();
        Transform jug, cork, skull, actorVisual;
        SpriteRenderer skullSprite, actorSprite;
        CharacterView victim;
        Camera cameraRef;
        Vector3 home, startPosition, resultPosition, effectOrigin;
        Quaternion homeRotation, startRotation, resultRotation;
        Color untinted;
        Vector3 unshiftedPosition;
        Quaternion unshiftedRotation;
        bool appliedActorPose, poisoned;
        int sceneId = -1, phase;
        PullStage stage;
        float phaseAt;
        const float LipHeight = .455f;

        /// <summary>
        /// Liar's Deck "spike and shuffle" (ShotTrays): the loser drinks one of their tray's shots, so the jug stays home.
        /// Clouds, skull and reactions still play on the public result. (Claude, declared in AGENT_COORDINATION.md.)
        /// </summary>
        public bool DrinkFromGlass { get; set; }
        public Vector3 ReactionOrigin => effectOrigin;
        public bool IsDrinking => phase == 1;
        /// <summary>The same visible tip/glug phase used by Update, not a predicted result.</summary>
        public bool AtMouth => phase == 1 && !DrinkFromGlass && Time.unscaledTime - phaseAt >= .78f;
        public bool PoisonVisible => phase == 2 && poisoned && Time.unscaledTime - phaseAt >= .18f;

        public static MoonshineView Create(Vector3 homePosition)
        {
            var go = new GameObject("Moonshine Roulette");
            var view = go.AddComponent<MoonshineView>();
            view.home = homePosition;
            view.homeRotation = Quaternion.Euler(0, -12, -3);
            view.Build();
            view.jug.SetPositionAndRotation(homePosition, view.homeRotation);
            view.GoHome();
            return view;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf == visible) return;
            GoHome();
            gameObject.SetActive(visible);
        }

        public void GoHome()
        {
            RestoreActor();
            phase = 0;
            sceneId = -1;
            victim = null;
            actorVisual = null;
            actorSprite = null;
            poisoned = false;
            ClearEffects();
        }

        /// <summary>Call after the cast receives its normal public view; repeated snapshots are idempotent.</summary>
        public void Apply(GameView view, CharacterView[] cast)
        {
            var scene = view?.Scene;
            if (scene == null || scene.Kind != SceneKind.Pull || cast == null || scene.Pid < 0 || scene.Pid >= cast.Length || !cast[scene.Pid])
            {
                if (phase != 0) GoHome();
                return;
            }
            if (scene.Id == sceneId && scene.Stage == stage) return;
            RestoreActor();
            victim = cast[scene.Pid];
            actorVisual = victim.transform.Find("Sprite");
            actorSprite = actorVisual ? actorVisual.GetComponent<SpriteRenderer>() : null;
            sceneId = scene.Id;
            stage = scene.Stage;
            phaseAt = Time.unscaledTime;
            ClearEffects();
            if (scene.Stage == PullStage.Spin)
            {
                // Deliberately ignore Dead, Jam and Line here, even if a malformed caller supplies them.
                phase = 1;
                poisoned = false;
                startPosition = jug.position;
                startRotation = jug.rotation;
            }
            else if (scene.Stage == PullStage.Result)
            {
                phase = 2;
                poisoned = scene.Dead; // Public only once the result stage has arrived.
                resultPosition = jug.position;
                resultRotation = jug.rotation;
                effectOrigin = victim.Chest + ToCamera(victim.Chest) * .22f;
                victim.React(poisoned ? CharacterReaction.Shock : CharacterReaction.Relief, 2.1f);
            }
            else GoHome();
        }

        void Update()
        {
            if (!jug) return;
            if (!cameraRef) cameraRef = Camera.main;
            float age = Time.unscaledTime - phaseAt;
            float ease = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8);
            if (phase == 1 && victim && DrinkFromGlass)
            {
                jug.SetPositionAndRotation(Vector3.Lerp(jug.position, home, ease), Quaternion.Slerp(jug.rotation, homeRotation, ease));
                ResetCork(1);
            }
            else if (phase == 1 && victim)
            {
                Vector3 mouth = victim.Head - Vector3.up * .17f + ToCamera(victim.Head) * .20f;
                Quaternion facing = Quaternion.LookRotation(-ToCamera(victim.Head), Vector3.up);
                float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .46f));
                float tip = Mathf.SmoothStep(0, 1, Mathf.Clamp01((age - .34f) / .48f));
                float glug = age > .78f && age < 1.48f ? Mathf.Sin((age - .78f) * 22) * 1.5f : 0;
                Quaternion drinking = facing * Quaternion.Euler(0, 0, 66 * tip + glug);
                Vector3 target = mouth - drinking * Vector3.up * LipHeight;
                jug.SetPositionAndRotation(Vector3.Lerp(startPosition, target, lift), Quaternion.Slerp(startRotation, drinking, lift));
                float pop = Mathf.Clamp01(age / .20f);
                cork.localPosition = new Vector3(.075f * pop, .474f + Mathf.Sin(pop * Mathf.PI) * .10f + pop * .025f, -.025f * pop);
                cork.localRotation = Quaternion.Euler(0, 0, -28 * pop);
                cork.localScale = Vector3.one * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((age - .28f) / .18f)));
            }
            else if (phase == 2)
            {
                float lower = Mathf.SmoothStep(0, 1, Mathf.Clamp01((age - .10f) / .70f));
                jug.SetPositionAndRotation(Vector3.Lerp(resultPosition, home, lower), Quaternion.Slerp(resultRotation, homeRotation, lower));
                ResetCork(lower);
                UpdateEffects(age);
            }
            else
            {
                jug.SetPositionAndRotation(Vector3.Lerp(jug.position, home, ease), Quaternion.Slerp(jug.rotation, homeRotation, ease));
                ResetCork(1);
            }
        }

        void LateUpdate()
        {
            if (!actorVisual || !actorSprite || phase != 2) return;
            // CharacterView computes its ghost/fold tint and pose in Update; add this short gag afterwards.
            float age = Time.unscaledTime - phaseAt;
            float envelope = Mathf.Sin(Mathf.Clamp01((age - .08f) / 1.7f) * Mathf.PI);
            untinted = actorSprite.color;
            unshiftedPosition = actorVisual.localPosition;
            unshiftedRotation = actorVisual.localRotation;
            appliedActorPose = true;
            if (poisoned)
            {
                Color green = new Color(.49f, .83f, .30f, untinted.a);
                actorSprite.color = Color.Lerp(untinted, green, envelope * .78f);
                actorVisual.localRotation = unshiftedRotation * Quaternion.Euler(0, 0, Mathf.Sin(age * 14) * envelope * 2.2f);
            }
            else
            {
                float cough = age > .10f && age < .85f ? Mathf.Sin((age - .1f) * 24) * (1 - age / .85f) : 0;
                actorVisual.localPosition = unshiftedPosition + Vector3.up * cough * .018f;
                actorVisual.localRotation = unshiftedRotation * Quaternion.Euler(0, 0, cough * 1.6f);
            }
        }

        Vector3 ToCamera(Vector3 position)
        {
            if (!cameraRef) cameraRef = Camera.main;
            Vector3 direction = cameraRef ? cameraRef.transform.position - position : Vector3.back;
            direction.y = 0;
            return direction.sqrMagnitude > .001f ? direction.normalized : Vector3.back;
        }

        void ResetCork(float amount)
        {
            cork.localPosition = new Vector3(0, .474f, 0);
            cork.localRotation = Quaternion.identity;
            cork.localScale = Vector3.one * amount;
        }

        void RestoreActor()
        {
            if (!appliedActorPose) return;
            if (actorSprite) actorSprite.color = untinted;
            if (actorVisual) { actorVisual.localPosition = unshiftedPosition; actorVisual.localRotation = unshiftedRotation; }
            appliedActorPose = false;
        }

        void ClearEffects()
        {
            foreach (var cloud in clouds) if (cloud) cloud.gameObject.SetActive(false);
            if (skull) skull.gameObject.SetActive(false);
        }

        void UpdateEffects(float age)
        {
            Vector3 right = cameraRef ? cameraRef.transform.right : Vector3.right;
            Quaternion billboard = cameraRef ? cameraRef.transform.rotation : Quaternion.identity;
            for (int i = 0; i < clouds.Count; i++)
            {
                float life = (age - .18f - i * .055f) / (poisoned ? 1.55f : .75f);
                bool active = life > 0 && life < 1 && (poisoned || i < 2);
                clouds[i].gameObject.SetActive(active);
                if (!active) continue;
                float side = i % 2 == 0 ? -1 : 1;
                Vector3 origin = poisoned ? effectOrigin : victim ? victim.Head + ToCamera(victim.Head) * .25f - Vector3.up * .14f : effectOrigin;
                float size = (poisoned ? .18f + i * .014f : .08f) * (1 + life * 1.8f);
                clouds[i].SetPositionAndRotation(origin + right * side * (.025f + life * (.17f + i * .016f)) + Vector3.up * (life * .55f + (i % 3) * .055f), billboard);
                clouds[i].localScale = Vector3.one * size;
                float alpha = Mathf.Sin(life * Mathf.PI) * (poisoned ? .82f : .35f);
                cloudInk[i].color = new Color(.16f, .23f, .12f, alpha * .8f);
                cloudFill[i].color = poisoned ? new Color(.55f + (i % 3) * .05f, .73f + (i % 2) * .08f, .31f, alpha)
                    : new Color(.81f, .85f, .72f, alpha);
            }
            float skullLife = (age - .32f) / 1.55f;
            bool showSkull = poisoned && skullLife > 0 && skullLife < 1;
            skull.gameObject.SetActive(showSkull);
            if (showSkull)
            {
                skull.SetPositionAndRotation(effectOrigin + Vector3.up * (.22f + skullLife * .55f) + ToCamera(effectOrigin) * .04f, billboard);
                skull.localScale = Vector3.one * (.28f + Mathf.Sin(skullLife * Mathf.PI) * .10f);
                skull.localRotation *= Quaternion.Euler(0, 0, Mathf.Sin(skullLife * 8) * 8);
                skullSprite.color = new Color(1, 1, 1, Mathf.Sin(skullLife * Mathf.PI));
            }
        }

        void Build()
        {
            jug = new GameObject("Crooked XXX ceramic jug").transform;
            jug.SetParent(transform, false);
            var cream = Material("Worn salt-glaze ceramic", "cbbb8d", .20f);
            var brown = Material("Oxide shoulder glaze", "634b34", .25f);
            var ink = Material("Ink and old cork marks", "26352e", .05f);
            var corkMaterial = Material("Dry cork", "917247", .02f);
            var paper = Material("Crooked paper label", "e3d5ae", .04f);
            Lathe("Wheel-thrown jug belly", new[] { new Vector2(0,0), new Vector2(.112f,0), new Vector2(.139f,.015f), new Vector2(.155f,.045f), new Vector2(.163f,.10f), new Vector2(.168f,.225f), new Vector2(.158f,.285f), new Vector2(.143f,.315f), new Vector2(.109f,.35f), new Vector2(.067f,.375f), new Vector2(0,.375f) }, cream, jug);
            Lathe("Brown glazed shoulders and neck", new[] { new Vector2(0,.31f),new Vector2(.146f,.31f),new Vector2(.139f,.33f),new Vector2(.101f,.36f),new Vector2(.062f,.385f),new Vector2(.052f,.412f),new Vector2(.052f,.443f),new Vector2(.063f,.449f),new Vector2(.063f,.463f),new Vector2(.041f,.466f),new Vector2(.037f,.452f),new Vector2(.038f,.419f),new Vector2(0,.419f) }, brown, jug);
            Lathe("Unglazed foot ring", new[] { new Vector2(.102f,.004f),new Vector2(.128f,.007f),new Vector2(.136f,.018f),new Vector2(.133f,.027f),new Vector2(.119f,.03f) }, brown, jug);
            Handle(brown);
            cork = new GameObject("Popped cork").transform; cork.SetParent(jug, false);
            Lathe("Natural cork stopper", new[] { new Vector2(0,-.023f),new Vector2(.034f,-.023f),new Vector2(.039f,.015f),new Vector2(.043f,.019f),new Vector2(.043f,.035f),new Vector2(.035f,.040f),new Vector2(0,.040f) }, corkMaterial, cork, 20);
            var label = Quad("Hand pasted bottle label", new Vector3(0,.202f,-.167f), new Vector2(.217f,.171f), paper, jug);
            label.localRotation = Quaternion.Euler(0, 0, -6);
            Text("XXX", new Vector3(0,.209f,-.171f), .045f, ink.color, jug, -6);
            Text("HOUSE RESERVE", new Vector3(0,.161f,-.172f), .0105f, ink.color, jug, -6);
            Text("REGRETS GUARANTEED", new Vector3(0,.132f,-.172f), .008f, ink.color, jug, -6);
            // Individually uneven glaze drips, modelled as small surface strokes.
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.17f + .3f;
                var drip = GameObject.CreatePrimitive(PrimitiveType.Sphere); drip.name = "Uneven shoulder glaze";
                drip.transform.SetParent(jug, false); drip.transform.localPosition = new Vector3(Mathf.Sin(a)*.145f,.307f,Mathf.Cos(a)*.145f);
                drip.transform.localScale = new Vector3(.025f,.041f+(i%3)*.008f,.018f); drip.GetComponent<Renderer>().sharedMaterial=brown;
                var collider=drip.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            }
            var puffSprite = PuffSprite();
            for (int i = 0; i < 7; i++)
            {
                var cloud = new GameObject("Comic moonshine puff " + i).transform; cloud.SetParent(transform, false);
                var outline = new GameObject("Ink silhouette").AddComponent<SpriteRenderer>(); outline.transform.SetParent(cloud,false); outline.sprite=puffSprite;outline.sortingOrder=6;
                outline.transform.localScale=Vector3.one*1.10f;
                var fill = new GameObject("Green puff").AddComponent<SpriteRenderer>();fill.transform.SetParent(cloud,false);fill.sprite=puffSprite;fill.sortingOrder=7;
                clouds.Add(cloud);cloudInk.Add(outline);cloudFill.Add(fill);
            }
            skull = new GameObject("Public result - little departing skull").transform;skull.SetParent(transform,false);
            skullSprite=skull.gameObject.AddComponent<SpriteRenderer>();skullSprite.sprite=SkullSprite();skullSprite.sortingOrder=9;
            ClearEffects();
        }

        Material Material(string name, string hex, float smoothness)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material=new Material(shader){name="Moonshine / "+name,color=PlaceholderArt.Hex(hex)};
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",material.color);
            if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",smoothness);
            owned.Add(material);return material;
        }

        void Lathe(string name, Vector2[] profile, Material material, Transform parent, int sides=64)
        {
            var vertices=new Vector3[profile.Length*(sides+1)];var uv=new Vector2[vertices.Length];var triangles=new List<int>();
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=sides;i++)
            {
                float a=i*Mathf.PI*2/sides;int n=j*(sides+1)+i;
                vertices[n]=new Vector3(Mathf.Cos(a)*profile[j].x,profile[j].y,Mathf.Sin(a)*profile[j].x);
                uv[n]=new Vector2(i/(float)sides,profile[j].y*2);
                if(j==profile.Length-1||i==sides)continue;
                int next=n+sides+1;
                triangles.AddRange(new[]{n,next,n+1,n+1,next,next+1});
            }
            var model = MeshObject(name,vertices,triangles.ToArray(),uv,material,parent);
            SmoothRingSeams(model.GetComponent<MeshFilter>().sharedMesh, sides);
        }

        void Handle(Material material)
        {
            const int steps=40,sides=16;
            var vertices=new Vector3[(steps+1)*(sides+1)];var triangles=new List<int>();
            for(int i=0;i<=steps;i++)
            {
                float a=Mathf.Lerp(-Mathf.PI*.52f,Mathf.PI*.52f,i/(float)steps);
                Vector3 center=new Vector3(.113f+Mathf.Cos(a)*.112f,.295f+Mathf.Sin(a)*.089f,0);
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                for(int j=0;j<=sides;j++)
                {
                    float b=j*Mathf.PI*2/sides;int n=i*(sides+1)+j;
                    vertices[n]=center+(radial*Mathf.Cos(b)+Vector3.forward*Mathf.Sin(b))*.024f;
                    if(i==steps||j==sides)continue;int next=n+sides+1;
                    triangles.AddRange(new[]{n,next,n+1,n+1,next,next+1});
                }
            }
            var model = MeshObject("Hand-pulled ceramic loop handle",vertices,triangles.ToArray(),null,material,jug);
            SmoothRingSeams(model.GetComponent<MeshFilter>().sharedMesh, sides);
        }

        // The duplicated UV seam has coincident vertices, so RecalculateNormals alone leaves a
        // lighting crease. Average just these pairs; preserve the modeled profile and materials.
        static void SmoothRingSeams(Mesh mesh, int sides)
        {
            var normals = mesh.normals;
            for (int first = 0; first + sides < normals.Length; first += sides + 1)
            {
                var smooth = (normals[first] + normals[first + sides]).normalized;
                normals[first] = normals[first + sides] = smooth;
            }
            mesh.normals = normals;
        }

        Transform Quad(string name,Vector3 position,Vector2 size,Material material,Transform parent)
        {
            var go=MeshObject(name,new[]{new Vector3(-size.x/2,-size.y/2,0),new Vector3(size.x/2,-size.y/2,0),new Vector3(size.x/2,size.y/2,0),new Vector3(-size.x/2,size.y/2,0)},new[]{0,2,1,0,3,2},new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up},material,parent);
            go.transform.localPosition=position;return go.transform;
        }

        GameObject MeshObject(string name,Vector3[] vertices,int[] triangles,Vector2[] uv,Material material,Transform parent)
        {
            var mesh=new Mesh{name=name,vertices=vertices,triangles=triangles};if(uv!=null)mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateBounds();owned.Add(mesh);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.On;return go;
        }

        void Text(string words,Vector3 position,float size,Color color,Transform parent,float lean)
        {
            var go=new GameObject("Label - "+words,typeof(RectTransform),typeof(Canvas));go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.localPosition=position;rect.localRotation=Quaternion.Euler(0,0,lean);
            rect.localScale=Vector3.one*(size/64f);rect.sizeDelta=new Vector2(words.Length*64,100);
            go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var text=Ui.Label(rect,"Bottle print",words,64,color,TextAnchor.MiddleCenter,FontStyle.Bold);text.rectTransform.Fill();
        }

        Sprite PuffSprite()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(size * .5f - .5f - distance) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            // The previous 64px/100PPU circle was .64 world units; retain its exact framing.
            return EffectSprite("Moonshine puff - smooth contour", pixels, size, size / .64f);
        }

        Sprite SkullSprite()
        {
            const int size = 256, samples = 2;
            var pixels = new Color32[size * size];
            Color32 bone = PlaceholderArt.Hex("e6e3bb"), ink = PlaceholderArt.Hex("293e24");
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                int r = 0, g = 0, b = 0, covered = 0;
                for (int sy = 0; sy < samples; sy++) for (int sx = 0; sx < samples; sx++)
                {
                    // Sample the original 128-unit drawing, preserving its proportions and expression.
                    float px = (x + (sx + .5f) / samples) * 128f / size;
                    float py = (y + (sy + .5f) / samples) * 128f / size;
                    var sample = SkullSample(px, py, bone, ink);
                    if (sample.a == 0) continue;
                    r += sample.r; g += sample.g; b += sample.b; covered++;
                }
                pixels[y * size + x] = covered == 0 ? new Color32(0, 0, 0, 0) :
                    new Color32((byte)(r / covered), (byte)(g / covered), (byte)(b / covered),
                        (byte)Mathf.RoundToInt(255f * covered / (samples * samples)));
            }
            return EffectSprite("Original comic moonshine skull - antialiased", pixels, size, size);
        }

        static Color32 SkullSample(float x, float y, Color32 bone, Color32 ink)
        {
            float head = new Vector2(x - 64, y - 77).magnitude - 31;
            float jaw = Mathf.Max(Mathf.Abs(x - 64) - 22, Mathf.Abs(y - 46) - 16);
            float shape = Mathf.Min(head, jaw);
            if (shape >= 3) return new Color32(0, 0, 0, 0);
            bool eye = new Vector2(x - 52, y - 78).sqrMagnitude < 55 || new Vector2(x - 77, y - 78).sqrMagnitude < 55;
            bool nose = y > 56 && y < 67 && Mathf.Abs(x - 64) < (67 - y) * .45f;
            bool teeth = y < 46 && y > 32 && (Mathf.Abs(x - 57) < 1.5f || Mathf.Abs(x - 64) < 1.5f || Mathf.Abs(x - 71) < 1.5f);
            return shape >= 0 || eye || nose || teeth ? ink : bone;
        }

        Sprite EffectSprite(string name, Color32[] pixels, int size, float pixelsPerUnit)
        {
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(false,true);owned.Add(texture);
            var sprite=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),pixelsPerUnit);owned.Add(sprite);return sprite;
        }

        void OnDisable(){RestoreActor();ClearEffects();}
        void OnDestroy(){RestoreActor();foreach(var asset in owned)if(asset)Destroy(asset);}
    }
}
