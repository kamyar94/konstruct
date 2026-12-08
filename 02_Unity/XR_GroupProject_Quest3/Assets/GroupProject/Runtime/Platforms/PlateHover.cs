using UnityEngine;
using UnityEngine.EventSystems;

namespace XRE.GroupProject
{
    // Tells a figure platform's controls a pointer is on them so they stay up while in use
    public sealed class PlateHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        int inside;

        public bool Pointed => inside > 0;

        public void OnPointerEnter(PointerEventData eventData) => inside++;

        public void OnPointerExit(PointerEventData eventData) => inside = Mathf.Max(0, inside - 1);

        void OnDisable() => inside = 0;
    }
}
