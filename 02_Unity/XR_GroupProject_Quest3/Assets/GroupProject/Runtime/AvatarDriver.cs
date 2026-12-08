using UnityEngine;

namespace XRE.GroupProject
{
    [RequireComponent(typeof(Animator))]
    public sealed class AvatarDriver : MonoBehaviour
    {
        [SerializeField] float smoothingSeconds = 0.08f;
        [SerializeField] float headFollow = 0.6f;

        enum Bend { None, Arm, Leg }

        sealed class Link
        {
            public Transform T;
            public int Parent = -1;
            public int From, To, Next;
            public int FromR, ToR, NextR;
            public Bend Kind;
            public Vector3 RestDir, RestBendAxis;
            public Quaternion RestRot, Current;
            public bool HasCurrent;
        }

        Animator animator;
        Transform space;
        Link[] links;
        Transform hips, leftFoot, rightFoot, leftToes, rightToes;
        Quaternion hipsRest, hipsCurrent, chestRestFrame;
        public const float ChestTwistLimit = 35f, FootTurnLimit = 40f;
        float chestTwist;
        Quaternion[] footRestRot, footRestSole, footCurrent;
        bool[] footHasCurrent;
        Vector3 hipsRestRight, hipsRestUp, chestRestRight, chestRestUp;
        Transform[] feet;
        float[] restAboveSole, soleAtBase;
        bool ready, hipsHasCurrent;
        int chestIndex = -1;
        Vector3 baseScale = Vector3.one;
        float restSpan = -1f;

        const float HeadCentreAboveHeadBone = 0.09f;

        public bool Ready => ready;
        // The avatar's own height span at its own scale
        public float RestSpan => restSpan;

