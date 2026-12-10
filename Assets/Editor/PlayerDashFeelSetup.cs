using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Tools > Player > Set Up Dash Effects
// Creates what the dash effects need (textures and materials) in Assets/VFX/Dash, fills in the sounds, and puts
// PlayerDashEffects on the Player and CameraFeel on its FreeLook Camera inside Player.prefab.
// Safe to run again: existing assets are updated in place and components are only added once.
public static class PlayerDashFeelSetup
{
    const string PlayerPrefabPath = "Assets/Prefabs Player/Player.prefab";
    const string Folder = "Assets/VFX/Dash";
    const string DotPath = Folder + "/DashSoftDot.png";
    const string StarPath = Folder + "/DashGlintStar.png";
    const string GlintPath = Folder + "/DashGlint.mat";
    const string DustPath = Folder + "/DashDust.mat";
    const string GhostPath = Folder + "/DashAfterimage.mat";
    const string OldGlowPath = Folder + "/DashGlow.mat"; // from the earlier (glowing) version of the dash

    const string Footsteps = "Assets/Sounds/SoundEffects/Footsteps Mini Sound Pack/";
    const string Whooshes = "Assets/Sounds/SoundEffects/Whooshes SFX/Short/Standard/";
    const string CreakPath = "Assets/Sounds/SoundEffects/Cinematic Effects/Plastic/Gregor Quendel - Designed Plastic - Elements - Creaking 04.wav";

    [MenuItem("Tools/Player/Set Up Dash Effects")]
    public static void Setup()
    {
        if (!AssetDatabase.IsValidFolder("Assets/VFX")) AssetDatabase.CreateFolder("Assets", "VFX");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/VFX", "Dash");

        Texture2D dot = MakeTexture(DotPath, SoftDot);
        Texture2D star = MakeTexture(StarPath, Star);
        Material glint = MakeParticleMaterial(GlintPath, star, additive: true);
        Material dust = MakeParticleMaterial(DustPath, dot, additive: false);
        Material ghost = MakeGhostMaterial();
        if (AssetDatabase.LoadAssetAtPath<Material>(OldGlowPath) != null) AssetDatabase.DeleteAsset(OldGlowPath);

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var effects = root.GetComponent<PlayerDashEffects>();
            if (effects == null) effects = root.AddComponent<PlayerDashEffects>();
            effects.glintMaterial = glint;
            effects.dustMaterial = dust;
            effects.ghostMaterial = ghost;
            effects.windupClicks = Clips(Footsteps + "Plastic_001.wav", Footsteps + "Plastic_004.wav");
            effects.launchTocks = Clips(Footsteps + "Plastic_002.wav", Footsteps + "Plastic_003.wav", Footsteps + "Plastic_005.wav");
            effects.launchWhooshes = Clips(Whooshes + "MOVEActv_Short_HA_WHOOSH_01.wav", Whooshes + "MOVEActv_Short_HA_WHOOSH_08.wav", Whooshes + "MOVEActv_Short_HA_WHOOSH_11.wav");
            effects.stopTocks = Clips(Footsteps + "Plastic_001.wav", Footsteps + "Plastic_002.wav", Footsteps + "Plastic_003.wav", Footsteps + "Plastic_004.wav", Footsteps + "Plastic_005.wav");
            effects.stopSqueaks = Clips(Footsteps + "Rubber_01.wav", Footsteps + "Rubber_02.wav", Footsteps + "Rubber_03.wav", Footsteps + "Rubber_04.wav", Footsteps + "Rubber_05.wav");
            effects.stopCreak = AssetDatabase.LoadAssetAtPath<AudioClip>(CreakPath);

            var vcam = root.GetComponentInChildren<Unity.Cinemachine.CinemachineCamera>(true);
            if (vcam == null) Debug.LogWarning("PlayerDashFeelSetup: no CinemachineCamera in the Player prefab; the camera jolt is not added.");
            else if (vcam.GetComponent<CameraFeel>() == null) vcam.gameObject.AddComponent<CameraFeel>();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("PlayerDashFeelSetup: dash effects set up on " + PlayerPrefabPath);
    }

    static AudioClip[] Clips(params string[] paths)
    {
        var clips = new List<AudioClip>();
        foreach (string path in paths)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) clips.Add(clip);
            else Debug.LogWarning("PlayerDashFeelSetup: sound not found: " + path);
        }
        return clips.ToArray();
    }

    // A white dot that fades out softly toward its edge (alpha). x, y are -1..1 across the texture.
    static float SoftDot(float x, float y)
    {
        float r = Mathf.Clamp01(Mathf.Sqrt(x * x + y * y));
        return Mathf.Pow(1f - r, 2f);
    }

    // A four-point star: a bright core with two thin rays crossing it, like light glancing off a glossy surface.
    static float Star(float x, float y)
    {
        float r = Mathf.Sqrt(x * x + y * y);
        float core = Mathf.Pow(Mathf.Clamp01(1f - r / 0.35f), 2f);
        float rayH = Mathf.Exp(-Mathf.Abs(y) * 40f) * Mathf.Clamp01(1f - Mathf.Abs(x));
        float rayV = Mathf.Exp(-Mathf.Abs(x) * 40f) * Mathf.Clamp01(1f - Mathf.Abs(y));
        return Mathf.Clamp01(core + rayH + rayV);
    }

    static Texture2D MakeTexture(string path, System.Func<float, float, float> alpha)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
            texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(u, v)));
        }
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MakeParticleMaterial(string path, Texture2D texture, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material material = LoadOrCreate(path, shader);
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        SetTransparent(material, additive);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    static Material MakeGhostMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material material = LoadOrCreate(GhostPath, shader);
        material.SetColor("_BaseColor", new Color(0.6f, 0.47f, 0.32f, 0.3f));
        SetTransparent(material, additive: false); // a faded print, not a glow: normal see-through blending
        material.SetFloat("_Cull", 2f);   // back faces hidden, so the copy doesn't look inside-out
        // (PlayerDashEffects turns depth writing on for its runtime copy: URP resets it on transparent material assets.)
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    static Material LoadOrCreate(string path, Shader shader)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (material.shader != shader) material.shader = shader;
        return material;
    }

    // URP transparent surface: either additive (glint) or normal alpha blending (dust, afterimages).
    static void SetTransparent(Material material, bool additive)
    {
        material.SetFloat("_Surface", 1f);                 // Transparent
        material.SetFloat("_Blend", additive ? 2f : 0f);   // 2 = Additive, 0 = Alpha
        material.SetFloat("_ZWrite", 0f);
        // Let URP's own material code set the blend factors, keywords and render queue from those values.
        UnityEditor.BaseShaderGUI.SetMaterialKeywords(material);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }
}
