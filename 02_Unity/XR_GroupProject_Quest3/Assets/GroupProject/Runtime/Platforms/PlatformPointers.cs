using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    // A pointer other than the wands' rays that points into the room and presses
    public interface IPlatformPointer
    {
        string Name { get; }
        // The ray into the room this frame, in world space
        bool TryGetRay(out Ray ray);
        bool Pressed { get; }
    }

    // The pointers the platforms listen to
    public static class PlatformPointers
    {
        static readonly List<IPlatformPointer> pointers = new List<IPlatformPointer>();

        public static IReadOnlyList<IPlatformPointer> All => pointers;

        public static void Register(IPlatformPointer pointer)
        {
            if (pointer != null && !pointers.Contains(pointer)) pointers.Add(pointer);
        }

        public static void Unregister(IPlatformPointer pointer) => pointers.Remove(pointer);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => pointers.Clear();
    }

    // The mouse in a window
    public sealed class MousePlatformPointer : IPlatformPointer
    {
        static readonly List<RaycastResult> hits = new List<RaycastResult>();
        PointerEventData eventData;
        EventSystem eventDataFor;

        public string Name => "Mouse";

        public static bool Wanted => IteScene.Current == IteScene.Kind.Desktop || !DesktopView.HeadsetRunning;

        public bool Pressed
        {
            get
            {
                var mouse = Mouse.current;
                return mouse != null && mouse.leftButton.isPressed;
            }
        }

        public bool TryGetRay(out Ray ray)
        {
            ray = default;
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null || !cam.isActiveAndEnabled) return false;
            Vector2 at = mouse.position.ReadValue();
            if (!cam.pixelRect.Contains(at)) return false;
            if (OverPanel(at)) return false;
            ray = cam.ScreenPointToRay(at);
            return true;
        }

        // Whether a panel's ray target lies under the cursor
        bool OverPanel(Vector2 at)
        {
            var events = EventSystem.current;
            if (events == null) return false;
            if (eventData == null || eventDataFor != events)
            {
                eventData = new PointerEventData(events);
                eventDataFor = events;
            }
            eventData.position = at;
            hits.Clear();
            events.RaycastAll(eventData, hits);
            for (int i = 0; i < hits.Count; i++)
                if (hits[i].gameObject != null && hits[i].module is UnityEngine.UI.GraphicRaycaster) return true;
            return false;
        }
    }
}