        public void Init(Transform viewSpace)
        {
            space = viewSpace;
            animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return;
            animator.enabled = false;
            hips = Bone(HumanBodyBones.Hips);
            leftFoot = Bone(HumanBodyBones.LeftFoot);
            rightFoot = Bone(HumanBodyBones.RightFoot);
            leftToes = Bone(HumanBodyBones.LeftToes);
            rightToes = Bone(HumanBodyBones.RightToes);
            var lUp = Bone(HumanBodyBones.LeftUpperLeg);
            var rUp = Bone(HumanBodyBones.RightUpperLeg);
            var spine = Bone(HumanBodyBones.Spine);
            var lArm = Bone(HumanBodyBones.LeftUpperArm);
            var rArm = Bone(HumanBodyBones.RightUpperArm);
            var neck = Bone(HumanBodyBones.Neck);
            if (hips == null || lUp == null || rUp == null || spine == null || lArm == null || rArm == null || leftFoot == null) return;

            Vector3 forward = Dir(transform.forward);
            hipsRest = Quaternion.Inverse(space.rotation) * hips.rotation;
            hipsRestRight = Dir(rUp.position - lUp.position);
            hipsRestUp = Dir(spine.position - hips.position);
            chestRestRight = Dir(rArm.position - lArm.position);
            chestRestUp = Dir((neck != null ? neck.position : lArm.position) - spine.position);
            chestRestFrame = Frame(chestRestRight, chestRestUp);

            float minY = LowestPoint(transform, space);
            feet = new[] { leftFoot, rightFoot, leftToes, rightToes };
            restAboveSole = new float[feet.Length];
            for (int i = 0; i < feet.Length; i++)
                restAboveSole[i] = feet[i] == null || minY == float.MaxValue ? 0.05f
                    : Mathf.Max(0.01f, space.InverseTransformPoint(feet[i].position).y - minY);

            footRestRot = new Quaternion[2];
            footRestSole = new Quaternion[2];
            footCurrent = new Quaternion[2];
            footHasCurrent = new bool[2];
            for (int i = 0; i < 2; i++)
            {
                Transform f = i == 0 ? leftFoot : rightFoot;
                if (f == null || f.childCount == 0) continue;
                Vector3 heading = Vector3.ProjectOnPlane(Dir(f.GetChild(0).position - f.position), Vector3.up);
                if (heading.sqrMagnitude < 1e-6f) heading = forward;
                footRestRot[i] = Quaternion.Inverse(space.rotation) * f.rotation;
                footRestSole[i] = Frame(Vector3.Cross(Vector3.up, heading.normalized), Vector3.up);
            }

            var list = new System.Collections.Generic.List<Link>();
            int Add(HumanBodyBones bone, HumanBodyBones child, int parent, int from, int to, int next, int fromR, int toR, int nextR, Bend kind)
            {
                var t = Bone(bone);
                var c = Bone(child);
                if (t == null) return parent;
                Vector3 restDir = c != null ? Dir(c.position - t.position) : Dir(t.position - t.parent.position);
                Vector3 axis = kind == Bend.Arm ? Vector3.Cross(restDir, forward) : kind == Bend.Leg ? Vector3.Cross(restDir, -forward) : Vector3.zero;
                list.Add(new Link
                {
                    T = t, Parent = parent, From = from, To = to, Next = next, FromR = fromR, ToR = toR, NextR = nextR, Kind = kind,
                    RestDir = restDir, RestBendAxis = axis.normalized, RestRot = Quaternion.Inverse(space.rotation) * t.rotation,
                });
                return list.Count - 1;
            }
            int s = Add(HumanBodyBones.Spine, HumanBodyBones.Chest, -1, KJ.SpineBase, KJ.SpineMid, -1, KJ.SpineBase, KJ.SpineMid, -1, Bend.None);
            chestIndex = Add(HumanBodyBones.Chest, HumanBodyBones.Neck, s, KJ.SpineMid, KJ.SpineShoulder, -1, KJ.SpineMid, KJ.SpineShoulder, -1, Bend.None);
            int c2 = chestIndex >= 0 ? chestIndex : s;
            int n = Add(HumanBodyBones.Neck, HumanBodyBones.Head, c2, KJ.SpineShoulder, KJ.Head, -1, KJ.SpineShoulder, KJ.Head, -1, Bend.None);
            Add(HumanBodyBones.Head, HumanBodyBones.LastBone, n, KJ.SpineShoulder, KJ.Head, -1, KJ.SpineShoulder, KJ.Head, -1, Bend.None);
            int la = Add(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, c2, KJ.ShoulderLeft, KJ.ElbowLeft, KJ.WristLeft, KJ.ShoulderRight, KJ.ElbowRight, KJ.WristRight, Bend.Arm);
            Add(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, la, KJ.ElbowLeft, KJ.WristLeft, -1, KJ.ElbowRight, KJ.WristRight, -1, Bend.None);
            int ra = Add(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, c2, KJ.ShoulderRight, KJ.ElbowRight, KJ.WristRight, KJ.ShoulderLeft, KJ.ElbowLeft, KJ.WristLeft, Bend.Arm);
            Add(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, ra, KJ.ElbowRight, KJ.WristRight, -1, KJ.ElbowLeft, KJ.WristLeft, -1, Bend.None);
            int ll = Add(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, -1, KJ.HipLeft, KJ.KneeLeft, KJ.AnkleLeft, KJ.HipRight, KJ.KneeRight, KJ.AnkleRight, Bend.Leg);
            Add(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, ll, KJ.KneeLeft, KJ.AnkleLeft, -1, KJ.KneeRight, KJ.AnkleRight, -1, Bend.None);
            int rl = Add(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, -1, KJ.HipRight, KJ.KneeRight, KJ.AnkleRight, KJ.HipLeft, KJ.KneeLeft, KJ.AnkleLeft, Bend.Leg);
            Add(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, rl, KJ.KneeRight, KJ.AnkleRight, -1, KJ.KneeLeft, KJ.AnkleLeft, -1, Bend.None);
            links = list.ToArray();
            RelaxHands();
            baseScale = transform.localScale;
            soleAtBase = (float[])restAboveSole.Clone();
            restSpan = MeasureSpan();
            ready = true;
        }

        public static readonly float[] FingerCurl = { 16f, 26f, 16f };
        public static readonly float[] ThumbCurl = { 6f, 12f, 12f };

