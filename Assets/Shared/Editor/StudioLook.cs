using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;


// The studio look of the module simulations (design_notes.md section 5, "Look"): light stage that fades into fog of the
// same colour, a warm key spot and a cool rim light, studio reflections, the shared post-processing profile; plus
// helpers to make Lit/Unlit/transparent material assets in a simulation's own folder.
//
// Added for the second simulation (Inertia, 2026-12-10) as the first step of "move ApplyLook to Shared/Editor"
// (section 1, Adding a simulation, step 2). The values are PrecessionSceneSetup.ApplyLook's, copied; the precession's
// menu still uses its own copy. Switching it over is left for a session in which its scene can be checked in the editor.
// This class only READS the shared stage assets: PrecessionSceneSetup.ApplyPostProcessing deletes and recreates the
// volume profile, which would give it a new GUID; doing that from here would cut the precession scene's reference.
public static class StudioLook {
    public const string VolumeProfilePath = "Assets/Shared/ModuleVolumeProfile.asset";
    public const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";
    public const string FloorMaterialPath = "Assets/Shared/Materials/ModuleFloor.mat";
    public const string LabelMaterialPath = "Assets/Shared/Materials/ModuleLabel.mat";
    public const string DashedLineMaterialPath = "Assets/Shared/Materials/ModuleDashedLine.mat";

    // stage: background = fog colour, so the floor fades into it from every camera angle
    public static readonly Color32 StageColor = new Color32(222, 227, 233, 255);

    public static Material FloorMaterial => AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
    public static Material LabelMaterial => AssetDatabase.LoadAssetAtPath<Material>(LabelMaterialPath);
    public static Material DashedLineMaterial => AssetDatabase.LoadAssetAtPath<Material>(DashedLineMaterialPath);


    // fog, ambient, reflections, the camera's background and post-processing, the key and rim lights
    // (focus: the point the key light aims at, usually the apparatus' centre)
    public static void Apply(Camera cam, Light key, Light rim, Volume volume, Vector3 focus) {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = StageColor;
        RenderSettings.fogStartDistance = 2.6f;
        RenderSettings.fogEndDistance = 7f;

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = StageColor;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        key.type = LightType.Spot;
        key.transform.position = focus + new Vector3(0.35f, 1.0f, -0.35f);
        key.transform.LookAt(focus);
        key.color = new Color32(255, 246, 234, 255);                                // slightly warm
        key.intensity = 5f;
        key.range = 4f;
        key.spotAngle = 70f;
        key.innerSpotAngle = 30f;
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.65f;

        rim.type = LightType.Directional;
        rim.color = new Color32(230, 238, 255, 255);                                // slightly cool
        rim.intensity = 0.8f;
        rim.shadows = LightShadows.None;

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color32(190, 197, 208, 255);
        RenderSettings.ambientEquatorColor = new Color32(165, 172, 182, 255);
        RenderSettings.ambientGroundColor = new Color32(110, 114, 120, 255);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.9f;

        volume.isGlobal = true;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
    }


    // ---- material assets in a simulation's folder (created if missing, values always set) ----

    public static Material Lit(string folder, string name, Color color, float metallic, float smoothness) {
        Material mat = Asset(folder, name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetColor("_EmissionColor", Color.black);
        mat.DisableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // exactly the colour, no shading (helpers: arrows, lines, plot marks)
    public static Material Unlit(string folder, string name, Color color) {
        Material mat = Asset(folder, name, "Universal Render Pipeline/Unlit");
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // alpha from the colour; both faces unless cullBack; no depth write, so what is inside stays visible
    public static Material Transparent(string folder, string name, Color color, bool lit, bool cullBack, float smoothness = 0.5f) {
        Material mat = Asset(folder, name, lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit");
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)(cullBack ? CullMode.Back : CullMode.Off));
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetColor("_BaseColor", color);
        if (lit) {
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Asset(string folder, string name, string shader) {
        string path = $"{folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) {
            mat = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        } else if (mat.shader == null || mat.shader.name != shader) {
            mat.shader = Shader.Find(shader);
        }
        return mat;
    }
}
