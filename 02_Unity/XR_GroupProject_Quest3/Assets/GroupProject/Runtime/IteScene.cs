using UnityEngine;

namespace XRE.GroupProject
{
    // Which of the three ITE scenes is running
    public sealed class IteScene : MonoBehaviour
    {
        public enum Kind { VR, AR, Desktop }

        [SerializeField] Kind kind = Kind.VR;

        public static IteScene Instance { get; private set; }
        // The running scene's kind
        public static Kind Current => Instance != null ? Instance.kind : Kind.VR;

        public Kind SceneKind => kind;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