        // A relaxed hand instead of the rest pose's flat, spread fingers
        void RelaxHands()
        {
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                Transform hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Transform index = Bone(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
                Transform middle = Bone(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                Transform little = Bone(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
                if (hand == null || index == null || middle == null || little == null) continue;
                Vector3 along = middle.position - hand.position, across = index.position - little.position;
                Vector3 palm = Vector3.Cross(along, across) * (left ? -1f : 1f);
                if (along.sqrMagnitude < 1e-8f || palm.sqrMagnitude < 1e-10f) continue;
                Vector3 axis = Vector3.Cross(along, palm).normalized;
                var fingers = left
                    ? new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal }
                    : new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal };
                for (int f = 0; f < fingers.Length; f++)
                    for (int j = 0; j < 3; j++)
                    {
                        Transform bone = Bone(fingers[f] + j);
                        if (bone != null) bone.rotation = Quaternion.AngleAxis(FingerCurl[j] * (1f + 0.12f * f), axis) * bone.rotation;
                    }
                Transform thumb = Bone(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
                Transform thumbTip = Bone(left ? HumanBodyBones.LeftThumbDistal : HumanBodyBones.RightThumbDistal);
                if (thumb == null || thumbTip == null) continue;
                Vector3 thumbAxis = Vector3.Cross(thumbTip.position - thumb.position, palm);
                if (thumbAxis.sqrMagnitude < 1e-10f) continue;
                thumbAxis.Normalize();
                for (int j = 0; j < 3; j++)
                {
                    Transform bone = Bone((left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal) + j);
                    if (bone != null) bone.rotation = Quaternion.AngleAxis(ThumbCurl[j], thumbAxis) * bone.rotation;
                }
            }
        }

        // Scales the avatar evenly so its span matches a person's, keeping its own proportions
        public bool FitTo(float span)
        {
            if (!ready || restSpan <= 0f || span <= 0f) return false;
            float factor = Mathf.Clamp(span / restSpan, 0.8f, 1.25f);
            transform.localScale = baseScale * factor;
            for (int i = 0; i < restAboveSole.Length; i++) restAboveSole[i] = soleAtBase[i] * factor;
            return true;
        }

        float MeasureSpan()
        {
            Transform h = Bone(HumanBodyBones.Hips), head = Bone(HumanBodyBones.Head);
            if (h == null || head == null) return -1f;
            float trunk = 0f;
            Transform prev = h;
            foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head })
            {
                var t = Bone(b);
                if (t == null) continue;
                trunk += (t.position - prev.position).magnitude;
                prev = t;
            }
            trunk += HeadCentreAboveHeadBone * transform.lossyScale.y;
            float Leg(HumanBodyBones up, HumanBodyBones low, HumanBodyBones foot)
            {
                Transform a = Bone(up), k = Bone(low), f = Bone(foot);
                return a == null || k == null || f == null ? -1f : (k.position - a.position).magnitude + (f.position - k.position).magnitude;
            }
            float l = Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            float r = Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            float leg = l > 0f && r > 0f ? (l + r) / 2f : Mathf.Max(l, r);
            float toView = space != null ? 1f / Mathf.Max(1e-4f, space.lossyScale.y) : 1f;
            return leg > 0f ? (trunk + leg) * toView : -1f;
        }

        // Height of the lowest vertex of the posed skinned meshes
        public static float LowestPoint(Transform root) => LowestPoint(root, null);

