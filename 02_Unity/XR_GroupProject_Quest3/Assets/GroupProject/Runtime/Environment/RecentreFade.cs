using System;
using System.Collections;
using UnityEngine;

namespace XRE.GroupProject
{
    // The recentre in the headset
    public sealed class RecentreFade : MonoBehaviour
    {
        public const float DimSeconds = 0.12f, BrightenSeconds = 0.20f, Dark = 0.60f;

        public static RecentreFade Active { get; private set; }

        Transform head;
        Renderer sphere;
        Material material;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public bool Busy { get; private set; }
        public float Level { get; private set; }

        public static RecentreFade Ensure(GameObject host, Transform headset)
        {
            var f = host.GetComponent<RecentreFade>() ?? host.AddComponent<RecentreFade>();
            f.head = headset;
            return f;
        }

        void Awake() => Active = this;

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (material != null) Destroy(material);
        }

        // The dark sphere, from the see-through material the view cones use, drawn last
        bool Build()
        {
            if (sphere != null) return true;
            var stands = CameraStands.Active;
            var source = stands != null ? stands.ConeMaterial : null;
            if (head == null || source == null) return false;
            material = new Material(source) { renderQueue = 4000 };
            var go = new GameObject("Recentre Dim", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(head, false);
            go.transform.localScale = Vector3.one * 0.5f;
            go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            sphere = go.GetComponent<MeshRenderer>();
            sphere.sharedMaterial = material;
            sphere.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sphere.receiveShadows = false;
            block = new MaterialPropertyBlock();
            Set(0f);
            return true;
        }

        void Set(float level)
        {
            Level = level;
            if (sphere == null) return;
            sphere.enabled = level > 0.001f;
            block.SetColor(BaseColor, new Color(0f, 0f, 0f, level));
            sphere.SetPropertyBlock(block);
        }

        // Dims, runs 'turn', holds while the carriages roll, brightens
        public void Play(Action turn)
        {
            if (Busy || !Build())
            {
                turn?.Invoke();
                return;
            }
            StartCoroutine(Run(turn));
        }

        IEnumerator Run(Action turn)
        {
            Busy = true;
            for (float t = 0f; t < DimSeconds; t += Time.unscaledDeltaTime)
            {
                Set(Dark * Level01(t / DimSeconds));   // black to 60%
                yield return null;
            }
            Set(Dark);
            try { turn?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            for (float t = 0f; t < CeilingMounts.RollSeconds; t += Time.unscaledDeltaTime) yield return null;
            for (float t = 0f; t < BrightenSeconds; t += Time.unscaledDeltaTime)
            {
                Set(Dark * (1f - Level01(t / BrightenSeconds)));
                yield return null;
            }
            Set(0f);
            Busy = false;
        }

        static float Level01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
