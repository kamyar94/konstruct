using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The laptop's Virtual hall view with a figure placed on a real table
    public sealed class SurfaceBlocks : MonoBehaviour
    {
        public static readonly Color TopColour = UiKit.Hex("#687A8D"), SideColour = UiKit.Hex("#4F5D6C");
        const float EverySeconds = 0.25f;

        sealed class Block
        {
            public GameObject Go;
            public Mesh Mesh;
            public string Shape = "";
        }

        readonly Dictionary<RealSurfaces.Surface, Block> blocks = new Dictionary<RealSurfaces.Surface, Block>();
        readonly HashSet<RealSurfaces.Surface> wanted = new HashSet<RealSurfaces.Surface>();
        Material top, side;
        float nextAt;

        public int Shown
        {
            get
            {
                int n = 0;
                foreach (var b in blocks.Values) if (b.Go.activeSelf) n++;
                return n;
            }
        }

        public GameObject BlockOf(RealSurfaces.Surface s) => s != null && blocks.TryGetValue(s, out var b) && b.Go.activeSelf ? b.Go : null;

        void Update()
        {
            if (Time.unscaledTime < nextAt) return;
            nextAt = Time.unscaledTime + EverySeconds;
            Refresh();
        }

        // The surfaces a shown figure stands on, each with its block
        public void Refresh()
        {
            wanted.Clear();
            var platforms = FigurePlatforms.Instance != null ? FigurePlatforms.Instance.Platforms : null;
            if (RealSurfaces.Enabled && platforms != null)
                foreach (var p in platforms)
                    if (p != null && p.FigureShown && p.SurfaceUnder != null) wanted.Add(p.SurfaceUnder);
            foreach (var s in wanted)
            {
                if (!blocks.TryGetValue(s, out var b)) blocks[s] = b = NewBlock();
                Shape(b, s);
                if (!b.Go.activeSelf) b.Go.SetActive(true);
            }
            foreach (var kv in blocks)
                if (!wanted.Contains(kv.Key) && kv.Value.Go.activeSelf) kv.Value.Go.SetActive(false);
        }

        Block NewBlock()
        {
            if (top == null)
            {
                top = ObjectView.UnlitMaterial(TopColour, null);
                side = ObjectView.UnlitMaterial(SideColour, null);
            }
            var go = new GameObject("Surface Block");
            go.layer = BodyOverlay.SelfLayer;
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Surface Block" };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { top, side };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return new Block { Go = go, Mesh = mesh };
        }

        // The block's shape
        void Shape(Block b, RealSurfaces.Surface s)
        {
            var o = s.Outline;
            float floor = RealSurfaces.FloorY, height = s.Height;
            string shape = o.Length + "|" + height.ToString("0.000") + "|" + floor.ToString("0.000") + (o.Length > 0 ? "|" + o[0].ToString("0.000") : "");
            if (shape == b.Shape) return;
            b.Shape = shape;
            b.Go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            b.Go.transform.localScale = Vector3.one;
            if (b.Go.transform.parent != null)
            {
                var w2l = b.Go.transform.parent.worldToLocalMatrix;
                b.Go.transform.localPosition = w2l.MultiplyPoint3x4(Vector3.zero);
                b.Go.transform.localRotation = Quaternion.Inverse(b.Go.transform.parent.rotation);
                var ls = b.Go.transform.parent.lossyScale;
                b.Go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, ls.x), 1f / Mathf.Max(1e-4f, ls.y), 1f / Mathf.Max(1e-4f, ls.z));
            }
            BuildPrism(b.Mesh, o, height, floor);
        }

        // A prism
        public static void BuildPrism(Mesh mesh, Vector3[] outline, float height, float floor)
        {
            mesh.Clear();
            if (outline == null || outline.Length < 3) return;
            var v = new List<Vector3>();
            var topTris = new List<int>();
            var sideTris = new List<int>();
            Vector3 mid = Vector3.zero;
            foreach (var p in outline) mid += p;
            mid /= outline.Length;
            v.Add(new Vector3(mid.x, height, mid.z));
            for (int i = 0; i < outline.Length; i++) v.Add(new Vector3(outline[i].x, height, outline[i].z));
            int n = outline.Length;
            for (int i = 0; i < n; i++)
            {
                int a = 1 + i, c = 1 + (i + 1) % n;
                topTris.AddRange(new[] { 0, a, c, 0, c, a });
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 p = outline[i], q = outline[(i + 1) % n];
                int k = v.Count;
                v.Add(new Vector3(p.x, height, p.z));
                v.Add(new Vector3(q.x, height, q.z));
                v.Add(new Vector3(q.x, floor, q.z));
                v.Add(new Vector3(p.x, floor, p.z));
                sideTris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3, k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(topTris, 0);
            mesh.SetTriangles(sideTris, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
        }
    }
}