        // The same, as a height in frame's own space, or in the world when frame is null
        public static float LowestPoint(Transform root, Transform frame)
        {
            float minY = float.MaxValue;
            float Height(Vector3 world) => frame != null ? frame.InverseTransformPoint(world).y : world.y;
            var baked = new Mesh();
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(baked, true);
                if (baked.vertexCount == 0)
                {
                    Bounds b = r.bounds;
                    minY = Mathf.Min(minY, Height(new Vector3(b.center.x, b.min.y, b.center.z)));
                    continue;
                }
                var toWorld = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                foreach (var v in baked.vertices) minY = Mathf.Min(minY, Height(toWorld.MultiplyPoint3x4(v)));
            }
            if (Application.isPlaying) UnityEngine.Object.Destroy(baked);
            else UnityEngine.Object.DestroyImmediate(baked);
            return minY;
        }

        Transform Bone(HumanBodyBones b) => b == HumanBodyBones.LastBone ? null : animator.GetBoneTransform(b);
        Vector3 Dir(Vector3 world) => space.InverseTransformDirection(world).normalized;

        public void Apply(Vector3[] P, JointQuality[] Q, bool reflect, float dt)
        {
            if (!ready) return;
            float k = smoothingSeconds <= 0f ? 1f : 1f - Mathf.Exp(-Mathf.Max(dt, 0.001f) / smoothingSeconds);

            int hl = reflect ? KJ.HipRight : KJ.HipLeft, hr = reflect ? KJ.HipLeft : KJ.HipRight;
            Quaternion hipsDelta = Quaternion.identity;
            Vector3 hipLine = P[hr] - P[hl], lowerSpine = P[KJ.SpineMid] - P[KJ.SpineBase];
            if (hipLine.sqrMagnitude > 1e-6f && lowerSpine.sqrMagnitude > 1e-6f)
            {
                Quaternion target = Frame(hipLine, lowerSpine) * Quaternion.Inverse(Frame(hipsRestRight, hipsRestUp)) * hipsRest;
                hipsCurrent = hipsHasCurrent ? Quaternion.Slerp(hipsCurrent, target, k) : target;
                hipsHasCurrent = true;
            }
            if (hipsHasCurrent)
            {
                hips.rotation = space.rotation * hipsCurrent;
                hipsDelta = hipsCurrent * Quaternion.Inverse(hipsRest);
            }

            var deltas = new Quaternion[links.Length];
            for (int i = 0; i < links.Length; i++)
            {
                var l = links[i];
                Quaternion parentDelta = l.Parent < 0 ? hipsDelta : deltas[l.Parent];
                Quaternion inheritedRot = parentDelta * l.RestRot;
                Vector3 inheritedDir = parentDelta * l.RestDir;
                int a = reflect ? l.FromR : l.From, b = reflect ? l.ToR : l.To, c = reflect ? l.NextR : l.Next;
                Quaternion target = l.HasCurrent ? l.Current : inheritedRot;
                bool usable = Q[a] != JointQuality.Lost && Q[b] != JointQuality.Lost;
                if (usable && i == chestIndex)
                {
                    int sl = reflect ? KJ.ShoulderRight : KJ.ShoulderLeft, sr = reflect ? KJ.ShoulderLeft : KJ.ShoulderRight;
                    Vector3 up = P[KJ.SpineShoulder] - P[KJ.SpineMid];
                    bool seen = Q[sl] == JointQuality.Ok && Q[sr] == JointQuality.Ok;
                    if (hipLine.sqrMagnitude > 1e-6f && up.sqrMagnitude > 1e-6f)
                    {
                        float twist = ChestTwist(hipLine, P[sr] - P[sl], up, seen, ChestTwistLimit);
                        chestTwist += (twist - chestTwist) * (1f - Mathf.Exp(-Mathf.Max(dt, 0.001f) / 0.15f));
                        Vector3 side = Quaternion.AngleAxis(chestTwist, up.normalized) * Vector3.ProjectOnPlane(hipLine, up.normalized);
                        target = Frame(side, up) * Quaternion.Inverse(chestRestFrame) * l.RestRot;
                    }
                }
                else if (usable)
                {
                    Vector3 d = (P[b] - P[a]).normalized;
                    if (l.T == Bone(HumanBodyBones.Neck) || l.T == Bone(HumanBodyBones.Head))
                        d = Vector3.Slerp(inheritedDir, d, headFollow).normalized;   // calmer head and neck
                    target = Quaternion.FromToRotation(inheritedDir, d) * inheritedRot;
                    if (l.Kind != Bend.None && c >= 0 && Q[c] != JointQuality.Lost)
                    {
                        Vector3 want = Vector3.Cross(P[b] - P[a], P[c] - P[b]);
                        if (want.magnitude > 0.02f)
                        {
                            Quaternion swing = Quaternion.FromToRotation(inheritedDir, d) * parentDelta;
                            Vector3 have = Vector3.ProjectOnPlane(swing * l.RestBendAxis, d);
                            Vector3 wantAxis = Vector3.ProjectOnPlane(want.normalized, d);
                            if (have.sqrMagnitude > 1e-6f && wantAxis.sqrMagnitude > 1e-6f)
                                target = Quaternion.AngleAxis(Vector3.SignedAngle(have, wantAxis, d), d) * target;
                        }
                    }
                }
                l.Current = l.HasCurrent ? Quaternion.Slerp(l.Current, target, k) : target;
                l.HasCurrent = true;
                l.T.rotation = space.rotation * l.Current;
                deltas[i] = l.Current * Quaternion.Inverse(l.RestRot);
            }

            Vector3 bodyForward = Vector3.Cross(hipLine, Vector3.up);
            for (int i = 0; i < 2; i++)
            {
                Transform f = i == 0 ? leftFoot : rightFoot;
                if (f == null || f.childCount == 0 || bodyForward.sqrMagnitude < 1e-6f) continue;
                bool personLeft = (i == 0) != reflect;
                int ankle = personLeft ? KJ.AnkleLeft : KJ.AnkleRight, toe = personLeft ? KJ.FootLeft : KJ.FootRight;
                bool seen = Q[ankle] == JointQuality.Ok && Q[toe] == JointQuality.Ok;
                Vector3 heading = FootHeading(bodyForward, P[toe] - P[ankle], seen, Vector3.up, FootTurnLimit);
                Quaternion goal = Frame(Vector3.Cross(Vector3.up, heading), Vector3.up) * Quaternion.Inverse(footRestSole[i]) * footRestRot[i];
                footCurrent[i] = footHasCurrent[i] ? Quaternion.Slerp(footCurrent[i], goal, k) : goal;
                footHasCurrent[i] = true;
                f.rotation = space.rotation * footCurrent[i];
            }
            Ground(P);
        }

        // Degrees the chest turns from the pelvis about the upper spine
        public static float ChestTwist(Vector3 hipLine, Vector3 shoulderLine, Vector3 up, bool shouldersSeen, float limit)
        {
            if (!shouldersSeen) return 0f;
            Vector3 u = up.normalized, a = Vector3.ProjectOnPlane(hipLine, u), b = Vector3.ProjectOnPlane(shoulderLine, u);
            if (a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f) return 0f;
            return Mathf.Clamp(Vector3.SignedAngle(a, b, u), -limit, limit);
        }

        // The direction a foot faces along the floor
        public static Vector3 FootHeading(Vector3 bodyForward, Vector3 measured, bool seen, Vector3 up, float limit)
        {
            Vector3 f = Vector3.ProjectOnPlane(bodyForward, up).normalized;
            Vector3 m = Vector3.ProjectOnPlane(measured, up);
            return seen && m.sqrMagnitude > 1e-6f && Vector3.Angle(f, m) < limit ? m.normalized : f;
        }

        void Ground(Vector3[] P)
        {
            Vector3 local = space.InverseTransformPoint(hips.position);
            local.x = P[KJ.SpineBase].x;
            local.z = P[KJ.SpineBase].z;
            float shift = float.MinValue;
            for (int i = 0; i < feet.Length; i++)
                if (feet[i] != null) shift = Mathf.Max(shift, restAboveSole[i] - space.InverseTransformPoint(feet[i].position).y);
            if (shift > float.MinValue) local.y += shift;
            hips.position = space.TransformPoint(local);
        }

        static Quaternion Frame(Vector3 right, Vector3 up)
        {
            Vector3 u = up.normalized;
            Vector3 r = (right - u * Vector3.Dot(right, u)).normalized;
            return Quaternion.LookRotation(Vector3.Cross(r, u), u);
        }
    }
}
