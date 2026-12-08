using UnityEngine;

namespace XRE.GroupProject
{
    // Shows a soft glow around the STAND mark when the person is needed there and is not on it
    public sealed class StandMarkGlow : MonoBehaviour
    {
        [SerializeField] TrainingFlowManager flow;
        [SerializeField] Renderer glow;
        [SerializeField] Color color = new Color(0.31f, 0.84f, 1f, 1f);   // accent #4FD6FF
        [Tooltip("The head counts as over the mark within this distance on the floor, in metres.")]
        [SerializeField] float radius = 0.30f;

        readonly GlowCue cue = new GlowCue();
        MaterialPropertyBlock block;
        bool frozen;

        public float Alpha => cue.Alpha;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            Apply(0f);
        }

        void Update()
        {
            if (frozen || glow == null) return;
            bool needed = flow != null && (flow.State == TrainingState.Demonstration || flow.State == TrainingState.Practice || flow.State == TrainingState.Retry);
            Apply(cue.Step(needed, OnMark(), Time.deltaTime));
        }

        bool OnMark()
        {
            Camera cam = Camera.main;
            if (cam == null) return true;   // nobody to guide
            Vector3 d = cam.transform.position - transform.position;
            d.y = 0f;
            return d.magnitude <= radius;
        }

        void Apply(float alpha)
        {
            if (glow == null) return;
            glow.enabled = alpha > 0.001f;
            if (block == null) block = new MaterialPropertyBlock();
            glow.GetPropertyBlock(block);
            block.SetColor("_Color", new Color(color.r, color.g, color.b, color.a * alpha));
            glow.SetPropertyBlock(block);
        }

        public void Freeze(float alpha)
        {
            frozen = true;
            Apply(alpha);
        }
    }

    // The glow's timing, separate from Unity so it can be tested
    public sealed class GlowCue
    {
        public float HoldSeconds = 2f;
        public float FadeSeconds = 0.6f;  // time to fade fully in or out

        float onMarkFor;
        bool done;

        public float Alpha { get; private set; }
        public bool Done => done;

        public float Step(bool needed, bool onMark, float dt)
        {
            float target;
            if (!needed)
            {
                done = false;
                onMarkFor = 0f;
                target = 0f;
            }
            else
            {
                onMarkFor = onMark ? onMarkFor + dt : 0f;
                if (onMarkFor >= HoldSeconds) done = true;
                target = done || onMark ? 0f : 1f;
            }
            Alpha = Mathf.MoveTowards(Alpha, target, FadeSeconds <= 0f ? 1f : dt / FadeSeconds);
            return Alpha;
        }
    }
}
