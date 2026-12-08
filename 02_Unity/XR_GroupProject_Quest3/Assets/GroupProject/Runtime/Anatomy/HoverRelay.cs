using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace XRE.GroupProject.Anatomy
{
    // Reports when the ray or the mouse comes onto a UI element and leaves it
    public sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<bool> Changed;
        public bool Over { get; private set; }

        public void OnPointerEnter(PointerEventData e)
        {
            Over = true;
            Changed?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            Over = false;
            Changed?.Invoke(false);
        }

        void OnDisable()
        {
            if (!Over) return;
            Over = false;
            Changed?.Invoke(false);
        }
    }
}
