using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace XRE.GroupProject.Quest3
{
    // One of Meta's hand models posed from the joints' places each frame
    public sealed class QuestHandMesh
    {
        public readonly Transform Root;
        readonly Transform[] bones = new Transform[XRHandJointID.EndMarker.ToIndex()];
        readonly Vector3[] bindPositions;
        readonly float bindLength;
        readonly bool left;

        public bool Complete { get; }

        static readonly XRHandJointID[][] Fingers =
        {
            new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
            new[] { XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
            new[] { XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
            new[] { XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
            new[] { XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip },
        };

        public QuestHandMesh(GameObject model, Transform parent, bool leftHand, Material look)
        {
            left = leftHand;
            var go = Object.Instantiate(model, parent, false);
            go.name = leftHand ? "Quest Hand Left" : "Quest Hand Right";
            Root = go.transform;
            Root.localPosition = Vector3.zero;
            Root.localRotation = Quaternion.identity;
            Root.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            if (look != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = look;
                    r.sharedMaterials = mats;
                    if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
                }
            var byName = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
            bool all = true;
            bindPositions = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var id = XRHandJointIDUtility.FromIndex(i);
                if (byName.TryGetValue("XRHand_" + id, out var b))
                {
                    bones[i] = b;
                    bindPositions[i] = Root.InverseTransformPoint(b.position);
                }
                else all = false;
            }
            Complete = all;
            bindLength = all ? Vector3.Distance(Bind(XRHandJointID.Wrist), Bind(XRHandJointID.MiddleProximal)) : 0f;
        }

        Vector3 Bind(XRHandJointID id) => bindPositions[id.ToIndex()];
        Transform Bone(XRHandJointID id) => bones[id.ToIndex()];

        // The hand's own frame from its wrist and knuckles
        public static Quaternion Frame(Vector3 wrist, Vector3 middle, Vector3 index, Vector3 little, bool leftHand)
        {
            Vector3 forward = (middle - wrist).normalized;
            Vector3 across = (index - little).normalized;                  // towards the thumb's side
            Vector3 up = leftHand ? Vector3.Cross(forward, across) : Vector3.Cross(across, forward);
            return Quaternion.LookRotation(forward, up);
        }

        // Poses the model on the joints
        public void Pose(Vector3[] at, bool[] known)
        {
            if (!Complete) return;
            int w = XRHandJointID.Wrist.ToIndex(), m = XRHandJointID.MiddleProximal.ToIndex(),
                ix = XRHandJointID.IndexProximal.ToIndex(), l = XRHandJointID.LittleProximal.ToIndex();
            if (!known[w] || !known[m] || !known[ix] || !known[l]) return;
            Quaternion now = Frame(at[w], at[m], at[ix], at[l], left);
            Quaternion rest = Frame(Bind(XRHandJointID.Wrist), Bind(XRHandJointID.MiddleProximal), Bind(XRHandJointID.IndexProximal), Bind(XRHandJointID.LittleProximal), left);
            Quaternion turn = now * Quaternion.Inverse(rest);
            float size = bindLength > 1e-5f ? Vector3.Distance(at[w], at[m]) / bindLength : 1f;
            Vector3 parentScale = Root.parent != null ? Root.parent.lossyScale : Vector3.one;
            Root.localScale = new Vector3(size / Mathf.Max(1e-6f, parentScale.x), size / Mathf.Max(1e-6f, parentScale.y), size / Mathf.Max(1e-6f, parentScale.z));
            Root.rotation = turn;
            Root.position = at[w] - turn * (Bind(XRHandJointID.Wrist) * size);
            foreach (var finger in Fingers)
                for (int k = 0; k + 1 < finger.Length; k++)
                {
                    int a = finger[k].ToIndex(), b = finger[k + 1].ToIndex();
                    if (!known[a] || !known[b]) break;
                    var bone = bones[a];
                    Vector3 modelDir = bones[b].position - bone.position, wantDir = at[b] - at[a];
                    if (modelDir.sqrMagnitude < 1e-10f || wantDir.sqrMagnitude < 1e-10f) continue;
                    bone.rotation = Quaternion.FromToRotation(modelDir, wantDir) * bone.rotation;
                }
        }

        public void Show(bool on)
        {
            if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
        }
    }
}
