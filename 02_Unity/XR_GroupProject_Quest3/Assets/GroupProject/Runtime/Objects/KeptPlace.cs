using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    [Serializable]
    public sealed class KeptPlace
    {
        public string id = "", name = "", saved = "";
        public float[] map_xy = new float[2];
        public float[] kinect_p = new float[3];
        public float yaw_deg;

        public const float SameMetres = 0.10f, SameDegrees = 20f;
        public const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

        public static string FilePath => OverridePath ?? Path.Combine(ProjectPaths.Root, "05_Data", "Settings", "object_place.json");
        public static string OverridePath;

        [Serializable]
        sealed class FileForm
        {
            public string id = "", name = "", saved = "";
            public float[] map_xy = new float[2];
            public float[] kinect_p = new float[3];
            public float yaw_deg;
            public List<KeptPlace> places = new List<KeptPlace>();
        }

        static List<KeptPlace> loaded;

        public Vector2 MapXY => map_xy != null && map_xy.Length >= 2 ? new Vector2(map_xy[0], map_xy[1]) : Vector2.zero;
        public Vector3 KinectP => kinect_p != null && kinect_p.Length >= 3 ? new Vector3(kinect_p[0], kinect_p[1], kinect_p[2]) : Vector3.zero;
        public DateTime? SavedAt => DateTime.TryParseExact(saved, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : (DateTime?)null;
        public string Clock => SavedAt.HasValue ? SavedAt.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : "";

        public static IReadOnlyList<KeptPlace> All
        {
            get
            {
                if (loaded == null) loaded = Read();
                return loaded;
            }
        }

        // The one kept for this object, or null
        public static KeptPlace Of(string objectId)
        {
            if (string.IsNullOrEmpty(objectId)) return null;
            foreach (var k in All) if (k.id == objectId) return k;
            return null;
        }

        public static KeptPlace Current
        {
            get
            {
                KeptPlace newest = null;
                foreach (var k in All)
                    if (newest == null || string.CompareOrdinal(k.saved, newest.saved) > 0) newest = k;
                return newest;
            }
        }

        public static void Reload() => loaded = null;

        static List<KeptPlace> Read()
        {
            var list = new List<KeptPlace>();
            try
            {
                if (!File.Exists(FilePath)) return list;
                var f = JsonUtility.FromJson<FileForm>(File.ReadAllText(FilePath));
                if (f == null) return list;
                if (f.places != null && f.places.Count > 0)
                {
                    foreach (var k in f.places) if (k != null && !string.IsNullOrEmpty(k.id) && !list.Exists(x => x.id == k.id)) list.Add(k);
                }
                else if (!string.IsNullOrEmpty(f.id))
                    list.Add(new KeptPlace { id = f.id, name = f.name ?? "", saved = f.saved ?? "", map_xy = f.map_xy, kinect_p = f.kinect_p, yaw_deg = f.yaw_deg });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The kept places were not read: " + e.Message);
            }
            return list;
        }

        // Keeping one object replaces only its own entry
        public static KeptPlace Keep(string id, string name, Vector2 mapXY, float yawDeg, Vector3 kinectP, DateTime now)
        {
            var k = new KeptPlace
            {
                id = id ?? "", name = name ?? "", saved = now.ToString(TimeFormat, CultureInfo.InvariantCulture),
                map_xy = new[] { mapXY.x, mapXY.y }, kinect_p = new[] { kinectP.x, kinectP.y, kinectP.z }, yaw_deg = yawDeg,
            };
            var list = new List<KeptPlace>(All);
            list.RemoveAll(x => x.id == k.id);
            list.Add(k);
            if (Write(list)) Debug.Log($"[XRE] {k.name} kept at {k.Clock}: {mapXY.x:0.00}, {mapXY.y:0.00} m on the map, turned {yawDeg:0} degrees.");
            return k;
        }

        public static bool Drop(string objectId)
        {
            var list = new List<KeptPlace>(All);
            if (list.RemoveAll(x => x.id == objectId) == 0) return false;
            Write(list);
            return true;
        }

        static bool Write(List<KeptPlace> list)
        {
            loaded = list;
            try
            {
                var f = new FileForm { places = list };
                KeptPlace newest = Current;
                if (newest != null)
                {
                    f.id = newest.id;
                    f.name = newest.name;
                    f.saved = newest.saved;
                    f.map_xy = newest.map_xy;
                    f.kinect_p = newest.kinect_p;
                    f.yaw_deg = newest.yaw_deg;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(f, true));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The kept places were not saved: " + e.Message);
                return false;
            }
        }

        public bool Holds(string objectId, DateTime? calibrated) =>
            id == objectId && SavedAt.HasValue && (!calibrated.HasValue || SavedAt.Value >= calibrated.Value);

        public bool SameAs(Vector2 nowXY, float nowYaw) =>
            (nowXY - MapXY).magnitude <= SameMetres && Mathf.Abs(Mathf.DeltaAngle(nowYaw, yaw_deg)) <= SameDegrees;

        // The step's sidebar chip for one object
        public static (string word, UiTone tone) Chip(bool realObject, KeptPlace kept, string objectId, DateTime? calibrated, bool seenNow, Vector2 nowXY, float nowYaw)
        {
            if (!realObject) return ("", UiTone.Resting);
            if (kept == null || !kept.Holds(objectId, calibrated)) return ("To do", UiTone.Caution);
            if (!seenNow) return ("Kept", UiTone.Safe);
            return kept.SameAs(nowXY, nowYaw) ? ("Kept", UiTone.Safe) : ("Moved", UiTone.Caution);
        }
    }
}
