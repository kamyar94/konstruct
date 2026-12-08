using UnityEngine;

namespace XRE.GroupProject
{
    // The heads-up display's geometry, follow and dimming as numbers only, so they can be tested without a scene
    public static class HudMath
    {
        // One rectangle drawn 1.2 m from the eyes, 0.18 m high
        public const float Distance = 1.2f, PanelHeight = 0.18f, Inset = 0.0036f, AvatarWidth = 0.15f;
        public const float PostureAspect = BodyDiagram.DesignWidth / BodyDiagram.DesignHeight;
        public const float PostureWidth = PostureAspect * (PanelHeight - 2f * Inset) + 2f * Inset;
        public const float RightDegrees = 24f, BottomDegrees = -21f, ClearDegrees = 30f;
        // The figures' camera, at life size
        public const float FigureDistance = 4.2f, FigureCentre = 0.98f, FigureFrame = 2.3f, FigureYaw = 30f, FigurePitch = 10f;
        public const float FigureNear = 1.5f, FigureFar = 7f;
        public const float Tau = 0.25f, DeadZone = 4f, Settle = 0.2f, MaxLag = 15f, MaxPitch = 85f;
        public const float StageDegrees = 25f, Dimmed = 0.5f, DimSeconds = 0.3f;
        public const float JumpMetres = 0.4f;

        // The width a span of degrees takes at a distance
        public static float WidthAt(float degrees, float distance) => 2f * distance * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);

        // The degrees a width spans at a distance, about its middle
        public static float DegreesOf(float width, float distance) => 2f * Mathf.Atan(width * 0.5f / distance) * Mathf.Rad2Deg;

        // The rectangle's width for a view
        public static float WidthOf(HudView view) => view == HudView.Posture ? PostureWidth : AvatarWidth;

        // The picture's width over its height for a view
        public static float PictureAspect(HudView view) => (WidthOf(view) - 2f * Inset) / (PanelHeight - 2f * Inset);

        public static Vector2 Centre(HudView view) =>
            new Vector2(RightDegrees - DegreesOf(WidthOf(view), Distance) * 0.5f, BottomDegrees + DegreesOf(PanelHeight, Distance) * 0.5f);

        // The figures' camera's vertical field of view
        public static float FigureFov => 2f * Mathf.Atan(FigureFrame * 0.5f / FigureDistance) * Mathf.Rad2Deg;

        // A platform's size, or life size when there is none
        public static float SizeOrLife(float size) => size > 1e-3f ? size : 1f;

        public static Pose FigureCamera(Vector3 figure, Quaternion turn, float size)
        {
            float s = SizeOrLife(size);
            Vector3 up = turn * Vector3.up;
            Vector3 middle = figure + up * (FigureCentre * s);
            Vector3 from = middle + turn * (Quaternion.Euler(FigurePitch, FigureYaw, 0f) * new Vector3(0f, 0f, -FigureDistance * s));
            return new Pose(from, Quaternion.LookRotation(middle - from, up));
        }

        // The yaw and pitch of a looking direction
        public static void YawPitchOf(Vector3 forward, out float yaw, out float pitch)
        {
            yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            float flat = new Vector2(forward.x, forward.z).magnitude;
            pitch = Mathf.Atan2(forward.y, flat) * Mathf.Rad2Deg;
        }

        // A head frame turned to yaw and pitch, with no roll
        public static Quaternion Frame(float yaw, float pitch) => Quaternion.Euler(-pitch, yaw, 0f);

        // The direction of the rectangle's centre
        public static Vector3 PanelDirection(float yaw, float pitch, float side, float up) =>
            Frame(yaw, pitch) * (Quaternion.Euler(-up, side, 0f) * Vector3.forward);

        // Where a direction lies in the view of a head turned to yaw and pitch
        public static Vector2 InView(float headYaw, float headPitch, Vector3 direction)
        {
            Vector3 d = Quaternion.Inverse(Frame(headYaw, headPitch)) * direction;
            float flat = new Vector2(d.x, d.z).magnitude;
            return new Vector2(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg);
        }

