using UnityEngine;

namespace XRE.GroupProject
{
    // The panel in the Quest version, while HeadsetLinkStatus.Active
    public sealed partial class TrainerTablet
    {
        public const float RealRoomTabX = StayTabX, QuestRecentreX = (TabletWidth - RecentreTabWidth) / 2f;
        public const string RealRoomWords = "Real room";

        RectTransform wandsTabRoot;
        FrameTabView realRoomTab;
        bool? questFrame;
        bool listensForBack;

        public bool RealRoomShown => realRoomTab != null && realRoomTab.Root.gameObject.activeInHierarchy && realRoomTab.On == true;
        public RectTransform RealRoomTab => realRoomTab?.Root;

        void UpdateQuestFrame()
        {
            if (frameControls == null) return;
            bool quest = HeadsetLinkStatus.Active;
            if (quest && realRoomTab == null)
            {
                realRoomTab = FrameTab("Real Room", RealRoomWords, RealRoomTabX, TabletHeight, true, () => QuestSetup.ChooseRealRoom(!QuestSetup.RealRoom));
                realRoomTab.Root.gameObject.SetActive(false);
            }
            if (realRoomTab != null) SetTab(realRoomTab, QuestSetup.RealRoom);
            if (quest && !listensForBack)
            {
                listensForBack = true;
                QuestSetup.Back += BackPressed;
            }
            if (questFrame == quest) return;
            questFrame = quest;
            if (wandsTabRoot != null) wandsTabRoot.gameObject.SetActive(!quest);
            if (predictTab != null) predictTab.Root.gameObject.SetActive(!quest);
            if (realRoomTab != null) realRoomTab.Root.gameObject.SetActive(quest);
            if (recentreTab != null)
            {
                var r = (RectTransform)recentreTab.transform;
                r.anchoredPosition = new Vector2(quest ? QuestRecentreX : RecentreTabX, r.anchoredPosition.y);
            }
        }

        // B or Y
        public bool PressBack()
        {
            if (this == null || !isActiveAndEnabled) return false;
            foreach (var b in GetComponentsInChildren<UnityEngine.UI.Button>(false))
            {
                if (b.name != "Corner" || !b.interactable || !b.isActiveAndEnabled) continue;
                var skin = b.GetComponent<UiSkin>();
                if (skin == null || skin.Text == null || skin.Text.text != "Back") continue;
                b.onClick.Invoke();
                return true;
            }
            return false;
        }

        void BackPressed() => PressBack();

        void OnDestroy()
        {
            if (listensForBack) QuestSetup.Back -= BackPressed;
        }

        // Home's tracking chip
        public static (string word, UiTone tone) QuestBodyChip((string word, UiTone tone) body)
        {
            if (!HeadsetLinkStatus.Active) return body;
            if (!HeadsetLinkStatus.HasLink) return ("Look at the board", UiTone.Accent);
            return HeadsetLinkStatus.State == HeadsetLinkStatus.LinkState.Check ? ("Check the link", UiTone.Caution) : body;
        }
    }
}
