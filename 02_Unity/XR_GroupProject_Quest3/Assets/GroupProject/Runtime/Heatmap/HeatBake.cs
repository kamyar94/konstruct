using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Bakes per-vertex heat regions and weights into a copy of a humanoid's skinned mesh
    public static class HeatBake
    {
        public const int UvRegions = 2, UvWeights = 3, PerVertex = 4;

        public enum Group { Rest, Head, Neck, Torso, Shoulder, UpperArm, LowerArm, UpperLeg, LowerLeg, Foot }

        public const float ChestFrom = 0.40f, ChestTo = 0.72f, GluteFrom = 0.10f, GluteTo = 0.30f, UpperBackFrom = 0.42f, UpperBackTo = 0.64f;
        public const float MiddleBlend = 0.25f;

        // The bind-pose body frame in mesh space
        public struct Frame
        {
            public Vector3 Up, Left, Forward, HipCentre;
            public float TorsoLength, HipWidth;
            public Vector3 ShoulderLeft, ElbowLeft, ShoulderRight, ElbowRight;

            public static Frame Make(Vector3 hipLeft, Vector3 hipRight, Vector3 neck, Vector3 shoulderLeft, Vector3 elbowLeft,
                Vector3 shoulderRight, Vector3 elbowRight, Vector3? toeDirection)
            {
                var f = new Frame { HipCentre = (hipLeft + hipRight) * 0.5f };
                Vector3 up = neck - f.HipCentre;
                f.TorsoLength = Mathf.Max(1e-4f, up.magnitude);
                f.Up = up / f.TorsoLength;
                f.Left = Vector3.ProjectOnPlane(hipLeft - hipRight, f.Up).normalized;
                f.HipWidth = Mathf.Max(1e-4f, (hipLeft - hipRight).magnitude);
                f.Forward = Vector3.Cross(f.Up, f.Left).normalized;
                if (toeDirection.HasValue && Vector3.Dot(Vector3.ProjectOnPlane(toeDirection.Value, f.Up), f.Forward) < 0f) f.Forward = -f.Forward;
                f.ShoulderLeft = shoulderLeft;
                f.ElbowLeft = elbowLeft;
                f.ShoulderRight = shoulderRight;
                f.ElbowRight = elbowRight;
                return f;
            }
        }

        // Per-vertex scratch
        public sealed class Shares
        {
            public readonly float[] Weight = new float[HeatRegions.Count];
            readonly List<int> touched = new List<int>(16);
            readonly System.Comparison<int> heaviestFirst;

            public Shares() => heaviestFirst = (x, y) => Weight[y].CompareTo(Weight[x]);

            public void Clear()
            {
                foreach (int i in touched) Weight[i] = 0f;
                touched.Clear();
            }

            public void Add(HeatRegion region, float w)
            {
                if (w <= 1e-5f) return;
                int i = (int)region;
                if (Weight[i] == 0f) touched.Add(i);
                Weight[i] += w;
            }

            // The four largest shares, normalised to sum 1
            public void Top(out Vector4 regions, out Vector4 weights)
            {
                touched.Sort(heaviestFirst);
                regions = Vector4.zero;
                weights = Vector4.zero;
                float sum = 0f;
                int n = Mathf.Min(PerVertex, touched.Count);
                for (int k = 0; k < n; k++) sum += Weight[touched[k]];
                if (sum <= 1e-6f)
                {
                    weights.x = 1f;
                    return;
                }
                for (int k = 0; k < n; k++)
                {
                    regions[k] = touched[k];
                    weights[k] = Weight[touched[k]] / sum;
                }
            }
        }

        public static Group GroupOf(HumanBodyBones bone, out bool right)
        {
            string name = bone.ToString();
            right = name.StartsWith("Right");
            switch (bone)
            {
                case HumanBodyBones.Hips:
                case HumanBodyBones.Spine:
                case HumanBodyBones.Chest:
                case HumanBodyBones.UpperChest: return Group.Torso;
                case HumanBodyBones.Neck: return Group.Neck;
                case HumanBodyBones.Head:
                case HumanBodyBones.LeftEye:
                case HumanBodyBones.RightEye:
                case HumanBodyBones.Jaw: return Group.Head;
                case HumanBodyBones.LeftShoulder:
                case HumanBodyBones.RightShoulder: return Group.Shoulder;
                case HumanBodyBones.LeftUpperArm:
                case HumanBodyBones.RightUpperArm: return Group.UpperArm;
                case HumanBodyBones.LeftLowerArm:
                case HumanBodyBones.RightLowerArm:
                case HumanBodyBones.LeftHand:
                case HumanBodyBones.RightHand: return Group.LowerArm;
                case HumanBodyBones.LeftUpperLeg:
                case HumanBodyBones.RightUpperLeg: return Group.UpperLeg;
                case HumanBodyBones.LeftLowerLeg:
                case HumanBodyBones.RightLowerLeg: return Group.LowerLeg;
                case HumanBodyBones.LeftFoot:
                case HumanBodyBones.RightFoot:
                case HumanBodyBones.LeftToes:
                case HumanBodyBones.RightToes: return Group.Foot;
            }
            return name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle") || name.Contains("Ring") || name.Contains("Little")
                ? Group.LowerArm : Group.Rest;
        }

        static float Step(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        // Adds one bone influence of weight w on a vertex at p with normal n to the shares
        public static void Add(Group group, bool right, Vector3 p, Vector3 n, in Frame f, float w, Shares into)
        {
            if (w <= 0f) return;
            int side = right ? 1 : 0;
            float front = Step(-0.3f, 0.3f, Vector3.Dot(n, f.Forward));
            float y = Vector3.Dot(p - f.HipCentre, f.Up) / f.TorsoLength;
            float upward = Step(0.35f, 0.75f, Vector3.Dot(n, f.Up));
            float leftShare = Step(-MiddleBlend * f.HipWidth, MiddleBlend * f.HipWidth, Vector3.Dot(p - f.HipCentre, f.Left));
            float medial = Step(0.3f, 0.75f, Vector3.Dot(n, right ? f.Left : -f.Left));

            void Sided(HeatRegion left, float share)
            {
                into.Add(left, w * share * leftShare);
                into.Add(HeatRegions.Mirror(left), w * share * (1f - leftShare));
            }

            switch (group)
            {
                case Group.Neck:
                    into.Add(HeatRegion.NeckFront, w * front);
                    Sided(HeatRegion.TrapeziusLeft, 1f - front);
                    break;
                case Group.Torso:
                {
                    float top = upward * Step(0.76f, 0.94f, y);
                    float rest = 1f - top;
                    Sided(HeatRegion.TrapeziusLeft, top);
                    float chest = Step(ChestFrom, ChestTo, y);
                    into.Add(HeatRegion.Abdominals, w * rest * front * (1f - chest));
                    Sided(HeatRegion.ChestLeft, rest * front * chest);
                    float glute = 1f - Step(GluteFrom, GluteTo, y), upper = Step(UpperBackFrom, UpperBackTo, y);
                    float lower = Mathf.Max(0f, 1f - glute - upper);
                    float back = rest * (1f - front);
                    Sided(HeatRegion.GlutealLeft, back * glute);
                    into.Add(HeatRegion.LowerBack, w * back * lower);
                    Sided(HeatRegion.UpperBackLeft, back * upper);
                    break;
                }
                case Group.Shoulder:
                {
                    float trap = Mathf.Max(1f - front, upward);
                    into.Add(HeatRegions.Side(HeatRegion.TrapeziusLeft, side), w * trap);
                    into.Add(HeatRegions.Side(HeatRegion.DeltoidLeft, side), w * (1f - trap));
                    break;
                }
                case Group.UpperArm:
                {
                    Vector3 a = right ? f.ShoulderRight : f.ShoulderLeft, b = right ? f.ElbowRight : f.ElbowLeft, ab = b - a;
                    float t = ab.sqrMagnitude < 1e-8f ? 0.5f : Vector3.Dot(p - a, ab) / ab.sqrMagnitude;
                    float deltoid = 1f - Step(0.2f, 0.45f, t);
                    into.Add(HeatRegions.Side(HeatRegion.DeltoidLeft, side), w * deltoid);
                    into.Add(HeatRegions.Side(HeatRegion.BicepsLeft, side), w * (1f - deltoid) * front);
                    into.Add(HeatRegions.Side(HeatRegion.TricepsLeft, side), w * (1f - deltoid) * (1f - front));
                    break;
                }
                case Group.LowerArm:
                    into.Add(HeatRegions.Side(HeatRegion.ForearmLeft, side), w);
                    break;
                case Group.UpperLeg:
                {
                    float glute = (1f - front) * Step(-0.36f, -0.2f, y);
                    float adductor = medial * (1f - glute);
                    float rest = Mathf.Max(0f, 1f - glute - adductor);
                    into.Add(HeatRegions.Side(HeatRegion.GlutealLeft, side), w * glute);
                    into.Add(HeatRegions.Side(HeatRegion.AdductorLeft, side), w * adductor);
                    into.Add(HeatRegions.Side(HeatRegion.QuadricepsLeft, side), w * rest * front);
                    into.Add(HeatRegions.Side(HeatRegion.HamstringLeft, side), w * rest * (1f - front));
                    break;
                }
                case Group.LowerLeg:
                {
                    float calf = Mathf.Clamp01(1f - front + front * medial * 0.7f);   // the back and the inner calf
                    into.Add(HeatRegions.Side(HeatRegion.CalfLeft, side), w * calf);
                    into.Add(HeatRegions.Side(HeatRegion.ShinLeft, side), w * (1f - calf));
                    break;
                }
                default:
                    into.Add(HeatRegion.Rest, w);
                    break;
            }
        }

        // The regions and weights of every vertex
        public static void Bake(Vector3[] vertices, Vector3[] normals, BoneWeight[] skin, Group[] groups, bool[] rights, in Frame f,
            Vector4[] regions, Vector4[] weights)
        {
            var shares = new Shares();
            Frame frame = f;
            for (int v = 0; v < vertices.Length; v++)
            {
                shares.Clear();
                Vector3 n = normals != null && v < normals.Length ? normals[v].normalized : Vector3.zero;
                BoneWeight bw = skin[v];
                AddBone(bw.boneIndex0, bw.weight0);
                AddBone(bw.boneIndex1, bw.weight1);
                AddBone(bw.boneIndex2, bw.weight2);
                AddBone(bw.boneIndex3, bw.weight3);
                shares.Top(out regions[v], out weights[v]);

                void AddBone(int bone, float w)
                {
                    if (w <= 0f || bone < 0 || bone >= groups.Length) return;
                    Add(groups[bone], rights[bone], vertices[v], n, frame, w, shares);
                }
            }
        }

        // The humanoid's bones by type, and the type of each bone transform
        public sealed class HumanMap
        {
            public readonly Dictionary<HumanBodyBones, Transform> Bones = new Dictionary<HumanBodyBones, Transform>();
            public readonly Dictionary<Transform, HumanBodyBones> Of = new Dictionary<Transform, HumanBodyBones>();
            public Transform Root;

            public bool Valid => Bones.ContainsKey(HumanBodyBones.Hips) && Bones.ContainsKey(HumanBodyBones.LeftUpperLeg)
                                 && Bones.ContainsKey(HumanBodyBones.RightUpperLeg);

            public Transform this[HumanBodyBones b] => Bones.TryGetValue(b, out var t) ? t : null;

            public static HumanMap For(Animator animator)
            {
                var map = new HumanMap { Root = animator != null ? animator.transform : null };
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return map;
                if (animator.gameObject.activeInHierarchy)
                    for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
                    {
                        var t = animator.GetBoneTransform(b);
                        if (t != null) map.Add(b, t);
                    }
                if (map.Valid) return map;
                var byName = new Dictionary<string, Transform>();
                foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(t.name)) byName.Add(t.name, t);
                foreach (var hb in animator.avatar.humanDescription.human)
                    if (System.Enum.TryParse(hb.humanName.Replace(" ", ""), out HumanBodyBones b) && b != HumanBodyBones.LastBone
                        && byName.TryGetValue(hb.boneName, out var t))
                        map.Add(b, t);
                return map;
            }

            void Add(HumanBodyBones b, Transform t)
            {
                Bones[b] = t;
                if (!Of.ContainsKey(t)) Of.Add(t, b);
            }

            // The human bone a transform belongs to
            public bool Find(Transform t, out HumanBodyBones bone)
            {
                for (; t != null && t != Root; t = t.parent)
                    if (Of.TryGetValue(t, out bone)) return true;
                bone = HumanBodyBones.LastBone;
                return false;
            }
        }

        static readonly Dictionary<Mesh, Mesh> baked = new Dictionary<Mesh, Mesh>();
        const string CopySuffix = " heat";
        static bool quitHooked;

        public static int CopiesAlive
        {
            get
            {
                var seen = new HashSet<Mesh>();
                foreach (var m in baked.Values)
                    if (m != null) seen.Add(m);
                return seen.Count;
            }
        }

        // Destroys every baked copy and forgets them
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ReleaseAll()
        {
            var gone = new HashSet<Mesh>();
            foreach (var m in baked.Values)
                if (m != null) gone.Add(m);
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>())
                if (m != null && (m.hideFlags & HideFlags.DontSave) != 0 && m.name.EndsWith(CopySuffix)) gone.Add(m);
            baked.Clear();
            foreach (var m in gone)
            {
                if (Application.isPlaying) Object.Destroy(m);
                else Object.DestroyImmediate(m);
            }
        }

        static void HookQuit()
        {
            if (quitHooked) return;
            quitHooked = true;
            Application.quitting += ReleaseAll;
        }

        public static Mesh For(SkinnedMeshRenderer smr, HumanMap human)
        {
            Mesh source = smr != null ? smr.sharedMesh : null;
            if (source == null || human == null || !human.Valid) return null;
            if (baked.TryGetValue(source, out var done) && (done != null || ReferenceEquals(done, null))) return done;
            Mesh copy = null;
            try
            {
                Transform[] bones = smr.bones;
                Matrix4x4[] bind = source.bindposes;
                var groups = new Group[bones.Length];
                var rights = new bool[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                    groups[i] = human.Find(bones[i], out var hb) ? GroupOf(hb, out rights[i]) : Group.Rest;

                // Bone positions in the mesh's bind pose, from the bind poses where the bone skins it
                Vector3 Pos(HumanBodyBones b)
                {
                    var t = human[b];
                    if (t == null) return Vector3.zero;
                    int i = System.Array.IndexOf(bones, t);
                    if (i >= 0 && i < bind.Length) return bind[i].inverse.MultiplyPoint3x4(Vector3.zero);
                    return smr.transform.InverseTransformPoint(t.position);
                }
                Vector3 neck = human[HumanBodyBones.Neck] != null ? Pos(HumanBodyBones.Neck) : Pos(HumanBodyBones.Head);
                Vector3? toes = null;
                if (human[HumanBodyBones.LeftToes] != null && human[HumanBodyBones.LeftFoot] != null)
                    toes = Pos(HumanBodyBones.LeftToes) - Pos(HumanBodyBones.LeftFoot);
                var frame = Frame.Make(Pos(HumanBodyBones.LeftUpperLeg), Pos(HumanBodyBones.RightUpperLeg), neck,
                    Pos(HumanBodyBones.LeftUpperArm), Pos(HumanBodyBones.LeftLowerArm), Pos(HumanBodyBones.RightUpperArm), Pos(HumanBodyBones.RightLowerArm), toes);

                Vector3[] vertices = source.vertices;
                Vector3[] normals = source.normals;
                BoneWeight[] skin = source.boneWeights;
                if (vertices.Length == 0 || skin.Length != vertices.Length) throw new System.InvalidOperationException("no skin weights");
                var regions = new Vector4[vertices.Length];
                var weights = new Vector4[vertices.Length];
                Bake(vertices, normals, skin, groups, rights, frame, regions, weights);

                copy = Object.Instantiate(source);
                copy.name = source.name + CopySuffix;
                copy.hideFlags = HideFlags.DontSave;
                copy.SetUVs(UvRegions, regions);
                copy.SetUVs(UvWeights, weights);
                copy.UploadMeshData(false);
                baked[source] = copy;
                baked[copy] = copy;
                HookQuit();
                return copy;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[XRE] Heat map: the mesh {source.name} could not be read ({e.Message}); it shows its hottest region's heat all over.");
                if (copy != null)
                {
                    if (Application.isPlaying) Object.Destroy(copy);
                    else Object.DestroyImmediate(copy);
                }
                baked[source] = null;
                return null;
            }
        }

        // The heat region of a rigid part, from the bone it hangs on
        public static HeatRegion RegionOfRigid(Transform part, HumanMap human)
        {
            if (human == null || !human.Find(part, out var b)) return HeatRegion.Rest;
            int side = GroupOf(b, out bool right) == Group.Rest || !right ? 0 : 1;
            switch (GroupOf(b, out _))
            {
                case Group.Torso: return HeatRegion.Abdominals;
                case Group.Neck: return HeatRegion.NeckFront;
                case Group.Shoulder: return HeatRegions.Side(HeatRegion.TrapeziusLeft, side);
                case Group.UpperArm: return HeatRegions.Side(HeatRegion.BicepsLeft, side);
                case Group.LowerArm: return HeatRegions.Side(HeatRegion.ForearmLeft, side);
                case Group.UpperLeg: return HeatRegions.Side(HeatRegion.QuadricepsLeft, side);
                case Group.LowerLeg: return HeatRegions.Side(HeatRegion.ShinLeft, side);
                default: return HeatRegion.Rest;
            }
        }
    }
}
