using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
static class SceneViewFullscreenPreview
{
    const string RendererGuid = "f288ae1f4751b564a96ac7587541f7a2";
    const string MaterialGuid = "3e633d557fd740d47a6f2364e07d01cf";
    static FullScreenPassRendererFeature muted;
    static Camera sceneCamera;

    static SceneViewFullscreenPreview()
    {
        RenderPipelineManager.beginCameraRendering += Begin;
        RenderPipelineManager.endCameraRendering += End;
        AssemblyReloadEvents.beforeAssemblyReload += Restore;
    }

    static void Begin(ScriptableRenderContext context, Camera camera)
    {
        Restore();
        if (camera.cameraType != CameraType.SceneView)
            return;

        var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(MaterialGuid));
        if (material == null)
            return;

        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(RendererGuid)))
        {
            if (asset is FullScreenPassRendererFeature feature && feature.isActive && feature.passMaterial == material)
            {
                muted = feature;
                sceneCamera = camera;
                feature.SetActive(false);
                break;
            }
        }
    }

    static void End(ScriptableRenderContext context, Camera camera)
    {
        if (camera == sceneCamera)
            Restore();
    }

    static void Restore()
    {
        if (muted != null)
            muted.SetActive(true);
        muted = null;
        sceneCamera = null;
    }
}
