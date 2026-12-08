using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // Joins the headset's menu host to the laptop menu
    static class HeadsetMenuBinding
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Bind()
        {
            HeadsetMenuPanel.Picture = () => MainMenu.Picture;
            HeadsetMenuPanel.Wanted = () => MainMenu.HeadsetWanted;
            HeadsetMenuPanel.Point = (pointer, uv, pressed, scroll) => MainMenu.PointAt(pointer, uv, pressed, scroll);
            HeadsetMenuPanel.ControlAt = MainMenu.ControlAt;       // hand rays' larger hit areas
            HeadsetMenuPanel.ShownChanged -= Shown;
            HeadsetMenuPanel.ShownChanged += Shown;
        }

        static void Shown(bool on) => QuestSetup.HeadsetPanelShown = on;
    }
}
