using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // The look of one pointer, a hand's or a controller's, the same on the setup menu and the training panels
    public sealed class PointerLook
    {
        public static readonly Color Accent = new Color32(0x4F, 0xD6, 0xFF, 0xFF);        // UiKit.Accent
        public static readonly Color OutlineColour = new Color(14f / 255f, 20f / 255f, 27f / 255f, 0.6f);
        public const float RayStartWidth = 0.0025f, RayEndWidth = 0.001f, StubMetres = 0.35f, FadeSeconds = 0.15f;
        public const float RayMinDegrees = 0.05f;
        public const float CursorPerMetre = 0.007f, CursorMin = 0.005f, CursorMax = 0.018f, InnerRatio = 0.7f;
        public const float PinchShrink = 0.65f, DotMax = 0.45f, OutlineMetres = 0.001f, PulseSeconds = 0.2f, PulseGrow = 1.6f;

        readonly bool controller, drawRay;
        readonly GameObject rayObject, cursor, ringObject, outlineObject, dotObject, pulseObject;
        readonly LineRenderer line;
        readonly Mesh ringMesh, outlineMesh, dotMesh, pulseMesh;
        readonly Material rayMaterial, ringMaterial, outlineMaterial, dotMaterial, pulseMaterial;
        float fade, pulseAge = -1f;

        public float Fade => fade;
        public bool CursorShown => cursor.activeSelf;
        public float RingRadius { get; private set; }
        public float DotRadius { get; private set; }
        public bool Cyan { get; private set; }
        public bool Pulsing => pulseObject.activeSelf;
        public Vector3 CursorAt => cursor.transform.position;
        // The ray's two ends as drawn
        public Vector3 RayFrom => line.GetPosition(0);
        public Vector3 RayTo => line.GetPosition(1);
        public bool RayShown => rayObject.activeSelf && line.enabled;
        // The ray's width at its end as drawn
        public float RayEndWidthNow => line.endWidth;

        public PointerLook(Transform parent, int layer, string name, bool isController, bool drawsRay = true)
        {
            controller = isController;
            drawRay = drawsRay;
            var sprites = Shader.Find("Sprites/Default");
            rayObject = new GameObject(name + " Ray") { layer = layer };
            rayObject.transform.SetParent(parent, false);
            line = rayObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = RayStartWidth;
            line.endWidth = RayEndWidth;
            line.numCapVertices = 2;
            rayMaterial = new Material(sprites);
            line.sharedMaterial = rayMaterial;
            line.enabled = false;

            cursor = new GameObject(name + " Cursor") { layer = layer };
            cursor.transform.SetParent(parent, false);
            outlineObject = Part("Outline", layer, out outlineMesh, out outlineMaterial, sprites, 0.0005f);
            ringObject = Part("Ring", layer, out ringMesh, out ringMaterial, sprites, 0f);
            dotObject = Part("Dot", layer, out dotMesh, out dotMaterial, sprites, -0.0005f);
            pulseObject = Part("Pulse", layer, out pulseMesh, out pulseMaterial, sprites, -0.0003f);
            outlineMaterial.color = OutlineColour;
            outlineMaterial.renderQueue = 3000;
            ringMaterial.renderQueue = dotMaterial.renderQueue = pulseMaterial.renderQueue = 3001;
            cursor.SetActive(false);
            pulseObject.SetActive(false);
            rayObject.SetActive(false);
        }

        // One flat part of the cursor, depth metres behind the ring
        GameObject Part(string name, int layer, out Mesh mesh, out Material material, Shader shader, float depth)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(cursor.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, depth);
            mesh = new Mesh { name = name };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(shader);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        // The cursor's outer radius for a hit this far from the eye
        public static float CursorRadius(float distance) => Mathf.Clamp(CursorPerMetre * distance, CursorMin, CursorMax);

        // A snapped cursor's centre on a control
        public static Vector2 SnapInside(Vector2 p, Rect control, float ringRadius)
        {
            if (control.Contains(p)) return p;
            float Axis(float v, float min, float max) =>
                max - min >= 2f * ringRadius ? Mathf.Clamp(v, min + ringRadius, max - ringRadius) : (min + max) * 0.5f;
            return new Vector2(Axis(p.x, control.xMin, control.xMax), Axis(p.y, control.yMin, control.yMax));
        }

        // One frame
        public void Frame(bool pointing, Vector3 from, Vector3 dir, bool onTarget, Vector3 hit, Vector3 normal, Vector3 eye,
                          float progress, bool locked, float dt)
        {
            fade = Mathf.MoveTowards(fade, pointing ? 1f : 0f, Mathf.Max(0f, dt) / FadeSeconds);
            if (fade <= 0f)
            {
                Hide();
                return;
            }
            progress = Mathf.Clamp01(progress);
            Vector3 end = onTarget ? hit : from + dir.normalized * StubMetres;
            if (rayObject.activeSelf != drawRay) rayObject.SetActive(drawRay);
            line.enabled = drawRay;
            line.SetPosition(0, from);
            line.SetPosition(1, end);
            line.startWidth = Mathf.Max(RayStartWidth, Vector3.Distance(eye, from) * Mathf.Tan(RayMinDegrees * Mathf.Deg2Rad));
            line.endWidth = Mathf.Max(RayEndWidth, Vector3.Distance(eye, end) * Mathf.Tan(RayMinDegrees * Mathf.Deg2Rad));
            Color start, finish;
            if (controller)
            {
                start = new Color(Accent.r, Accent.g, Accent.b, 0.9f * fade);
                finish = new Color(Accent.r, Accent.g, Accent.b, 0.3f * fade);
            }
            else if (onTarget)
            {
                start = new Color(1f, 1f, 1f, 0.6f * fade);
                finish = new Color(1f, 1f, 1f, 0.2f * fade);
            }
            else
            {
                start = new Color(1f, 1f, 1f, 0.7f * fade);
                finish = new Color(1f, 1f, 1f, 0f);
            }
            line.startColor = start;
            line.endColor = finish;
            if (!onTarget)
            {
                cursor.SetActive(false);
                Cyan = false;
                return;
            }
            if (!cursor.activeSelf) cursor.SetActive(true);
            Vector3 toEye = eye - hit;
            Vector3 n = normal.sqrMagnitude > 1e-8f ? normal.normalized : (toEye.sqrMagnitude > 1e-8f ? toEye.normalized : Vector3.back);
            if (Vector3.Dot(n, toEye) < 0f) n = -n;                      // its face toward the eye
            Vector3 up = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            cursor.transform.SetPositionAndRotation(hit + n * 0.002f, Quaternion.LookRotation(-n, up));
            float r = CursorRadius(toEye.magnitude);
            float ringR = r * Mathf.Lerp(1f, PinchShrink, progress);
            RingRadius = ringR;
            DotRadius = r * DotMax * progress;
            Cyan = locked;
            Color c = locked ? Accent : Color.white;
            ringMaterial.color = new Color(c.r, c.g, c.b, 0.95f * fade);
            dotMaterial.color = new Color(c.r, c.g, c.b, 0.95f * fade);
            outlineMaterial.color = new Color(OutlineColour.r, OutlineColour.g, OutlineColour.b, OutlineColour.a * fade);
            HeadsetMenuPanel.Ring(ringR * InnerRatio, ringR, 1f, 48, ringMesh);
            HeadsetMenuPanel.Ring(Mathf.Max(0f, ringR * InnerRatio - OutlineMetres), ringR + OutlineMetres, 1f, 48, outlineMesh);
            dotObject.SetActive(DotRadius > 1e-5f);
            if (DotRadius > 1e-5f) HeadsetMenuPanel.Ring(0f, DotRadius, 1f, 32, dotMesh);
            if (pulseAge >= 0f)
            {
                pulseAge += Mathf.Max(0f, dt);
                float t = pulseAge / PulseSeconds;
                if (t >= 1f)
                {
                    pulseAge = -1f;
                    pulseObject.SetActive(false);
                }
                else
                {
                    float pr = ringR * Mathf.Lerp(1f, PulseGrow, t);
                    HeadsetMenuPanel.Ring(pr * 0.82f, pr, 1f, 48, pulseMesh);
                    pulseMaterial.color = new Color(Accent.r, Accent.g, Accent.b, (1f - t) * 0.9f * fade);
                    pulseObject.SetActive(true);
                }
            }
        }

        // A press
        public void Pulse()
        {
            pulseAge = 0f;
        }

        public void Hide()
        {
            fade = 0f;
            pulseAge = -1f;
            if (rayObject.activeSelf) rayObject.SetActive(false);
            if (cursor.activeSelf) cursor.SetActive(false);
            pulseObject.SetActive(false);
            Cyan = false;
        }

        public void Destroy()
        {
            foreach (var o in new Object[] { rayObject, cursor, rayMaterial, ringMesh, outlineMesh, dotMesh, pulseMesh, ringMaterial, outlineMaterial, dotMaterial, pulseMaterial })
            {
                if (o == null) continue;
                if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
            }
        }

        // The fingers' closing from open to the press
        public static float PinchProgress(float strength, float tipGap)
        {
            float byStrength = Mathf.Clamp01(strength / HeadsetMenuPanel.PinchPress);
            float byGap = tipGap >= 0f ? Mathf.Clamp01((0.04f - tipGap) / (0.04f - HeadsetMenuPanel.PinchCloseMetres)) : 0f;
            return Mathf.Max(byStrength, byGap);
        }
    }
}
