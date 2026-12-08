using UnityEngine;

namespace XRE.GroupProject.EditorTools
{
    public sealed class IteSceneAR : IteSceneVariant
    {
        public override string SceneName => "ITE_Final_AR";
        public override IteScene.Kind Kind => IteScene.Kind.AR;

        public override void Build(IteBuildContext ctx)
        {
            var objects = ctx.Root.GetComponent<TrainingObjects>();
            if (objects == null) objects = ctx.Root.gameObject.AddComponent<TrainingObjects>();
            ctx.Set(objects, "flow", ctx.Flow);
            ctx.Set(objects, "aligner", ctx.Aligner);
            ctx.Set(objects, "trackingSpace", ctx.TrackingSpace);

            var ar = ctx.Root.gameObject.AddComponent<ArScene>();
            ctx.Set(ar, "room", ctx.Room);
            ctx.Set(ar, "trackingSpace", ctx.TrackingSpace);
        }
    }
}
