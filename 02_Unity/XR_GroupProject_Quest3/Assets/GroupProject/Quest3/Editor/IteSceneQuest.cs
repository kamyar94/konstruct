using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using XRE.GroupProject.EditorTools;

namespace XRE.GroupProject.Quest3.EditorTools
{
    public sealed class IteSceneQuest : IteSceneVariant
    {
        public const string Path = "Assets/GroupProject/Quest3/Scenes/ITE_Quest.unity";
        const string Models = "Packages/com.meta.xr.sdk.core/Meshes/MetaQuestTouchPlus/";

        public static readonly IteSceneQuest Quest = new IteSceneQuest();

        public override string SceneName => "ITE_Quest";
        public override IteScene.Kind Kind => IteScene.Kind.VR;
        public override string ScenePath => Path;

        [MenuItem("ITE/Build ITE_Quest (Quest 3)", priority = 4)]
        public static void BuildQuest()
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            GroupProjectSetup.BuildScene(Quest);
        }

        // Batch
        public static void BatchBuild() => BuildQuest();

        public override void Build(IteBuildContext ctx)
        {
            new IteSceneVR().Build(ctx);

            var origin = ctx.Rig != null ? ctx.Rig.GetComponent<XROrigin>() : null;
            if (origin == null)
            {
                Debug.LogError("[XRE] ITE_Quest: no XR Origin in the shared build");
                return;
            }
            Transform left = Find(origin.transform, "Left Controller"), right = Find(origin.transform, "Right Controller");
            var leftModel = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "MetaQuestTouchPlus_Left.fbx");
            var rightModel = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "MetaQuestTouchPlus_Right.fbx");
            if (leftModel == null || rightModel == null)
                Debug.LogWarning("[XRE] ITE_Quest: Meta's Touch Plus models not found; XRI's controller models are drawn instead");

            var rig = origin.GetComponent<QuestRig>() ?? origin.gameObject.AddComponent<QuestRig>();
            rig.Setup(origin, left, right, leftModel, rightModel);
            EditorUtility.SetDirty(rig);
            Debug.Log($"[XRE] ITE_Quest: Quest rig on '{origin.name}' (controllers {(left != null ? "left" : "-")}/{(right != null ? "right" : "-")}, " +
                      $"Touch Plus models {(leftModel != null && rightModel != null ? "found" : "missing")})");
        }

        static Transform Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
    }
}
