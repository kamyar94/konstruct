using Meta.XR;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using XRE.GroupProject.EditorTools;
using XRE.GroupProject.Quest3.EditorTools;

namespace XRE.GroupProject.Quest3.Tests
{
    // The Quest 3 build's own parts
    public class Quest3BuildTests
    {
        // Meta's WorldToViewportPoint, written out from its code
        static Vector2 MetaViewport(PassthroughCameraAccess.CameraIntrinsics lens, Vector2Int size, Vector3 p)
        {
            var pp = new Vector2(lens.PrincipalPoint.x, lens.SensorResolution.y - lens.PrincipalPoint.y);
            var sensor = new Vector2(p.x / p.z * lens.FocalLength.x + pp.x, p.y / p.z * lens.FocalLength.y + pp.y);
            Vector2 res = lens.SensorResolution;
            Vector2 scale = new Vector2(size.x / res.x, size.y / res.y);
            scale /= Mathf.Max(scale.x, scale.y);
            var crop = new Rect(res.x * (1f - scale.x) * 0.5f, res.y * (1f - scale.y) * 0.5f, res.x * scale.x, res.y * scale.y);
            return new Vector2((sensor.x - crop.x) / crop.width, (sensor.y - crop.y) / crop.height);
        }

        [Test]
        public void TheFeedsLensProjectsAsMetasCameraModel()
        {
            var lens = new PassthroughCameraAccess.CameraIntrinsics
            {
                FocalLength = new Vector2(1167.72f, 1167.72f), PrincipalPoint = new Vector2(865.31f, 863.43f), SensorResolution = new Vector2Int(1728, 1728),
            };
            var size = new Vector2Int(1280, 960);
            QuestCameraFeed.Lens(lens, size, out float fx, out float fy, out float cx, out float cy);
            Assert.AreEqual(864.98f, fx, 0.05f, "the focal length of the 21:54 pictures");
            foreach (var p in new[] { new Vector3(0.1f, 0.05f, 1f), new Vector3(-0.6f, 0.4f, 2.5f), new Vector3(0.3f, -0.2f, 0.7f) })
            {
                Vector2 vp = MetaViewport(lens, size, p);
                var meta = new Vector2(vp.x * size.x - 0.5f, (1f - vp.y) * size.y - 0.5f);   // upright picture, y down
                var mine = new Vector2(fx * p.x / p.z + cx, fy * -p.y / p.z + cy);            // OpenCV camera
                Assert.Less((meta - mine).magnitude, 1e-3f, $"point {p}");
            }
        }

        [Test]
        public void TheQuestSceneIsSavedInTheQuestFolderAndTheOthersStayWhereTheyWere()
        {
            Assert.AreEqual("Assets/GroupProject/Quest3/Scenes/ITE_Quest.unity", IteSceneQuest.Quest.ScenePath);
            Assert.AreEqual(IteScene.Kind.VR, IteSceneQuest.Quest.Kind, "the main menu comes up as in ITE_Final_VR");
            Assert.AreEqual("Assets/GroupProject/Scenes/ITE_Final_VR.unity", IteScenes.VR.ScenePath);
            Assert.AreEqual("Assets/GroupProject/Scenes/ITE_Final_AR.unity", IteScenes.AR.ScenePath);
            CollectionAssert.DoesNotContain(IteScenes.All, IteSceneQuest.Quest, "Build All Three Scenes stays the VIVE set's three");
        }

