using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Layout checks for a window of the UI kit
    public static class UiBounds
    {
        public static List<string> Outside(RectTransform root, float tolerance = 0.5f, ICollection<Transform> skip = null)
        {
            var found = new List<string>();
            if (root != null) Walk(root, root, tolerance, skip, found);
            return found;
        }

        static void Walk(RectTransform parent, RectTransform root, float tolerance, ICollection<Transform> skip, List<string> found)
        {
            bool clips = parent.GetComponent<Mask>() != null || parent.GetComponent<RectMask2D>() != null;
            foreach (Transform c in parent)
            {
                if (!c.gameObject.activeInHierarchy || (skip != null && skip.Contains(c))) continue;
                if (!(c is RectTransform child)) continue;
                if (Draws(child) && !clips)
                {
                    float over = Over(child, parent);
                    if (over > tolerance) found.Add(PathOf(child, root) + ": " + over.ToString("0.#", CultureInfo.InvariantCulture) + " beyond " + parent.name);
                }
                Walk(child, root, tolerance, skip, found);
            }
        }

        // How far the child's rectangle reaches past its parent's, in the parent's units
        public static float Over(RectTransform child, RectTransform parent)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var r = parent.rect;
            float over = 0f;
            foreach (var w in corners)
            {
                Vector2 p = parent.InverseTransformPoint(w);
                over = Mathf.Max(over, Mathf.Max(Mathf.Max(r.xMin - p.x, p.x - r.xMax), Mathf.Max(r.yMin - p.y, p.y - r.yMax)));
            }
            return over;
        }

        static bool Draws(RectTransform t) => t.GetComponent<Graphic>() != null || t.GetComponent<Selectable>() != null;

        // The shown labels among these that are cut short
        public static List<string> Cut(IEnumerable<TMP_Text> labels, RectTransform root = null)
        {
            var found = new List<string>();
            foreach (var t in labels)
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate();
                if (t.isTextTruncated) found.Add((root != null ? PathOf(t.rectTransform, root) : t.name) + " \"" + t.text + "\"");
            }
            return found;
        }

        public static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var c = t; c != null && c != root; c = c.parent) parts.Insert(0, c.name);
            return string.Join("/", parts);
        }
    }
}
