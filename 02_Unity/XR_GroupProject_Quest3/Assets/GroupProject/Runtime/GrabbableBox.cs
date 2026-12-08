using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace XRE.GroupProject
{
    // The virtual cardboard box
    [RequireComponent(typeof(Rigidbody))]
    public sealed class GrabbableBox : MonoBehaviour
    {
        public const float RestSeconds = 1.5f;
        public const float RestSpeed = 0.05f;
        public const float FarMetres = 1.6f;
        public const float NearHome = 0.2f;

        Vector3 homePosition;
        Quaternion homeRotation;
        Rigidbody body;
        XRBaseInteractable grab;
        float restingOutOfReach;

        public Vector3 HomePosition => homePosition;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRBaseInteractable>();
            homePosition = transform.position;
            homeRotation = transform.rotation;
        }

        void Update()
        {
            Vector3 p = transform.position;
            bool lost = p.y < -1f || (p - homePosition).sqrMagnitude > 100f;
            bool held = grab != null && grab.isSelected;
            bool resting = !held && body.linearVelocity.magnitude < RestSpeed;
            restingOutOfReach = resting && OutOfReach(p, homePosition, RoomBoundary.Active) ? restingOutOfReach + Time.deltaTime : 0f;
            if (restingOutOfReach >= RestSeconds) lost = true;
            var k = Keyboard.current;
            if (lost || (k != null && k.bKey.wasPressedThisFrame && !VirtualKeyboard.Typing)) ReturnHome();
        }

        // Whether a box lying at `position` is out of the person's reach
        public static bool OutOfReach(Vector3 position, Vector3 home, RoomBoundary boundary)
        {
            Vector3 d = position - home;
            d.y = 0f;
            if (d.magnitude < NearHome) return false;
            if (QuestBoundary.Known) return !QuestBoundary.ContainsWorld(position);
            if (boundary != null && boundary.Corners.Count >= 3) return !boundary.ContainsWorld(position);
            return d.magnitude > FarMetres;
        }

        public void ReturnHome()
        {
            restingOutOfReach = 0f;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(homePosition, homeRotation);
        }
    }
}
