using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // The markers the cameras read, drawn in the room where the cameras place them
    public sealed class SeenMarkersView : MonoBehaviour
    {
        public const float KeepSeconds = 0.5f;

        sealed class Shown
        {
            public Transform root, card, frame;
            public TextMeshPro label;
            public int id;
            public float size, lastSeen;
        }

        readonly Dictionary<int, Shown> shown = new Dictionary<int, Shown>();
        Material frameMaterial;
        TrainingObjects objects;

        // Shown while something asks, or always
        public bool Wanted { get; set; }
        public static bool Always;

        public static SeenMarkersView Create(Transform parent, TrainingObjects objects)
        {
            var go = new GameObject("Seen Markers");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<SeenMarkersView>();
            v.objects = objects;
            return v;
        }

        void LateUpdate()
        {
            bool on = (Wanted || Always) && objects != null;
            if (on) ObjectService.Want();
            var msg = on ? ObjectService.Latest : null;
            float now = Time.unscaledTime;
            if (msg?.markers_seen != null)
                foreach (var m in msg.markers_seen)
                {
                    if (!m.placed || m.size <= 0f) continue;
                    if (!shown.TryGetValue(m.id, out var s)) shown[m.id] = s = Make(m.id);
                    if (!objects.ToWorld(m.Position, m.Rotation, out var pos, out var rot)) continue;
                    s.root.SetPositionAndRotation(pos, rot);
                    if (!Mathf.Approximately(s.size, m.size)) Size(s, m.size);
                    string side = string.IsNullOrEmpty(m.face) ? "" : " " + ObjectLibrary.FaceWords(m.face);
                    string text = m.id + side;
                    if (s.label.text != text) s.label.text = text;
                    s.lastSeen = now;
                }
            foreach (var s in shown.Values)
            {
                bool show = on && now - s.lastSeen < KeepSeconds;
                if (s.root.gameObject.activeSelf != show) s.root.gameObject.SetActive(show);
            }
        }

        Shown Make(int id)
        {
            var s = new Shown { id = id };
            s.root = new GameObject("Seen Marker " + id).transform;
            s.root.SetParent(transform, false);
            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name = "Code";
            Destroy(card.GetComponent<Collider>());
            card.transform.SetParent(s.root, false);
            card.GetComponent<Renderer>().sharedMaterial = ObjectView.UnlitMaterial(Color.white, ObjectView.MarkerTexture(id));
            s.card = card.transform;
            if (frameMaterial == null) frameMaterial = ObjectView.UnlitMaterial(UiKit.Accent, null);
            s.frame = new GameObject("Frame").transform;
            s.frame.SetParent(s.root, false);
            for (int i = 0; i < 4; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "Edge";
                Destroy(bar.GetComponent<Collider>());
                bar.transform.SetParent(s.frame, false);
                bar.GetComponent<Renderer>().sharedMaterial = frameMaterial;
            }
            var label = new GameObject("Code Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(s.root, false);
            if (UiKit.Font != null) label.font = UiKit.Font;
            label.alignment = TextAlignmentOptions.Bottom;
            label.color = UiKit.Accent;
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(0.6f, 0.08f);
            s.label = label;
            Size(s, 0.1f);
            return s;
        }

        // The card at the marker's size with its white border
        static void Size(Shown s, float size)
        {
            s.size = size;
            float card = size * (1f + 2f * ObjectLibrary.Quiet);
            s.card.localPosition = new Vector3(0f, 0f, -0.002f);
            s.card.localRotation = Quaternion.identity;
            s.card.localScale = new Vector3(card, card, 1f);
            float half = card / 2f + 0.006f, w = 0.008f;
            var edges = new[] { (new Vector3(0f, half, -0.003f), new Vector3(2f * half + w, w, w)), (new Vector3(0f, -half, -0.003f), new Vector3(2f * half + w, w, w)),
                                (new Vector3(half, 0f, -0.003f), new Vector3(w, 2f * half + w, w)), (new Vector3(-half, 0f, -0.003f), new Vector3(w, 2f * half + w, w)) };
            for (int i = 0; i < 4; i++)
            {
                var e = s.frame.GetChild(i);
                e.localPosition = edges[i].Item1;
                e.localScale = edges[i].Item2;
            }
            s.label.fontSize = 0.4f;
            s.label.transform.localPosition = new Vector3(0f, half + 0.05f, -0.004f);
            s.label.transform.localRotation = Quaternion.identity;
        }
    }
}
