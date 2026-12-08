using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject
{
    // Runs the PC input
    [DefaultExecutionOrder(-300)]
    public sealed class PcInputRig : MonoBehaviour
    {
        public const float WheelDegrees = 15f, PadSwipeDegrees = 90f, PadClickDegrees = 15f, StickDegreesPerSecond = 120f;
        public const float GamepadCursorSpeed = 0.9f;
        public const float WandEdge = 0.04f;
        public const float SqueezeStart = 0.12f;
        public const float SqueezeHold = 0.03f;

        Camera screen;
        bool useWands;
        ScreenPointer mouse, gamepad;
        readonly ScreenPointer[] wand = new ScreenPointer[2];
        readonly WandCursor[] cursor = { new WandCursor(), new WandCursor() };
        Vector2 gamepadAt;
        float gamepadUsed = float.NegativeInfinity;

        public TvScreen Tv { get; set; }
        // While the screen is being placed
        public bool SuspendWands { get; set; }
        public bool Modal { get; set; }
        public WandPointing Wands { get; private set; }
        public Camera ScreenCamera => screen;

        public bool WandOnPicture(int i, out Vector2 uv)
        {
            uv = cursor[i].Raw;
            return cursor[i].OnPicture;
        }

        public float MenuHeldSeconds(int i) => cursor[i].MenuHeld;

        public void Pulse(int i, float amplitude, float seconds) => wand[i]?.Pulse(amplitude, seconds);

        public static PcInputRig Ensure(Camera screenCamera, bool headsetSetAside, bool wands)
        {
            var rig = PcInput.rig;
            if (rig == null)
            {
                rig = FindFirstObjectByType<PcInputRig>();
                if (rig == null) rig = new GameObject("PC Input").AddComponent<PcInputRig>();
            }
            rig.Configure(screenCamera, headsetSetAside, wands);
            return rig;
        }

        public void Configure(Camera screenCamera, bool headsetSetAside, bool wands)
        {
            screen = screenCamera;
            useWands = wands;
            PcInput.rig = this;
            PcInput.Camera = screenCamera;
            PcInput.HeadsetSetAside = headsetSetAside;
            if (mouse == null) mouse = MakePointer(PointerKind.Mouse);
            if (gamepad == null) gamepad = MakePointer(PointerKind.Gamepad);
            if (wands)
            {
                Wands ??= new WandPointing();
                for (int i = 0; i < 2; i++)
                    if (wand[i] == null) wand[i] = MakePointer(i == 0 ? PointerKind.LeftWand : PointerKind.RightWand);
            }
        }

        void OnEnable()
        {
            if (PcInput.rig == null) PcInput.rig = this;
        }

        void OnDestroy()
        {
            Wands?.Dispose();
            if (PcInput.rig == this)
            {
                PcInput.rig = null;
                PcInput.Clear();
                PcInput.HeadsetSetAside = false;
                PcInput.Camera = null;
            }
        }

        ScreenPointer MakePointer(PointerKind kind)
        {
            var p = new ScreenPointer(kind);
            var go = new GameObject(kind + " Pointer");
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var ray = go.AddComponent<XRRayInteractor>();
            ray.rayOriginTransform = go.transform;
            ray.maxRaycastDistance = 30f;
            ray.enableUIInteraction = kind != PointerKind.Mouse;
            ray.selectInput.bypass = new PointerButton(p, false, true);
            ray.activateInput.bypass = new PointerButton(p, true, true);
            ray.uiPressInput.bypass = new PointerButton(p, false, false);
            if (kind == PointerKind.LeftWand || kind == PointerKind.RightWand)
            {
                var player = go.AddComponent<HapticImpulsePlayer>();
                player.hapticOutput = WandHaptics(kind == PointerKind.LeftWand);
                p.pulse = (a, s) => player.SendHapticImpulse(a, s);
            }
            go.SetActive(true);
            p.Interactor = ray;
            PcInput.Add(p);
            return p;
        }

        static XRInputHapticImpulseProvider WandHaptics(bool left)
        {
            foreach (var player in FindObjectsByType<HapticImpulsePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = player.gameObject.name;
                if (player.hapticOutput != null && n.Contains(left ? "Left" : "Right") && n.Contains("Controller")) return player.hapticOutput;
            }
            var provider = new XRInputHapticImpulseProvider("Haptic", false, XRInputHapticImpulseProvider.InputSourceMode.InputAction);
            provider.inputAction = new InputAction("Haptic", InputActionType.PassThrough, $"<XRController>{(left ? "{LeftHand}" : "{RightHand}")}/{{Haptic}}");
            return provider;
        }

        void Update()
        {
            if (screen == null) screen = PcInput.Camera != null ? PcInput.Camera : Camera.main;
            PcInput.Camera = screen;
            float now = Time.unscaledTime, dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            bool typing = TrainingFlowManager.Typing();
            ReadKeys(typing);
            ReadMouse(now, typing);
            ReadGamepad(now, dt);
            if (useWands && Wands != null)
            {
                Wands.Read();
                for (int i = 0; i < 2; i++) ReadWand(i, now, dt);
            }
        }

        void ReadKeys(bool typing)
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            Vector2 move = Vector2.zero;
            float turn = 0f;
            bool reset = false, back = false;
            if (k != null && !typing)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) move.x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) move.x += 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) move.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) move.y -= 1f;
                if (k.qKey.isPressed) turn -= 1f;
                if (k.eKey.isPressed) turn += 1f;
                reset |= k.rKey.wasPressedThisFrame;
            }
            if (k != null) back |= k.escapeKey.wasPressedThisFrame;
            if (g != null)
            {
                move += g.dpad.ReadValue();
                if (g.leftShoulder.isPressed) turn -= 1f;
                if (g.rightShoulder.isPressed) turn += 1f;
                reset |= g.buttonNorth.wasPressedThisFrame;
                back |= g.buttonEast.wasPressedThisFrame;
            }
            if (useWands && Wands != null)
                for (int i = 0; i < 2; i++) back |= cursor[i].MenuPressedThisFrame;
            PcInput.Move = Vector2.ClampMagnitude(move, 1f);
            PcInput.Turn = Mathf.Clamp(turn, -1f, 1f);
            PcInput.ResetPressed = reset;
            PcInput.BackPressed = back;
        }

        void ReadMouse(float now, bool typing)
        {
            var m = Mouse.current;
            if (m == null || screen == null)
            {
                Set(mouse, false, default, false, false, 0f, now);
                return;
            }
            Vector2 at = m.position.ReadValue();
            bool inside = screen.pixelRect.Contains(at) && Application.isFocused;
            float wheel = typing ? 0f : m.scroll.ReadValue().y;
            float notches = Mathf.Abs(wheel) >= 60f ? wheel / 120f : wheel;
            bool moved = m.delta.ReadValue().sqrMagnitude > 0.5f || Mathf.Abs(wheel) > 0f;
            bool alt = PcInput.HeadsetSetAside ? m.rightButton.isPressed : m.middleButton.isPressed;
            Set(mouse, inside, at, m.leftButton.isPressed, alt, -notches * WheelDegrees, now, moved);
        }

        void ReadGamepad(float now, float dt)
        {
            var g = Gamepad.current;
            if (g == null || screen == null)
            {
                Set(gamepad, false, default, false, false, 0f, now);
                return;
            }
            Vector2 stick = g.leftStick.ReadValue();
            float turnStick = g.rightStick.ReadValue().x;
            bool held = g.buttonSouth.isPressed || g.rightTrigger.ReadValue() > 0.5f;
            bool alt = g.buttonWest.isPressed;
            bool used = stick.sqrMagnitude > 0.01f || Mathf.Abs(turnStick) > 0.1f || held || alt;
            Rect r = screen.pixelRect;
            if (float.IsNegativeInfinity(gamepadUsed) || gamepadAt == Vector2.zero) gamepadAt = r.center;
            if (used) gamepadUsed = now;
            Vector2 speed = stick * stick.magnitude * GamepadCursorSpeed * r.height;
            gamepadAt += speed * dt;
            gamepadAt = new Vector2(Mathf.Clamp(gamepadAt.x, r.xMin, r.xMax - 1f), Mathf.Clamp(gamepadAt.y, r.yMin, r.yMax - 1f));
            bool visible = now - gamepadUsed < 30f;
            Set(gamepad, visible, gamepadAt, held, alt, turnStick * StickDegreesPerSecond * dt, now, used);
        }

        void ReadWand(int i, float now, float dt)
        {
            var s = Wands.State[i];
            var c = cursor[i];
            c.Update(s, Tv, dt);
            Vector2 at = default;
            if (SuspendWands)
            {
                c.Hide();
                Set(wand[i], false, at, false, false, 0f, now);
                return;
            }
            if (c.Visible && screen != null)
            {
                Rect r = screen.pixelRect;
                at = new Vector2(r.x + c.Uv.x * r.width, r.y + c.Uv.y * r.height);
            }
            Set(wand[i], c.Visible, at, s.TriggerHeld, s.Grip, c.Turn, now, c.Moved);
        }

        void Set(ScreenPointer p, bool visible, Vector2 at, bool held, bool alt, float turn, float now, bool used = false)
        {
            if (p == null) return;
            bool wasHeld = p.Held, wasAlt = p.AltHeld;
            if (!visible)
            {
                held = false;
                alt = false;
            }
            p.Visible = visible;
            p.Screen = at;
            p.Held = held;
            p.Pressed = held && !wasHeld;
            p.Released = !held && wasHeld;
            p.AltHeld = alt;
            p.AltPressed = alt && !wasAlt;
            p.AltReleased = !alt && wasAlt;
            p.Turn = visible ? turn : 0f;
            if (visible && screen != null) p.Ray = screen.ScreenPointToRay(at);
            bool onOverlay = visible && PcInput.OverlayHit != null && PcInput.OverlayHit(at);
            p.OverUi = visible && (onOverlay || (p.Kind == PointerKind.Mouse ? PcInput.ScreenOverUi(at)
                : p.Interactor != null && p.Interactor.isActiveAndEnabled && p.Interactor.IsOverUIGameObject()));
            if (p.Pressed)
            {
                p.PressStartedOverUi = p.OverUi;
                p.PressOnOverlay = onOverlay;
            }
            if (used || p.Pressed || p.AltPressed) p.LastUsed = now;
            if (p.LastUsed == now && (PcInput.Last == null || PcInput.Last.LastUsed <= now)) PcInput.Last = p;

            var ray = p.Interactor;
            if (ray != null)
            {
                bool on = visible && !(Modal && p.Kind != PointerKind.Mouse);
                if (ray.enabled != on) ray.enabled = on;
                if (on) ray.transform.SetPositionAndRotation(p.Ray.origin, Quaternion.LookRotation(p.Ray.direction, screen.transform.up));
            }
            if (p.Pressed) PcInput.RaiseDown(p);
            if (p.Released) PcInput.RaiseUp(p);
        }

        // A wand's cursor on the TV: smoothed ray hit, held still during a click, plus swipe turns
        sealed class WandCursor
        {
            readonly OneEuroFilter filter = new OneEuroFilter(1.2f, 10f);
            Vector2? squeezeAt;
            bool padWasTouched, padWasClicked, menuWas;
            float padX;

            public bool OnPicture, Visible, Moved, MenuPressedThisFrame;
            public Vector2 Raw, Uv;
            public float Turn, MenuHeld;

            // Not shown for a while
            public void Hide()
            {
                Visible = OnPicture = false;
                filter.Reset();
                squeezeAt = null;
            }

            public void Update(WandState s, TvScreen tv, float dt)
            {
                OnPicture = false;
                Turn = 0f;
                Moved = false;
                if (s.Tracked && tv != null && tv.Valid && tv.Hit(s.Ray, out Vector2 uv, out _))
                {
                    Raw = uv;
                    OnPicture = uv.x > -WandEdge && uv.x < 1f + WandEdge && uv.y > -WandEdge && uv.y < 1f + WandEdge;
                }
                if (!OnPicture)
                {
                    Visible = false;
                    filter.Reset();
                    squeezeAt = null;
                }
                else
                {
                    Vector2 clamped = new Vector2(Mathf.Clamp01(Raw.x), Mathf.Clamp01(Raw.y));
                    Vector2 smooth = filter.Filter(clamped, dt);
                    Moved = !Visible || (smooth - Uv).sqrMagnitude > 1e-6f;
                    if (s.Trigger >= SqueezeStart || s.TriggerHeld)
                    {
                        if (!squeezeAt.HasValue && !s.TriggerHeld) squeezeAt = smooth;
                        if (squeezeAt.HasValue && (smooth - squeezeAt.Value).magnitude > SqueezeHold) squeezeAt = null;
                    }
                    else squeezeAt = null;
                    Uv = squeezeAt ?? smooth;
                    Visible = true;
                }
                if (s.PadTouched && padWasTouched) Turn += (s.Pad.x - padX) * PadSwipeDegrees;
                if (s.PadClicked && !padWasClicked && Mathf.Abs(s.Pad.x) > 0.5f) Turn += Mathf.Sign(s.Pad.x) * PadClickDegrees;
                padX = s.Pad.x;
                padWasTouched = s.PadTouched;
                padWasClicked = s.PadClicked;
                MenuPressedThisFrame = s.Menu && !menuWas;
                MenuHeld = s.Menu ? MenuHeld + dt : 0f;
                menuWas = s.Menu;
                if (Mathf.Abs(Turn) > 0f) Moved = true;
            }
        }

        // The pointer's button as the ray interactor reads it
        sealed class PointerButton : IXRInputButtonReader
        {
            readonly ScreenPointer p;
            readonly bool alt, scene;

            public PointerButton(ScreenPointer pointer, bool alt, bool scene)
            {
                p = pointer;
                this.alt = alt;
                this.scene = scene;
            }

            bool Blocked => scene ? p.PressStartedOverUi : p.PressOnOverlay;
            bool Held => (alt ? p.AltHeld : p.Held) && !Blocked;

            public bool ReadIsPerformed() => Held;
            public bool ReadWasPerformedThisFrame() => (alt ? p.AltPressed : p.Pressed) && !Blocked;
            public bool ReadWasCompletedThisFrame() => (alt ? p.AltReleased : p.Released) && !Blocked;
            public float ReadValue() => Held ? 1f : 0f;

            public bool TryReadValue(out float value)
            {
                value = ReadValue();
                return Held;
            }
        }
    }
}