        [Test]
        public void TheRigMakesItsPartsAndHidesTheViveModels()
        {
            var root = new GameObject("XR Origin test");
            try
            {
                var offset = new GameObject("Camera Offset");
                offset.transform.SetParent(root.transform, false);
                var cam = new GameObject("Main Camera", typeof(Camera));
                cam.transform.SetParent(offset.transform, false);
                var vive = new GameObject("Vive Controller Left");
                vive.transform.SetParent(offset.transform, false);
                vive.AddComponent<ViveControllerModel>();
                root.SetActive(false);
                var origin = root.AddComponent<XROrigin>();
                origin.CameraFloorOffsetObject = offset;
                origin.Camera = cam.GetComponent<Camera>();
                var rig = root.AddComponent<QuestRig>();
                rig.Setup(origin, null, null, null, null);
                root.SetActive(true);
                rig.Build();                            // edit mode calls no Awake

                Assert.IsFalse(vive.activeSelf, "the Vive wand model is hidden");
                Assert.IsNotNull(root.GetComponent<QuestCameraFeed>());
                Assert.IsNotNull(root.GetComponent<QuestPassthrough>());
                Assert.IsNotNull(root.GetComponent<QuestHands>());
                Assert.IsNotNull(root.GetComponent<QuestPanelPointer>());
                Assert.IsNotNull(root.GetComponent<QuestStatus>());
                Assert.IsNotNull(root.GetComponent<HeadsetMenuPanel>(), "the setup menu's host in the headset");
                Assert.IsNotNull(root.GetComponent<QuestPanelHands>(), "bare hands on the training panel");
                Assert.IsNotNull(root.GetComponent<QuestWearerView>(), "the wearer sees the Quest's hands, not the avatar");
                Assert.IsNotNull(root.GetComponent<QuestHandsLog>(), "the hands log");
                Assert.IsNotNull(root.GetComponent<QuestBoundary>(), "the boundary follows the real room");
                cam.GetComponent<Camera>().cullingMask = ~0;
                root.GetComponent<QuestWearerView>().KeepSelfAvatarOut();
                Assert.AreEqual(~0 & ~(1 << QuestWearerView.SelfLayer), cam.GetComponent<Camera>().cullingMask,
                    "the headset's camera leaves only the self-avatar's layer out");
                Assert.IsTrue(HeadsetLinkStatus.Active, "the rig turns the Quest version on for the menu and the panel");
                Assert.AreSame(offset.transform, rig.TrackingSpace);
                Assert.AreEqual("Quest Room", rig.QuestRoom.name);
                Assert.AreSame(offset.transform, rig.QuestRoom.parent, "the Quest Room sits under the Camera Offset");
                Assert.AreSame(rig.QuestRoom, cam.transform.parent, "the Quest's camera moved into the Quest Room");
                Assert.AreSame(offset.transform, vive.transform.parent, "SteamVR-placed things stay under the Camera Offset");
                Assert.AreEqual("off", root.GetComponent<QuestCameraFeed>().State, "the camera stays off until someone asks for it");
                var p = rig.QuestToScene(new Pose(new Vector3(1, 2, 3), Quaternion.identity));
                Assert.AreEqual(new Vector3(1, 2, 3), p.position, "no link: the Quest's room is the Camera Offset's");
                rig.SetLink(new Pose(new Vector3(0.5f, 0f, -1f), Quaternion.Euler(0, 90, 0)));
                p = rig.QuestToScene(new Pose(new Vector3(1, 0, 0), Quaternion.identity));
                Assert.Less((p.position - new Vector3(0.5f, 0f, -2f)).magnitude, 1e-5f, "the link moves the Quest's room as a whole");
            }
            finally
            {
                HeadsetLinkStatus.Active = false;
                Object.DestroyImmediate(root);
                foreach (var s in Object.FindObjectsByType<UnityEngine.XR.ARFoundation.ARSession>(FindObjectsSortMode.None)) Object.DestroyImmediate(s.gameObject);
            }
        }

