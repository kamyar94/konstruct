using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Threading;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace XRE.GroupProject.Quest3
{
    // The Quest's own camera as one more camera for the object markers
    public sealed class QuestFrameSender : MonoBehaviour
    {
        public const float EverySeconds = 0.5f, InViewEverySeconds = 0.1f, InViewSeconds = 1.5f;
        public const int JpegQuality = 85;

        QuestCameraFeed subscribed;
        float lastSent = -10f, lastCodesAt = -10f;
        volatile bool sending;
        byte[] pixels;                                  // reused

        public int Sent { get; private set; }
        public string LastAnswer { get; private set; } = "";

        void Update()
        {
            var feed = QuestCameraFeed.Instance;
            if (feed == subscribed) return;
            if (subscribed != null) subscribed.FrameReady -= OnFrame;
            subscribed = feed;
            if (feed != null) feed.FrameReady += OnFrame;
        }

        void OnDestroy()
        {
            if (subscribed != null) subscribed.FrameReady -= OnFrame;
        }

        void OnFrame(QuestCameraFrame f)
        {
            float every = Time.unscaledTime - lastCodesAt < InViewSeconds ? InViewEverySeconds : EverySeconds;
            if (sending || Time.unscaledTime - lastSent < every || !f.Still) return;
            var link = QuestRoomLink.Instance;
            if (link == null || link.Pressing || !link.HasApplied || !ObjectService.Answering) return;
            var cal = KinectCalibration();
            if (cal == null || subscribed == null) return;
            byte[] jpgNow = null;
            int w = f.Width, h = f.Height;
            var colors = subscribed.Colors();
            bool raw = colors.IsCreated && w > 0 && h > 0 && colors.Length == w * h;
            if (raw)
            {
                if (pixels == null || pixels.Length != w * h * 4) pixels = new byte[w * h * 4];
                colors.Reinterpret<byte>(4).CopyTo(pixels);
            }
            else
            {
                jpgNow = subscribed.EncodeJpg(JpegQuality);
                if (jpgNow == null) return;
            }
            var buffer = pixels;
            lastSent = Time.unscaledTime;
            var inKinect = CameraInKinect(f.PoseTracking, link.AppliedRigid, KinectToRoom(cal));
            var c = CultureInfo.InvariantCulture;
            string url = ObjectService.Settings.service.TrimEnd('/') + "/quest_frame?K=" +
                string.Format(c, "{0:R},{1:R},{2:R},{3:R}", f.Fx, f.Fy, f.Cx, f.Cy) +
                "&R=" + string.Join(",", Array.ConvertAll(inKinect.R, v => v.ToString("R", c))) +
                "&t=" + string.Format(c, "{0:R},{1:R},{2:R}", inKinect.T[0], inKinect.T[1], inKinect.T[2]) +
                "&age_ms=" + ((int)Math.Max(0, (Time.realtimeSinceStartupAsDouble - f.Time) * 1000)).ToString(c);
            sending = true;
            new Thread(() =>
            {
                string answer;
                bool codes = false;
                try
                {
                    byte[] jpg = jpgNow ?? ImageConversion.EncodeArrayToJPG(buffer, GraphicsFormat.R8G8B8A8_UNorm, (uint)w, (uint)h, 0, JpegQuality);
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "POST";
                    req.ContentType = "image/jpeg";
                    req.ContentLength = jpg.Length;
                    req.Timeout = 2000;
                    req.Proxy = null;
                    using (var s = req.GetRequestStream()) s.Write(jpg, 0, jpg.Length);
                    using (var resp = req.GetResponse())
                    using (var r = new StreamReader(resp.GetResponseStream())) answer = r.ReadToEnd();
                    codes = HasCodes(answer);
                }
                catch (Exception e)
                {
                    answer = e.Message;
                }
                LinkMainThread.Post(() =>
                {
                    LastAnswer = answer;
                    Sent++;
                    if (codes) lastCodesAt = Time.unscaledTime;
                });
                sending = false;
            }) { IsBackground = true, Name = "Quest picture to the objects" }.Start();
        }

        // Whether the service read any object code in the picture
        public static bool HasCodes(string answer)
        {
            try
            {
                return MiniJson.Parse(answer) is Dictionary<string, object> d && d.TryGetValue("codes", out var c) && c is List<object> l && l.Count > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // The Kinect's calibration in use
        public static KinectCalibration KinectCalibration()
        {
            var objs = TrainingObjects.Instance;
            if (objs != null && objs.Calibration != null) return objs.Calibration;
            var aligner = FindAnyObjectByType<RoomAligner>();
            return aligner != null ? aligner.CurrentCalibration : null;
        }

        // Kinect space to the room
        public static Rigid KinectToRoom(KinectCalibration cal)
        {
            var r = new double[9];
            var basis = new[] { Vector3.right, Vector3.up, Vector3.forward };
            for (int j = 0; j < 3; j++)
            {
                Vector3 col = cal.rotation * global::XRE.GroupProject.KinectCalibration.ToUnity(basis[j]);
                r[0 * 3 + j] = col.x;
                r[1 * 3 + j] = col.y;
                r[2 * 3 + j] = -col.z;
            }
            var t = cal.translation;
            return new Rigid { R = r, T = new double[] { t.x, t.y, -t.z } };
        }

        public static Rigid CameraInKinect(Pose questCamera, Rigid link, Rigid kinectToRoom)
        {
            var toCv = new Rigid { R = new double[] { 1, 0, 0, 0, -1, 0, 0, 0, -1 }, T = new double[3] };
            var inQuest = Rigid.FromUnity(questCamera) * toCv;
            return kinectToRoom.Inverse() * link * inQuest;
        }
    }
}
