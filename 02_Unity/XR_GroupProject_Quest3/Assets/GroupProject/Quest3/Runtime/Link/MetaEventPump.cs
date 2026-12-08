using System;
using System.Reflection;
using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // Passes the headset's answers to Meta's room-scan requests on, since no OVRManager runs
    public static class MetaEventPump
    {
        static int pumpedFrame = -1;
        static bool looked, works;
        static string why = "";
        static OVRPlugin.EventDataBuffer buffer = new OVRPlugin.EventDataBuffer();

        static MethodInfo discoveryComplete, discoveryResults, componentStatus, setBoolResult;
        static MethodInfo readDiscoveryComplete, readDiscoveryResults, readComponentStatus;

        public static int DiscoveriesAnswered { get; private set; }
        public static int ComponentsAnswered { get; private set; }
        public static bool Works { get { Look(); return works; } }
        public static string Why { get { Look(); return why; } }

        public static void Pump()
        {
            if (pumpedFrame == Time.frameCount) return;
            pumpedFrame = Time.frameCount;
            if (!OVRPlugin.initialized || OVRManager.instance != null) return;
            if (!Look()) return;
            for (int i = 0; i < 64 && OVRPlugin.PollEvent(ref buffer); i++)
            {
                try
                {
                    switch (buffer.EventType)
                    {
                        case OVRPlugin.EventType.SpaceDiscoveryResultsAvailable:
                            discoveryResults.Invoke(null, new[] { Read(readDiscoveryResults) });
                            break;
                        case OVRPlugin.EventType.SpaceDiscoveryComplete:
                            discoveryComplete.Invoke(null, new[] { Read(readDiscoveryComplete) });
                            DiscoveriesAnswered++;
                            break;
                        case OVRPlugin.EventType.SpaceSetComponentStatusComplete:
                        {
                            var data = Read(readComponentStatus);
                            var t = data.GetType();
                            ulong request = (ulong)t.GetField("RequestId").GetValue(data);
                            int result = Convert.ToInt32(t.GetField("Result").GetValue(data));
                            try { setBoolResult.Invoke(null, new object[] { request, result >= 0 }); }
                            catch (TargetInvocationException) { }
                            componentStatus.Invoke(null, new[] { data });
                            ComponentsAnswered++;
                            break;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[XRE] Meta events: one answer could not be passed on (" + buffer.EventType + "): " +
                                     (e.InnerException ?? e).Message);
                }
            }
        }

        static object Read(MethodInfo read) => read.Invoke(null, new object[] { buffer.EventData });

        static bool Look()
        {
            if (looked) return works;
            looked = true;
            try
            {
                var meta = typeof(OVRAnchor).Assembly;
                const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                var deserialize = meta.GetType("OVRDeserialize", true);
                var toStruct = deserialize.GetMethod("ByteArrayToStructure", S);
                Type Data(string name) => meta.GetType("OVRDeserialize+" + name, true);
                var completeData = Data("SpaceDiscoveryCompleteData");
                var resultsData = Data("SpaceDiscoveryResultsData");
                var statusData = Data("SpaceSetComponentStatusCompleteData");
                readDiscoveryComplete = toStruct.MakeGenericMethod(completeData);
                readDiscoveryResults = toStruct.MakeGenericMethod(resultsData);
                readComponentStatus = toStruct.MakeGenericMethod(statusData);
                discoveryComplete = Need(typeof(OVRAnchor).GetMethod("OnSpaceDiscoveryComplete", S, null, new[] { completeData }, null), "OVRAnchor.OnSpaceDiscoveryComplete");
                discoveryResults = Need(typeof(OVRAnchor).GetMethod("OnSpaceDiscoveryResultsAvailable", S, null, new[] { resultsData }, null), "OVRAnchor.OnSpaceDiscoveryResultsAvailable");
                componentStatus = Need(typeof(OVRAnchor).GetMethod("OnSpaceSetComponentStatusComplete", S, null, new[] { statusData }, null), "OVRAnchor.OnSpaceSetComponentStatusComplete");
                foreach (var m in typeof(OVRTask).GetMethods(S))
                {
                    if (m.Name != "SetResult" || !m.IsGenericMethodDefinition) continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(ulong)) { setBoolResult = m.MakeGenericMethod(typeof(bool)); break; }
                }
                Need(setBoolResult, "OVRTask.SetResult(ulong, T)");
                works = true;
            }
            catch (Exception e)
            {
                works = false;
                why = e.Message;
                Debug.LogWarning("[XRE] Meta events: the headset's answers to the room scan can't be read in this Meta version (" + why + ").");
            }
            return works;
        }

        static MethodInfo Need(MethodInfo m, string name) => m ?? throw new MissingMethodException(name + " is not in this Meta version");
    }
}
