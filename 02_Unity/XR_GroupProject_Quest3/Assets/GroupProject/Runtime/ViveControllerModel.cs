using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace XRE.GroupProject
{
    // Shows the Vive controller model read from the local SteamVR install at the grip pose
    public sealed class ViveControllerModel : MonoBehaviour
    {
        [SerializeField] bool leftHand;
        [SerializeField] Material material;
        [Tooltip("SteamVR render model whose 'grip' component defines the OpenXR grip pose.")]
        [SerializeField] string modelName = "vr_controller_vive_1_5";
        [Tooltip("Fine adjustment of the model against the grip pose, if it looks offset in the headset.")]
        [SerializeField] Vector3 positionAdjust;
        [SerializeField] Vector3 rotationAdjust;

        static readonly Vector3 GripOrigin = new Vector3(0f, -0.015f, 0.097f);
        const float GripPitch = 5.037f;

        static readonly Vector3 TriggerAt = new Vector3(0f, -0.028f, 0.044f);
        static readonly Vector3 TrackpadAt = new Vector3(0f, 0.013f, 0.049f);
        static readonly Vector3 MenuAt = new Vector3(0f, 0.016f, 0.08f);
        static readonly Vector3 GripAt = new Vector3(0.02f, -0.001f, 0.009f);

        static Mesh sharedMesh;
        static Texture2D sharedTexture;

        // Button help
        public static bool HelpOn = true;
        public static bool ShowGuide = true;

        InputAction trackedAction;
        GameObject model;
        GameObject guide;
        Transform[] labels = new Transform[0];

        public string Status { get; private set; } = "Not loaded";
        public bool LeftHand => leftHand;
        public bool IsTracked => trackedAction != null && trackedAction.controls.Count > 0 && trackedAction.IsPressed();

        void Awake()
        {
            string hand = leftHand ? "{LeftHand}" : "{RightHand}";
            var driver = gameObject.AddComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(new InputAction(binding: $"<XRController>{hand}/devicePosition", expectedControlType: "Vector3"));
            driver.rotationInput = new InputActionProperty(new InputAction(binding: $"<XRController>{hand}/deviceRotation", expectedControlType: "Quaternion"));
            driver.positionInput.action.Enable();
            driver.rotationInput.action.Enable();
            trackedAction = new InputAction(binding: $"<XRController>{hand}/isTracked", type: InputActionType.PassThrough);
            trackedAction.Enable();
        }

        void OnDestroy() => trackedAction?.Dispose();

        bool trackedOnce;
        Vector3 lastPosition;
        Quaternion lastRotation = Quaternion.identity;

        // An untracked controller would otherwise sit at the rig origin on the floor
        void Update()
        {
            bool tracked = IsTracked;
            var driver = GetComponent<TrackedPoseDriver>();
            bool hold = !tracked && trackedOnce && HandsOnlyMode.Active;
            if (driver != null && driver.enabled == hold) driver.enabled = !hold;
            if (tracked)
            {
                trackedOnce = true;
                lastPosition = transform.localPosition;
                lastRotation = transform.localRotation;
            }
            else if (hold) transform.SetLocalPositionAndRotation(lastPosition, lastRotation);
            bool drawn = tracked || hold;
            if (model != null && model.activeSelf != drawn) model.SetActive(drawn);
            bool help = tracked && HelpOn && ShowGuide && !HandsOnlyMode.Active;
            if (guide != null && guide.activeSelf != help) guide.SetActive(help);
            var cam = Camera.main;
            if (guide != null && guide.activeSelf && cam != null)
                foreach (var l in labels) l.rotation = Quaternion.LookRotation(l.position - cam.transform.position, cam.transform.up);
        }

        void BuildGuide()
        {
            guide = new GameObject("Button Help");
            guide.transform.SetParent(transform, false);
            float side = leftHand ? -1f : 1f;
            var line = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.85f, 0.88f, 0.92f, 0.9f) };
            labels = new[]
            {
                Callout("Menu: main menu", MenuAt, new Vector3(0.11f * side, 0.075f, 0.06f), side, line),
                Callout("Trackpad: teleport", TrackpadAt, new Vector3(0.11f * side, 0.045f, 0.05f), side, line),
                Callout("Grip: grab", new Vector3(GripAt.x * side, GripAt.y, GripAt.z), new Vector3(0.11f * side, 0.005f, 0.02f), side, line),
                Callout("Trigger: select", TriggerAt, new Vector3(0.11f * side, -0.035f, 0.05f), side, line),
            };
        }

        Transform Callout(string text, Vector3 button, Vector3 at, float side, Material lineMaterial)
        {
            const float width = 300f, height = 58f, scale = 0.00035f;
            var go = new GameObject(text, typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(guide.transform, false);
            rt.localPosition = at;
            rt.sizeDelta = new Vector2(width, height);
            rt.localScale = Vector3.one * scale;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var box = new GameObject("Box", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            box.SetParent(rt, false);
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = box.offsetMax = Vector2.zero;
            box.GetComponent<UnityEngine.UI.Image>().color = new Color(0.07f, 0.09f, 0.12f, 0.88f);
            var t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(rt, false);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(10, 4);
            t.rectTransform.offsetMax = new Vector2(-10, -4);
            t.text = text;
            t.fontSize = 26;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.96f, 0.86f, 0.5f);
            var lr = new GameObject("Callout Line").AddComponent<LineRenderer>();
            lr.transform.SetParent(guide.transform, false);
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, button);
            lr.SetPosition(1, at - new Vector3(side * width * scale * 0.5f, 0f, 0f));
            lr.startWidth = lr.endWidth = 0.0015f;
            lr.sharedMaterial = lineMaterial;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return rt;
        }

        void Start()
        {
            try
            {
                string dir = Path.Combine(SteamVrRoot() ?? "", "resources", "rendermodels", modelName);
                if (sharedMesh == null) sharedMesh = LoadObj(Path.Combine(dir, modelName + ".obj"));
                if (sharedTexture == null)
                {
                    string png = Path.Combine(dir, "onepointfive_texture.png");
                    if (File.Exists(png))
                    {
                        sharedTexture = new Texture2D(2, 2);
                        sharedTexture.LoadImage(File.ReadAllBytes(png));
                    }
                }
                model = new GameObject("Model");
                model.transform.SetParent(transform, false);
                model.transform.localPosition = positionAdjust;
                model.transform.localRotation = Quaternion.Euler(rotationAdjust);
                model.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
                var r = model.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (sharedTexture != null)
                {
                    var block = new MaterialPropertyBlock();
                    block.SetTexture("_BaseMap", sharedTexture);
                    r.SetPropertyBlock(block);
                }
                Status = "Loaded from " + dir;
                BuildGuide();
            }
            catch (Exception e)
            {
                Status = "Vive model not loaded (" + e.Message + ")";
                Debug.LogWarning("[XRE] " + Status);
            }
        }

        static string SteamVrRoot()
        {
            string paths = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "openvr", "openvrpaths.vrpath");
            if (!File.Exists(paths)) return null;
            var m = Regex.Match(File.ReadAllText(paths), "\"runtime\"\\s*:\\s*\\[\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value.Replace("\\\\", "\\") : null;
        }

        static Mesh LoadObj(string path)
        {
            var inv = CultureInfo.InvariantCulture;
            var v = new List<Vector3>();
            var vt = new List<Vector2>();
            var vn = new List<Vector3>();
            var pos = new List<Vector3>();
            var uv = new List<Vector2>();
            var nrm = new List<Vector3>();
            var tri = new List<int>();
            Quaternion unpitch = Quaternion.AngleAxis(-GripPitch, Vector3.right);
            Vector3 ToGrip(Vector3 p) { p = unpitch * (p - GripOrigin); return new Vector3(p.x, p.y, -p.z); }
            Vector3 DirToGrip(Vector3 d) { d = unpitch * d; return new Vector3(d.x, d.y, -d.z); }

            foreach (string raw in File.ReadLines(path))
            {
                string[] s = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (s.Length == 0) continue;
                switch (s[0])
                {
                    case "v": v.Add(new Vector3(float.Parse(s[1], inv), float.Parse(s[2], inv), float.Parse(s[3], inv))); break;
                    case "vt": vt.Add(new Vector2(float.Parse(s[1], inv), float.Parse(s[2], inv))); break;
                    case "vn": vn.Add(new Vector3(float.Parse(s[1], inv), float.Parse(s[2], inv), float.Parse(s[3], inv))); break;
                    case "f":
                        int first = pos.Count;
                        for (int i = 1; i < s.Length; i++)
                        {
                            string[] idx = s[i].Split('/');
                            pos.Add(ToGrip(v[int.Parse(idx[0], inv) - 1]));
                            uv.Add(idx.Length > 1 && idx[1].Length > 0 ? vt[int.Parse(idx[1], inv) - 1] : Vector2.zero);
                            nrm.Add(idx.Length > 2 && idx[2].Length > 0 ? DirToGrip(vn[int.Parse(idx[2], inv) - 1]) : Vector3.up);
                        }
                        int corners = s.Length - 1;
                        for (int i = 1; i < corners - 1; i++)
                        {
                            tri.Add(first);
                            tri.Add(first + i + 1);
                            tri.Add(first + i);
                        }
                        break;
                }
            }
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos);
            mesh.SetUVs(0, uv);
            mesh.SetNormals(nrm);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
