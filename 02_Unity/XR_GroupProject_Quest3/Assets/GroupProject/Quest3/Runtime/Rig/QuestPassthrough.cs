using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace XRE.GroupProject.Quest3
{
    [DefaultExecutionOrder(-50)]
    public sealed class QuestPassthrough : MonoBehaviour
    {
        [SerializeField] Camera xrCamera;
        [SerializeField] bool onAtStart = true;

        public static QuestPassthrough Instance { get; private set; }

        public bool On { get; private set; }
        // "off", "starting", "on", or "not available"
        public string State { get; private set; } = "off";
        public string Message { get; private set; } = "The real room is off.";

        ARCameraManager cameraManager;
        CameraClearFlags drawnClear;
        Color drawnBackground;

        public void Setup(Camera cam) => xrCamera = cam;

        void Awake()
        {
            Instance = this;
            if (xrCamera == null) xrCamera = Camera.main;
            if (xrCamera == null) return;
            drawnClear = xrCamera.clearFlags;
            drawnBackground = xrCamera.backgroundColor;
            if (FindFirstObjectByType<ARSession>() == null) new GameObject("AR Session", typeof(ARSession));
            cameraManager = xrCamera.GetComponent<ARCameraManager>();
            if (cameraManager == null)
            {
                bool was = xrCamera.gameObject.activeSelf;
                cameraManager = xrCamera.gameObject.AddComponent<ARCameraManager>();
                cameraManager.enabled = false;
                xrCamera.gameObject.SetActive(was);
            }
        }

        void Start() => SetOn(onAtStart);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // Shows or hides the real room behind the drawing
        public void SetOn(bool on)
        {
            On = on;
            if (xrCamera == null || cameraManager == null) return;
            cameraManager.enabled = on;
            if (on)
            {
                xrCamera.clearFlags = CameraClearFlags.SolidColor;
                xrCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
            else
            {
                xrCamera.clearFlags = drawnClear;
                xrCamera.backgroundColor = drawnBackground;
            }
        }

        void Update()
        {
            if (cameraManager == null)
            {
                Report("not available", "No headset camera in the scene.");
                return;
            }
            if (!On)
            {
                Report("off", "The real room is off: the drawn room is shown.");
                return;
            }
            var sub = cameraManager.subsystem;
            if (sub == null)
                Report("not available", "The real room needs the OpenXR features \"Meta Quest: Session\" and \"Meta Quest: Camera (Passthrough)\" (Windows).");
            else if (!sub.running || ARSession.state < ARSessionState.SessionTracking)
                Report("starting", "The real room is starting. Over Link, \"Passthrough over Meta Quest Link\" must be on in the Link app.");
            else
                Report("on", "The real room is on.");
        }

        void Report(string state, string message)
        {
            State = state;
            Message = message;
        }
    }
}