        [Test]
        public void MetasHandModelsHaveEveryJointAndFollowTheHand()
        {
            var parent = new GameObject("Hands test").transform;
            try
            {
                foreach (bool left in new[] { true, false })
                {
                    var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(QuestHands.MetaHands + (left ? "OpenXRLeftHand.fbx" : "OpenXRRightHand.fbx"));
                    Assert.IsNotNull(model, "Meta's hand model is in the package");
                    var mesh = new QuestHandMesh(model, parent, left, null);
                    Assert.IsTrue(mesh.Complete, "every XRHand_ joint is a bone");
                    int n = XRHandJointID.EndMarker.ToIndex();
                    var at = new Vector3[n];
                    var known = new bool[n];
                    var turn = Quaternion.Euler(0f, 90f, 0f);
                    var offset = new Vector3(0.1f, 1.2f, 0.2f);
                    for (int i = 0; i < n; i++)
                    {
                        var bone = mesh.Root.GetComponentsInChildren<Transform>(true);
                        string name = "XRHand_" + XRHandJointIDUtility.FromIndex(i);
                        foreach (var b in bone) if (b.name == name) { at[i] = offset + turn * (b.position * 1.1f); known[i] = true; }
                    }
                    mesh.Pose(at, known);
                    int w = XRHandJointID.Wrist.ToIndex(), tip = XRHandJointID.IndexTip.ToIndex();
                    Transform wrist = null, indexTip = null;
                    foreach (var b in mesh.Root.GetComponentsInChildren<Transform>(true))
                    {
                        if (b.name == "XRHand_Wrist") wrist = b;
                        if (b.name == "XRHand_IndexTip") indexTip = b;
                    }
                    Assert.Less(Vector3.Distance(wrist.position, at[w]), 0.002f, "the wrist is on the wrist");
                    Assert.Less(Vector3.Distance(indexTip.position, at[tip]), 0.01f, "the index tip reaches the index tip");
                }
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [Test]
        public void MetasTouchPlusModelIsTheSizeOfAController()
        {
            foreach (string side in new[] { "Left", "Right" })
            {
                var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Meshes/MetaQuestTouchPlus/MetaQuestTouchPlus_" + side + ".fbx");
                Assert.IsNotNull(model, side);
                var go = Object.Instantiate(model);
                try
                {
                    var b = new Bounds();
                    bool any = false;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                    }
                    Assert.IsTrue(any, side + " has renderers");
                    float size = b.size.magnitude;
                    Debug.Log($"[Quest3BuildTests] Touch Plus {side}: bounds {b.size.x:0.000} x {b.size.y:0.000} x {b.size.z:0.000} m, centre {b.center}");
                    Assert.That(size, Is.InRange(0.08f, 0.35f), side + " Touch Plus is about a hand's size, not " + size + " m");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void TouchPlusModelsAreDrawnInTheVirtualRoomOnly()
        {
            var root = new GameObject("XR Origin test");
            var prefab = new GameObject("Touch Plus", typeof(MeshFilter), typeof(MeshRenderer));
            try
            {
                var offset = new GameObject("Camera Offset");
                offset.transform.SetParent(root.transform, false);
                var cam = new GameObject("Main Camera", typeof(Camera));
                cam.transform.SetParent(offset.transform, false);
                var left = new GameObject("Left Controller").transform;
                var right = new GameObject("Right Controller").transform;
                left.SetParent(offset.transform, false);
                right.SetParent(offset.transform, false);
                root.SetActive(false);
                var origin = root.AddComponent<XROrigin>();
                origin.CameraFloorOffsetObject = offset;
                origin.Camera = cam.GetComponent<Camera>();
                var rig = root.AddComponent<QuestRig>();
                rig.Setup(origin, left, right, prefab, prefab);
                root.SetActive(true);
                rig.Build();
                var model = right.Find("Quest Controller Right");
                Assert.IsNotNull(model, "the Touch Plus model is on the right controller");
                Assert.IsTrue(model.GetComponent<MeshRenderer>().enabled, "drawn");
                Assert.AreEqual(QuestRig.ModelLayer, model.gameObject.layer, "on the layer the headset draws with the setup menu up too");
                rig.ShowModels(false);                  // passthrough on
                Assert.IsFalse(model.GetComponent<MeshRenderer>().enabled);
                Assert.IsFalse(left.Find("Quest Controller Left").GetComponent<MeshRenderer>().enabled);
                rig.ShowModels(true);
                Assert.IsTrue(model.GetComponent<MeshRenderer>().enabled);
            }
            finally
            {
                HeadsetLinkStatus.Active = false;
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(prefab);
                foreach (var s in Object.FindObjectsByType<UnityEngine.XR.ARFoundation.ARSession>(FindObjectsSortMode.None)) Object.DestroyImmediate(s.gameObject);
            }
        }
    }
}
