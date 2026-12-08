using UnityEngine;

namespace XRE.GroupProject
{
    // Calls Tick every frame while its object is shown, and Hidden when it is hidden or removed
    public sealed class UiTicker : MonoBehaviour
    {
        public System.Action Tick, Hidden;

        void Update() => Tick?.Invoke();

        void OnDisable() => Hidden?.Invoke();
    }
}
