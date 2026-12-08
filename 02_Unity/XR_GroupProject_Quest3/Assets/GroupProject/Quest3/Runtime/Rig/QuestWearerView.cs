using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // What the wearer sees of themselves
    public sealed class QuestWearerView : MonoBehaviour
    {
        // The self-avatar's layer
        public const int SelfLayer = 26;

        [SerializeField] Camera head;

        public void Setup(Camera headCamera) => head = headCamera;

        void LateUpdate() => KeepSelfAvatarOut();

        // The headset's camera leaves the self-avatar's layer out
        public void KeepSelfAvatarOut()
        {
            var menu = HeadsetMenuPanel.Instance;
            if (head != null && !(menu != null && menu.Up)) head.cullingMask &= ~(1 << SelfLayer);
        }
    }
}
