using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject
{
    public enum PointerKind { Mouse, Gamepad, LeftWand, RightWand }

    // One pointer on the screen in PC mode
    public sealed class ScreenPointer
    {
        public PointerKind Kind { get; }
        public bool Visible { get; internal set; }
        public Vector2 Screen { get; internal set; }
        public Ray Ray { get; internal set; }
        public bool Pressed { get; internal set; }
        public bool Held { get; internal set; }
        public bool Released { get; internal set; }
        public bool AltPressed { get; internal set; }
        public bool AltHeld { get; internal set; }
        public bool AltReleased { get; internal set; }
        // Degrees this frame
        public float Turn { get; internal set; }
        // Over a panel
        public bool OverUi { get; internal set; }
        // The current or last press began over a panel
        public bool PressStartedOverUi { get; internal set; }
        // The current or last press began on the screen's own overlay
        public bool PressOnOverlay { get; internal set; }
        // A press meant for the scene, not for a panel
        public bool PressedInScene => Pressed && !OverUi;
        public XRRayInteractor Interactor { get; internal set; }
        public float LastUsed { get; internal set; } = float.NegativeInfinity;

        internal Action<float, float> pulse;

        public ScreenPointer(PointerKind kind) => Kind = kind;

        public bool IsWand => Kind == PointerKind.LeftWand || Kind == PointerKind.RightWand;

        public bool Raycast(out RaycastHit hit, float maxDistance = 30f, int layerMask = ~0)
        {
            hit = default;
            return Visible && Physics.Raycast(Ray, out hit, maxDistance, layerMask, QueryTriggerInteraction.Ignore);
        }

        public void Pulse(float amplitude, float seconds) => pulse?.Invoke(amplitude, seconds);

        public override string ToString() => $"{Kind} {(Visible ? $"at {Screen.x:0},{Screen.y:0}" : "off screen")}{(Held ? " held" : "")}";
    }

    // The PC input of all scenes
    public static class PcInput
    {
        static readonly List<ScreenPointer> pointers = new List<ScreenPointer>();

        // PC mode
        public static bool Active => rig != null && rig.isActiveAndEnabled;
        public static bool HeadsetSetAside { get; internal set; }
        public static Camera Camera { get; internal set; }
        public static IReadOnlyList<ScreenPointer> Pointers => pointers;
        public static ScreenPointer Last { get; internal set; }

        // WASD or the arrow keys, the gamepad's d-pad
        public static Vector2 Move { get; internal set; }
        // Q and E, the gamepad's shoulder buttons
        public static float Turn { get; internal set; }
        // R, gamepad Y
        public static bool ResetPressed { get; internal set; }
        public static bool BackPressed { get; internal set; }

        public static event Action<ScreenPointer> Down, Up;

        // The desktop scene's overlay
        public static Func<Vector2, bool> OverlayHit;

        internal static PcInputRig rig;

        public static ScreenPointer Get(PointerKind kind)
        {
            foreach (var p in pointers) if (p.Kind == kind) return p;
            return null;
        }

        // The pointer that owns an interactor, or null
        public static ScreenPointer For(UnityEngine.XR.Interaction.Toolkit.Interactors.IXRInteractor interactor)
        {
            if (interactor == null) return null;
            foreach (var p in pointers) if (ReferenceEquals(p.Interactor, interactor)) return p;
            return null;
        }

        internal static void Add(ScreenPointer p)
        {
            if (!pointers.Contains(p)) pointers.Add(p);
        }

        internal static void Remove(ScreenPointer p) => pointers.Remove(p);

        internal static void Clear()
        {
            pointers.Clear();
            Last = null;
            Move = Vector2.zero;
            Turn = 0f;
            ResetPressed = BackPressed = false;
        }

        // A fresh start in play mode, also when the editor keeps the scripts loaded between runs
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay()
        {
            Clear();
            rig = null;
            Camera = null;
            HeadsetSetAside = false;
            OverlayHit = null;
            Down = Up = null;
            WandPointing.Simulated[0] = WandPointing.Simulated[1] = null;
        }

        internal static void RaiseDown(ScreenPointer p) => Down?.Invoke(p);
        internal static void RaiseUp(ScreenPointer p) => Up?.Invoke(p);

        static readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        static PointerEventData uiProbe;
        static EventSystem uiProbeSystem;

        public static bool ScreenOverUi(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (uiProbe == null || uiProbeSystem != es)
            {
                uiProbe = new PointerEventData(es);
                uiProbeSystem = es;
            }
            uiProbe.position = screen;
            uiHits.Clear();
            es.RaycastAll(uiProbe, uiHits);
            foreach (var h in uiHits)
                if (h.gameObject != null && h.module is UnityEngine.UI.GraphicRaycaster) return true;
            return false;
        }
    }
}
