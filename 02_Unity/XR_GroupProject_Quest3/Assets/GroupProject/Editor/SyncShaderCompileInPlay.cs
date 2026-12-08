using UnityEditor;

namespace XRE.GroupProject.EditorTools
{
    [InitializeOnLoad]
    static class SyncShaderCompileInPlay
    {
        static SyncShaderCompileInPlay()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) ShaderUtil.allowAsyncCompilation = false;
                else if (state == PlayModeStateChange.ExitingPlayMode) ShaderUtil.allowAsyncCompilation = true;
            };
        }
    }
}
