using UnityEditor;
using UnityEngine;

namespace XRE.GroupProject.EditorTools
{
    public sealed class IteSceneVR : IteSceneVariant
    {
        public override string SceneName => "ITE_Final_VR";
        public override IteScene.Kind Kind => IteScene.Kind.VR;

        public override void Build(IteBuildContext ctx)
        {
            FigurePlatforms.Build(ctx.Root, ctx.Learner, ctx.Ghost, ctx.Demonstrator,
                AssetDatabase.LoadAssetAtPath<Material>("Assets/GroupProject/Materials/Skeleton.mat"));

            Transform anchor = FindDeep(ctx.Room, "Stand Teleport Anchor");
            if (anchor != null) Object.DestroyImmediate(anchor.gameObject);
            StandKnob.Build(FindDeep(ctx.Room, "Stand Point"));
        }

        static Transform FindDeep(Transform parent, string name)
        {
            if (parent == null) return null;
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
