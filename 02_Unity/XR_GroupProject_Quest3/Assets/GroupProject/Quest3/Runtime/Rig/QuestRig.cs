using Unity.XR.CoreUtils;
using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // The shared XR Origin made into the Quest's rig
    [DefaultExecutionOrder(-60)]
    public sealed class QuestRig : MonoBehaviour
    {
        [SerializeField] XROrigin origin;
        [SerializeField] Transform leftController, rightController;
        [SerializeField] Transform questRoom;
        [SerializeField] GameObject leftModelPrefab, rightModelPrefab;
        [Tooltip("Fine adjustment of the controller models against the controllers, if they look offset in the headset.")]
        [SerializeField] Vector3 modelPositionAdjust;
        [SerializeField] Vector3 modelRotationAdjust;

        public static QuestRig Instance { get; private set; }
        public XROrigin Origin => origin;
        // The Camera Offset
        public Transform TrackingSpace => origin != null && origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : transform;
        // The Quest's own tracking space in the scene
        public Transform QuestRoom => questRoom != null ? questRoom : TrackingSpace;

        public void Setup(XROrigin xrOrigin, Transform left, Transform right, GameObject leftModel, GameObject rightModel)
        {
            origin = xrOrigin;
            leftController = left;
            rightController = right;
            leftModelPrefab = leftModel;
            rightModelPrefab = rightModel;
        }

        void Awake() => Build();

        bool built;

        // Makes the rig
        public void Build()
        {
            Instance = this;
            if (built) return;
            built = true;
            if (origin == null) origin = GetComponent<XROrigin>();
            HeadsetLinkStatus.Active = true;        // the Quest version is on
            MakeQuestRoom();
            HideViveModels();
            DrawQuestControllers();
            var cam = origin != null ? origin.Camera : Camera.main;
            Need<QuestCameraFeed>(gameObject);
            Need<QuestPassthrough>(gameObject).Setup(cam);
            Need<QuestHands>(gameObject).Setup(QuestRoom);
            Need<QuestPanelPointer>(gameObject).Setup(leftController, rightController);
            Need<QuestStatus>(gameObject);
            Need<HeadsetMenuPanel>(gameObject).Setup(cam, QuestRoom, leftController, rightController);
            Need<QuestPanelHands>(gameObject).Setup(QuestRoom);
            Need<QuestWearerView>(gameObject).Setup(cam);
            Need<QuestHandsLog>(gameObject);
            Need<QuestBoundary>(gameObject);
            Need<QuestRecentre>(gameObject);
            if (leftController != null && leftController.GetComponentInChildren<QuestControllerHelp>(true) == null) QuestControllerHelp.Attach(leftController, true);
            if (rightController != null && rightController.GetComponentInChildren<QuestControllerHelp>(true) == null) QuestControllerHelp.Attach(rightController, false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        readonly System.Collections.Generic.List<Renderer> modelRenderers = new System.Collections.Generic.List<Renderer>();
        bool modelsShown = true;

        // Whether the Touch Plus models are drawn
        public bool ModelsShown => modelsShown;
        public const int ModelLayer = 5;

        public void ShowModels(bool show)
        {
            if (show == modelsShown) return;
            modelsShown = show;
            foreach (var r in modelRenderers) if (r != null) r.enabled = show;
        }

        static T Need<T>(GameObject on) where T : Component => on.GetComponent<T>() ?? on.AddComponent<T>();

        // A pose in the Quest's tracking space, in the scene
        public Pose QuestToScene(Pose p)
        {
            var t = QuestRoom;
            return new Pose(t.TransformPoint(p.position), t.rotation * p.rotation);
        }

        public void SetLink(Pose questRoomInSteamVr)
        {
            QuestRoom.localPosition = questRoomInSteamVr.position;
            QuestRoom.localRotation = questRoomInSteamVr.rotation;
        }

        public Pose Link => new Pose(QuestRoom.localPosition, QuestRoom.localRotation);

        // "Quest Room" under the Camera Offset, holding what the Quest tracks
        void MakeQuestRoom()
        {
            var space = TrackingSpace;
            if (questRoom == null)
            {
                var found = space.Find("Quest Room");
                questRoom = found != null ? found : new GameObject("Quest Room").transform;
                questRoom.SetParent(space, false);
            }
            var cam = origin != null && origin.Camera != null ? origin.Camera.transform : null;
            var children = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in space) children.Add(c);
            foreach (var child in children)
            {
                if (child == questRoom || child.name == "Real Room") continue;
                if (child == cam || child == leftController || child == rightController || child.name.Contains("Stabilized"))
                    child.SetParent(questRoom, false);
            }
        }

        void HideViveModels()
        {
            foreach (var m in GetComponentsInChildren<ViveControllerModel>(true)) m.gameObject.SetActive(false);
        }

        void DrawQuestControllers()
        {
            Draw(leftController, leftModelPrefab, "Quest Controller Left");
            Draw(rightController, rightModelPrefab, "Quest Controller Right");
        }

        void Draw(Transform controller, GameObject prefab, string name)
        {
            if (controller == null) return;
            if (prefab == null)
            {
                foreach (var r in controller.GetComponentsInChildren<Renderer>(true))
                    if (!(r is LineRenderer) && r.GetComponentInParent<QuestControllerHelp>() == null)
                    {
                        r.enabled = modelsShown;
                        r.gameObject.layer = ModelLayer;
                        modelRenderers.Add(r);
                    }
                return;
            }
            if (controller.Find(name) != null) return;
            var model = Instantiate(prefab, controller, false);
            model.name = name;
            model.transform.localPosition = modelPositionAdjust;
            model.transform.localRotation = Quaternion.Euler(modelRotationAdjust);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ModelLayer;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = modelsShown;
                modelRenderers.Add(r);
            }
        }
    }
}
