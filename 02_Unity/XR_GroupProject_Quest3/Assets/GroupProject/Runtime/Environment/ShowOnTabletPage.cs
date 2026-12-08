using UnityEngine;

namespace XRE.GroupProject
{
    // Shows an object only while the tablet is on one page
    public sealed class ShowOnTabletPage : MonoBehaviour
    {
        [SerializeField] TrainerTablet tablet;
        [SerializeField] TrainerTablet.Page page = TrainerTablet.Page.Calibration;
        [SerializeField] GameObject target;

        void Update()
        {
            if (target == null) return;
            bool show = tablet != null && (tablet.Current == page || tablet.SetupPage == page);
            if (target.activeSelf != show) target.SetActive(show);
        }
    }
}
