using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace XRE.GroupProject
{
    // Paints a worker avatar with the heat of its body regions, like a weight map
    [DisallowMultipleComponent]
    public sealed class AvatarHeatmap : MonoBehaviour
    {
        public enum Look { Off, Full, Quiet, Ghost }
        public enum Role { Figure, Overlay, Ghost }

        public const float QuietAmount = 0.45f, QuietFloor = 0.45f, FadeSeconds = 0.3f;
        public const int FigureStencil = 8;

        SkeletonView view;
        Role role;
        bool reflect, prepared, bakedAll;
        Animator animator;
        Renderer[] renderers = new Renderer[0];
        Material[][] originals, heatSets, ghostSets;
        HeatRegion[] rigidRegion;
        bool[] baked;
        readonly List<Material> owned = new List<Material>();
        readonly float[] slots = new float[HeatRegions.Slots];
        readonly Vector4[] packed = new Vector4[HeatRegions.Vectors];
        MaterialPropertyBlock tint;
        float amount;
        Look shown = Look.Off;

        static readonly Dictionary<Material, Material> originalOf = new Dictionary<Material, Material>();
        static readonly Dictionary<string, (Texture tex, float cutoff, float cull)> partLook = new Dictionary<string, (Texture, float, float)>();

        static readonly int[] HeatIds = new int[HeatRegions.Vectors];
        static readonly int AmountId = Shader.PropertyToID("_HeatAmount"), FloorId = Shader.PropertyToID("_HeatFloor"),
            UniformId = Shader.PropertyToID("_HeatUniform"), BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"),
            StencilId = Shader.PropertyToID("_HeatStencil");

        static AvatarHeatmap()
        {
            for (int i = 0; i < HeatIds.Length; i++) HeatIds[i] = Shader.PropertyToID("_Heat" + i);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLookups()
        {
            originalOf.Clear();
            partLook.Clear();
        }

        // A look forced from outside
        public Look? Override { get; set; }
        public Look Shown => shown;
        public float Amount => amount;
        public bool Prepared => prepared;
        public bool Baked => bakedAll;
        public bool UsesShader => HeatShaders.Heat != null;
        public SkeletonView View => view;
        public Role FigureRole => role;
        // The mirror figure
        public bool MarksForGuide => role == Role.Figure && reflect;
        // Heat of a region of this avatar, as sent to the shader
        public float RegionHeat(HeatRegion region) => slots[(int)region];

        public static AvatarHeatmap Attach(GameObject avatar, SkeletonView view, bool reflect, Role role)
        {
            if (avatar == null) return null;
            var heat = avatar.GetComponent<AvatarHeatmap>();
            if (heat == null) heat = avatar.AddComponent<AvatarHeatmap>();
            heat.Bind(view, reflect, role);
            return heat;
        }

        public void Bind(SkeletonView source, bool mirrorImage, Role figureRole)
        {
            view = source;
            reflect = mirrorImage;
            role = figureRole;
            Prepare();
        }

        void Prepare()
        {
            if (prepared) return;
            prepared = true;
            animator = GetComponent<Animator>();
            var human = HeatBake.HumanMap.For(animator);
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is SkinnedMeshRenderer || r is MeshRenderer) list.Add(r);
            renderers = list.ToArray();
            originals = new Material[renderers.Length][];
            heatSets = new Material[renderers.Length][];
            ghostSets = new Material[renderers.Length][];
            rigidRegion = new HeatRegion[renderers.Length];
            baked = new bool[renderers.Length];
            bakedAll = renderers.Length > 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                var mats = r.sharedMaterials;
                for (int j = 0; j < mats.Length; j++)
                    if (mats[j] != null && originalOf.TryGetValue(mats[j], out var o) && o != null) mats[j] = o;
                originals[i] = mats;
                Remember(r.name, mats);
                if (r is SkinnedMeshRenderer smr)
                {
                    var mesh = HeatBake.For(smr, human);
                    if (mesh != null)
                    {
                        smr.sharedMesh = mesh;
                        baked[i] = true;
                    }
                }
                if (!baked[i])
                {
                    rigidRegion[i] = HeatBake.RegionOfRigid(r.transform, human);
                    if (r is SkinnedMeshRenderer) bakedAll = false;
                }
            }
        }

        static void Remember(string part, Material[] mats)
        {
            foreach (var m in mats)
            {
                if (m == null || !m.HasProperty("_BaseMap")) continue;
                var tex = m.GetTexture("_BaseMap");
                if (tex == null) continue;
                float cut = AlphaCut(m);
                if (cut <= 0f && partLook.TryGetValue(part, out var known) && known.cutoff > 0f) return;
                partLook[part] = (tex, cut, m.HasProperty("_Cull") ? m.GetFloat("_Cull") : 2f);
                return;
            }
        }

        static float AlphaCut(Material m) =>
            m.IsKeywordEnabled("_ALPHATEST_ON") && m.HasProperty("_Cutoff") ? Mathf.Max(0.01f, m.GetFloat("_Cutoff")) : 0f;

        public Look Wanted
        {
            get
            {
                if (Override.HasValue) return Override.Value;
                if (role == Role.Ghost) return Look.Ghost;
                if (view == null || !HeatScene.HeatShownFor(view)) return Look.Off;
                return role == Role.Overlay ? Look.Quiet : Look.Full;
            }
        }

        void LateUpdate() => Refresh(Time.unscaledDeltaTime);

        // Moves the look and the heat on by dt seconds
        public void Refresh(float dt)
        {
            if (!prepared) Prepare();
            Look wanted = Wanted;
            if (wanted == Look.Ghost)
            {
                amount = 0f;
                ShowGhost();
                return;
            }
            if (shown == Look.Ghost) Use(Look.Off);

            float goal = wanted == Look.Full ? 1f : wanted == Look.Quiet ? QuietAmount : 0f;
            amount = Mathf.MoveTowards(amount, goal, dt / FadeSeconds);
            if (dt <= 0f) amount = goal;
            Look heatLook = wanted != Look.Off ? wanted : shown;
            HeatModel model = view != null ? view.Heat : null;
            for (int r = 0; r < HeatRegions.Slots; r++)
                slots[r] = model == null || r >= HeatRegions.Count ? 0f : model.Heat[reflect ? HeatRegions.Mirror(r) : r];

            if (amount <= 0.001f && wanted == Look.Off)
            {
                if (shown != Look.Off) Use(Look.Off);
                return;
            }
            if (HeatShaders.Heat == null)
            {
                Tint(heatLook);
                shown = heatLook;
                return;
            }
            if (shown != heatLook) Use(heatLook);
            Push(heatLook);
        }

        void Push(Look look)
        {
            for (int v = 0; v < HeatRegions.Vectors; v++)
                packed[v] = new Vector4(slots[4 * v], slots[4 * v + 1], slots[4 * v + 2], slots[4 * v + 3]);
            float hottest = 0f;
            for (int r = 0; r < HeatRegions.Count; r++) hottest = Mathf.Max(hottest, slots[r]);
            float floor = look == Look.Quiet ? QuietFloor : 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                var set = heatSets[i];
                if (set == null) continue;
                float uniform = baked[i] ? -1f : renderers[i] is SkinnedMeshRenderer ? hottest : slots[(int)rigidRegion[i]];
                foreach (var m in set)
                {
                    if (m == null) continue;
                    for (int v = 0; v < HeatRegions.Vectors; v++) m.SetVector(HeatIds[v], packed[v]);
                    m.SetFloat(AmountId, amount);
                    m.SetFloat(FloorId, floor);
                    m.SetFloat(UniformId, uniform);
                }
            }
        }

        // Without the shader
        void Tint(Look look)
        {
            if (tint == null) tint = new MaterialPropertyBlock();
            float hottest = 0f;
            for (int r = 0; r < HeatRegions.Count; r++) hottest = Mathf.Max(hottest, slots[r]);
            float share = look == Look.Quiet ? (hottest >= QuietFloor ? amount : 0f) : 0.65f * amount;
            Color c = Color.Lerp(Color.white, HeatPalette.Ramp(hottest), share);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(tint);
                tint.SetColor(BaseColorId, c);
                tint.SetColor(ColorId, c);
                r.SetPropertyBlock(tint);
            }
        }

        void ShowGhost()
        {
            if (HeatShaders.Ghost == null || shown == Look.Ghost) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (ghostSets[i] == null) ghostSets[i] = MakeGhost(renderers[i], originals[i]);
                if (renderers[i] != null) renderers[i].sharedMaterials = ghostSets[i];
            }
            shown = Look.Ghost;
        }

        void Use(Look look)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (look == Look.Off)
                {
                    r.sharedMaterials = originals[i];
                    r.SetPropertyBlock(null);
                }
                else if (look == Look.Ghost) r.sharedMaterials = ghostSets[i] ??= MakeGhost(r, originals[i]);
                else r.sharedMaterials = heatSets[i] ??= MakeHeat(originals[i]);
            }
            shown = look;
        }

        Material[] MakeHeat(Material[] from)
        {
            var set = new Material[from.Length];
            for (int j = 0; j < from.Length; j++)
            {
                var src = from[j];
                var m = new Material(HeatShaders.Heat) { name = (src != null ? src.name : "Avatar") + " heat", hideFlags = HideFlags.DontSave };
                HeatShaders.SetRamp(m);
                m.SetFloat(StencilId, MarksForGuide ? FigureStencil : 0f);
                if (src != null)
                {
                    Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                    if (tex != null) m.SetTexture("_BaseMap", tex);
                    if (src.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                    var bump = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
                    if (bump != null) m.SetTexture("_BumpMap", bump);
                    m.SetFloat("_Cutoff", AlphaCut(src));
                    m.SetFloat("_Cull", src.HasProperty("_Cull") ? src.GetFloat("_Cull") : 2f);
                    originalOf[m] = src;
                }
                set[j] = m;
                owned.Add(m);
            }
            return set;
        }

        Material[] MakeGhost(Renderer r, Material[] from)
        {
            var set = new Material[from.Length];
            partLook.TryGetValue(r != null ? r.name : "", out var part);
            for (int j = 0; j < from.Length; j++)
            {
                var m = GhostMaterial(part.tex, part.cutoff, part.cull);
                if (from[j] != null) originalOf[m] = from[j];
                set[j] = m;
                owned.Add(m);
            }
            return set;
        }

        // A guide material in the reference colour
        public static Material GhostMaterial(Texture cutTexture, float cutoff, float cull)
        {
            var m = new Material(HeatShaders.Ghost) { name = "Avatar ghost", hideFlags = HideFlags.DontSave };
            m.SetColor("_Tint", HeatPalette.Reference);
            m.SetFloat("_Cutoff", 0f);
            if (cutTexture != null && cutoff > 0f)
            {
                m.SetTexture("_BaseMap", cutTexture);
                m.SetFloat("_Cutoff", cutoff);
                m.SetFloat("_Cull", cull);
                m.SetFloat("_RimOver", 0f);
            }
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in owned)
            {
                if (m == null) continue;
                originalOf.Remove(m);
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            owned.Clear();
        }
    }

    // The heat map's shaders, in Resources so a player build includes them
    public static class HeatShaders
    {
        static Shader heat, ghost;
        static bool looked;

        public static Shader Heat
        {
            get
            {
                Load();
                return heat;
            }
        }

        public static Shader Ghost
        {
            get
            {
                Load();
                return ghost;
            }
        }

        static void Load()
        {
            if (looked) return;
            looked = true;
            heat = Find("AvatarHeat", "XRE/Avatar Heat");
            ghost = Find("AvatarGhost", "XRE/Avatar Ghost");
            if (heat == null) Debug.LogWarning("[XRE] Heat map shader not available; the avatar is tinted instead.");
        }

        static Shader Find(string resource, string name)
        {
            var s = Resources.Load<Shader>(resource);
            if (s == null) s = Shader.Find(name);
            return s != null && s.isSupported ? s : null;
        }

        // The ramp colours as written
        public static void SetRamp(Material m)
        {
            m.SetVector("_RampResting", (Vector4)HeatPalette.Resting);
            m.SetVector("_RampSafe", (Vector4)HeatPalette.Safe);
            m.SetVector("_RampCaution", (Vector4)HeatPalette.Caution);
            m.SetVector("_RampHigh", (Vector4)HeatPalette.High);
            m.SetFloat("_RampHold", HeatPalette.RampHold);
        }
    }
}
