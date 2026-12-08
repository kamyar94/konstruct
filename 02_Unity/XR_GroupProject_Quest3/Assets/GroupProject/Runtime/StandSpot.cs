using System;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // Where the performer stands in front of the Kinect, read from 05_Data/Settings/stand_spot.json
    public static class StandSpot
    {
        public const float DefaultDistance = 2.0f, DefaultSide = 0.17f, DefaultTolerance = 0.12f;
        public const string OnTarget = "Good, stay here";
        public const string NoBody = "Step onto the STAND mark facing the Kinect";

        [Serializable]
        sealed class Settings
        {
            public float distance_m = DefaultDistance;
            public float side_m = DefaultSide;
            public float tolerance_m = DefaultTolerance;
        }

        static bool loaded;
        static float distance = DefaultDistance, side = DefaultSide, tolerance = DefaultTolerance;

        // Metres from the sensor along its viewing direction
        public static float Distance { get { Ensure(); return distance; } }
        // Metres to the sensor's left of its centre line
        public static float Side { get { Ensure(); return side; } }
        public static float Tolerance { get { Ensure(); return tolerance; } }
        public static Vector3 InKinect => new Vector3(Side, 0f, Distance);

        public static string SettingsFile => Path.Combine(ProjectPaths.Data, "Settings", "stand_spot.json");

        static void Ensure()
        {
            if (!loaded) Load(SettingsFile);
        }

        // Reads the settings file
        public static void Load(string file)
        {
            string json = null;
            try { if (File.Exists(file)) json = File.ReadAllText(file); }
            catch (Exception) { }
            Parse(json);
        }

        // Takes the settings from JSON text
        public static void Parse(string json)
        {
            Settings s = null;
            try { if (!string.IsNullOrWhiteSpace(json)) s = JsonUtility.FromJson<Settings>(json); }
            catch (Exception) { }
            if (s == null) s = new Settings();
            distance = Sensible(s.distance_m, 1f, 5f) ? s.distance_m : DefaultDistance;
            side = Sensible(s.side_m, -1.5f, 1.5f) ? s.side_m : DefaultSide;
            tolerance = Sensible(s.tolerance_m, 0.02f, 0.5f) ? s.tolerance_m : DefaultTolerance;
            loaded = true;
        }

        static bool Sensible(float v, float min, float max) => !float.IsNaN(v) && v >= min && v <= max;

        // Floor point of the STAND mark
        public static Vector3 MarkPosition(Vector3 sensorSpot, Vector3 sensorForward, float distance, float side)
        {
            sensorForward.y = 0f;
            Vector3 f = sensorForward.sqrMagnitude < 1e-6f ? Vector3.forward : sensorForward.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, f);
            return sensorSpot + f * distance - right * side;
        }

        public static string Guidance(bool hasBody, Vector3 spineBase) =>
            hasBody ? Guidance(spineBase, InKinect, Tolerance) : NoBody;

        // One instruction from the spine base in Kinect space
        public static string Guidance(Vector3 spineBase, Vector3 target, float tolerance)
        {
            float dx = spineBase.x - target.x, dz = spineBase.z - target.z;
            if (Mathf.Abs(dx) <= tolerance && Mathf.Abs(dz) <= tolerance) return OnTarget;
            if (Mathf.Abs(dz) >= Mathf.Abs(dx) - 1e-4f)     // equal errors
                return dz < 0f ? $"Step back {Centimetres(dz)} cm" : $"Step forward {Centimetres(dz)} cm";
            return dx > 0f ? $"Step {Centimetres(dx)} cm to your left" : $"Step {Centimetres(dx)} cm to your right";
        }

        static int Centimetres(float metres) => Mathf.Max(5, Mathf.RoundToInt(Mathf.Abs(metres) * 20f) * 5);
    }
}
