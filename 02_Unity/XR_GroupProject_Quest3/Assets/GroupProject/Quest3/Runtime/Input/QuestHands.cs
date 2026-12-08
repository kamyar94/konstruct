using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace XRE.GroupProject.Quest3
{
    // The trainee's bare hands from the Quest
    [DefaultExecutionOrder(-40)]
    public sealed class QuestHands : MonoBehaviour
    {
        [SerializeField] Transform trackingSpace;
        [Tooltip("Meta's hand models (OpenXRLeftHand / OpenXRRightHand), drawn on the hands in the virtual room.")]
        [SerializeField] GameObject leftHandModel, rightHandModel;
        public const string MetaHands = "Packages/com.meta.xr.sdk.core/Meshes/HandTracking/";

        public static QuestHands Instance { get; private set; }

        // "off", "waiting", or "on"
        public string State { get; private set; } = "off";
        public string Message { get; private set; } = "Hands are off.";
        public int Seen { get; private set; }

        XRHandSubsystem subsystem;
        static readonly List<XRHandSubsystem> found = new List<XRHandSubsystem>();
        readonly Vector3[] palm = new Vector3[2];
        readonly bool[] tracked = new bool[2];

        public void Setup(Transform space) => trackingSpace = space;

        public void SetHandModels(GameObject left, GameObject right)
        {
            leftHandModel = left;
            rightHandModel = right;
        }

        QuestHandMesh[] meshes;
        Material skin;
        readonly Vector3[] jointAt = new Vector3[XRHandJointID.EndMarker.ToIndex()];
        readonly bool[] jointKnown = new bool[XRHandJointID.EndMarker.ToIndex()];

        public QuestHandMesh[] Meshes => meshes;

        // Meta's hand models
        bool MakeMeshes()
        {
#if UNITY_EDITOR
            if (leftHandModel == null) leftHandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(MetaHands + "OpenXRLeftHand.fbx");
            if (rightHandModel == null) rightHandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(MetaHands + "OpenXRRightHand.fbx");
#endif
            if (leftHandModel == null || rightHandModel == null) return false;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            skin = new Material(shader) { name = "Quest Hands" };
            var tone = new Color(0.78f, 0.80f, 0.84f);
            if (skin.HasProperty("_BaseColor")) skin.SetColor("_BaseColor", tone);
            skin.color = tone;
            var parent = new GameObject("Quest Hands").transform;
            parent.SetParent(transform, false);
            var l = new QuestHandMesh(leftHandModel, parent, true, skin);
            var r = new QuestHandMesh(rightHandModel, parent, false, skin);
            foreach (var t in parent.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HandLayer;
            if (!l.Complete || !r.Complete)
            {
                Debug.Log("[XRE] Hands: Meta's hand models lack some joints; the hands are drawn as dots.");
                Destroy(parent.gameObject);
                return false;
            }
            meshes = new[] { l, r };
            return true;
        }

        void Awake()
        {
            Instance = this;
            HandHeldObjects.HandSource = Hand;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (HandHeldObjects.HandSource == (HandHeldObjects.HandProvider)Hand) HandHeldObjects.HandSource = null;
            if (dotMaterial != null) { if (Application.isPlaying) Destroy(dotMaterial); else DestroyImmediate(dotMaterial); }
            if (skin != null) { if (Application.isPlaying) Destroy(skin); else DestroyImmediate(skin); }
        }

        static readonly List<InputDevice> controllers = new List<InputDevice>();

        public static bool ControllerTracked(bool left)
        {
            controllers.Clear();
            var side = left ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | side, controllers);
            foreach (var d in controllers)
                if (d.isValid && d.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t) return true;
            return false;
        }

        public bool Hand(bool left, out Vector3 position)
        {
            int i = left ? 0 : 1;
            position = palm[i];
            return tracked[i];
        }

        // The hand tracking subsystem runs
        public bool SubsystemRunning => subsystem != null && subsystem.running;

        // For tests without a headset
        public static System.Func<bool, XRHandJointID, Vector3?> Simulated;

        // Makes this the hands everything reads
        public void MakeCurrent() => Instance = this;

        public bool RawTracked(bool left)
        {
            if (Simulated != null) return Simulated(left, XRHandJointID.Wrist).HasValue;
            if (subsystem == null || !subsystem.running) return false;
            return (left ? subsystem.leftHand : subsystem.rightHand).isTracked;
        }

        public bool Tracked(bool left) => Simulated != null ? Simulated(left, XRHandJointID.Wrist).HasValue : tracked[left ? 0 : 1];

        public bool JointInScene(bool left, XRHandJointID joint, out Vector3 position)
        {
            position = default;
            if (Simulated != null)
            {
                var given = Simulated(left, joint);
                if (given.HasValue) position = given.Value;
                return given.HasValue;
            }
            if (!Tracked(left) || subsystem == null || !subsystem.running) return false;
            var hand = left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked || !hand.GetJoint(joint).TryGetPose(out Pose p)) return false;
            position = trackingSpace != null ? trackingSpace.TransformPoint(p.position) : p.position;
            return true;
        }

        public bool HandInTracking(bool left, out Vector3 position)
        {
            position = default;
            if (subsystem == null || !subsystem.running) return false;
            var hand = left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked || !hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose p)) return false;
            position = p.position;
            return true;
        }

        const float JointDot = 0.009f;
        Transform[,] dots;
        Material dotMaterial;

        bool meshesTried;

        public const int HandLayer = 5;

        void DrawHands()
        {
            bool virtualRoom = true;
            int joints = XRHandJointID.EndMarker.ToIndex();
            if (!meshesTried && Application.isPlaying)
            {
                meshesTried = true;
                MakeMeshes();
            }
            if (meshes != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    bool show = virtualRoom && tracked[i] && subsystem != null && subsystem.running;
                    if (show)
                    {
                        var hand = i == 0 ? subsystem.leftHand : subsystem.rightHand;
                        for (int j = 0; j < joints; j++)
                        {
                            jointKnown[j] = hand.GetJoint(XRHandJointIDUtility.FromIndex(j)).TryGetPose(out Pose q);
                            if (jointKnown[j]) jointAt[j] = trackingSpace != null ? trackingSpace.TransformPoint(q.position) : q.position;
                        }
                        meshes[i].Pose(jointAt, jointKnown);
                    }
                    meshes[i].Show(show);
                }
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                bool show = virtualRoom && tracked[i] && subsystem != null && subsystem.running;
                if (!show && dots == null) continue;
                if (dots == null) MakeDots(joints);
                var hand = i == 0 ? subsystem?.leftHand : subsystem?.rightHand;
                for (int j = 0; j < joints; j++)
                {
                    var dot = dots[i, j];
                    Pose q = default;
                    bool on = show && hand.HasValue && hand.Value.GetJoint(XRHandJointIDUtility.FromIndex(j)).TryGetPose(out q);
                    if (on) dot.position = trackingSpace != null ? trackingSpace.TransformPoint(q.position) : q.position;
                    if (dot.gameObject.activeSelf != on) dot.gameObject.SetActive(on);
                }
            }
        }

        void MakeDots(int joints)
        {
            dots = new Transform[2, joints];
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            dotMaterial = new Material(shader);
            var skin = new Color(0.85f, 0.88f, 0.92f);
            if (dotMaterial.HasProperty("_BaseColor")) dotMaterial.SetColor("_BaseColor", skin);
            dotMaterial.color = skin;
            var parent = new GameObject("Hand Joints").transform;
            parent.SetParent(transform, false);
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < joints; j++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = (i == 0 ? "Left " : "Right ") + XRHandJointIDUtility.FromIndex(j);
                    if (Application.isPlaying) Destroy(go.GetComponent<Collider>()); else DestroyImmediate(go.GetComponent<Collider>());
                    go.transform.SetParent(parent, false);
                    go.layer = HandLayer;
                    go.transform.localScale = Vector3.one * JointDot;
                    go.GetComponent<MeshRenderer>().sharedMaterial = dotMaterial;
                    go.SetActive(false);
                    dots[i, j] = go.transform;
                }
        }

        void LateUpdate() => DrawHands();

        void Update()
        {
            if (subsystem == null || !subsystem.running)
            {
                found.Clear();
                SubsystemManager.GetSubsystems(found);
                subsystem = null;
                foreach (var s in found)
                    if (s.running) { subsystem = s; break; }
            }
            Seen = 0;
            for (int i = 0; i < 2; i++)
            {
                tracked[i] = HandInTracking(i == 0, out Vector3 p) && !ControllerTracked(i == 0);
                if (!tracked[i]) continue;
                palm[i] = trackingSpace != null ? trackingSpace.TransformPoint(p) : p;
                Seen++;
            }
            if (subsystem == null)
            {
                State = "off";
                Message = "Hands need the OpenXR feature \"Hand Tracking Subsystem\" (Windows), and hand tracking on in the Quest.";
            }
            else if (Seen == 0)
            {
                State = "waiting";
                Message = "Set the controllers down and hold the hands in view.";
            }
            else
            {
                State = "on";
                Message = Seen == 2 ? "Both hands are followed." : "One hand is followed.";
            }
        }
    }
}