        // Whether the head faces the stage
        public static bool FacesStage(Vector3 forward, Vector3 eye, Vector3 stage)
        {
            Vector3 to = stage - eye;
            return to.sqrMagnitude > 1e-6f && forward.sqrMagnitude > 1e-6f && Vector3.Angle(forward, to) <= StageDegrees;
        }

        // The rectangle's opacity after dt
        public static float Dim(float current, bool facingStage, float dt) =>
            Mathf.MoveTowards(current, facingStage ? Dimmed : 1f, Mathf.Max(0f, dt) * (1f - Dimmed) / DimSeconds);
    }

    // The heads-up display's tag-along
    public sealed class HudFollow
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool Started { get; private set; }
        public bool Moving { get; private set; }

        public void Snap(float yaw, float pitch)
        {
            Yaw = Mathf.DeltaAngle(0f, yaw);
            Pitch = Mathf.Clamp(pitch, -HudMath.MaxPitch, HudMath.MaxPitch);
            Moving = false;
            Started = true;
        }

        public void Forget() => Started = false;

        public void Step(float headYaw, float headPitch, float dt)
        {
            headPitch = Mathf.Clamp(headPitch, -HudMath.MaxPitch, HudMath.MaxPitch);
            if (!Started)
            {
                Snap(headYaw, headPitch);
                return;
            }
            float dy = Mathf.DeltaAngle(Yaw, headYaw), dp = headPitch - Pitch;
            float off = Mathf.Sqrt(dy * dy + dp * dp);
            if (!Moving && off > HudMath.DeadZone) Moving = true;
            if (Moving)
            {
                float k = 1f - Mathf.Exp(-Mathf.Max(0f, dt) / HudMath.Tau);
                Yaw = Mathf.DeltaAngle(0f, Yaw + dy * k);
                Pitch += dp * k;
                dy *= 1f - k;
                dp *= 1f - k;
                off *= 1f - k;
                if (off < HudMath.Settle) Moving = false;
            }
            if (off > HudMath.MaxLag)
            {
                float keep = HudMath.MaxLag / off;
                Yaw = Mathf.DeltaAngle(0f, headYaw - dy * keep);
                Pitch = headPitch - dp * keep;
                Moving = true;
            }
        }
    }

    // Rule for when the watch panel opens and closes on its wand: facing, reach and hold times
    public sealed class WatchRule
    {
        public const float FacingDegrees = 35f, ReachMetres = 0.6f, HoldSeconds = 0.2f, OpenSeconds = 0.15f;
        public const float KeepDegrees = 55f, KeepMetres = 0.7f, LowerSeconds = 0.2f;

        float facingFor, loweredFor;

        public bool Open { get; private set; }
        // 0 closed to 1 open
        public float Openness { get; private set; }

        public void Reset()
        {
            Open = false;
            Openness = 0f;
            facingFor = loweredFor = 0f;
        }

        public void Step(float upToEyeDegrees, float distance, bool holding, float dt)
        {
            dt = Mathf.Max(0f, dt);
            if (!Open)
            {
                bool facing = !holding && upToEyeDegrees <= FacingDegrees && distance <= ReachMetres;
                facingFor = facing ? facingFor + dt : 0f;
                if (facingFor >= HoldSeconds - 1e-4f)
                {
                    Open = true;
                    loweredFor = 0f;
                }
            }
            else
            {
                bool kept = upToEyeDegrees <= KeepDegrees && distance <= KeepMetres;
                loweredFor = kept ? 0f : loweredFor + dt;
                if (holding || loweredFor >= LowerSeconds - 1e-4f)
                {
                    Open = false;
                    facingFor = 0f;
                }
            }
            Openness = Mathf.MoveTowards(Openness, Open ? 1f : 0f, dt / OpenSeconds);
        }
    }
}
