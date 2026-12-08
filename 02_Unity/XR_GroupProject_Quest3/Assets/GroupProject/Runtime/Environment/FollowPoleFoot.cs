using UnityEngine;

namespace XRE.GroupProject
{
    // Keeps the Kinect stand's feet under its pole
    public sealed class FollowPoleFoot : MonoBehaviour
    {
        [SerializeField] Transform pole;

        void LateUpdate()
        {
            if (pole == null) return;
            Vector3 p = pole.position;
            transform.position = new Vector3(p.x, transform.position.y, p.z);
        }
    }
}
