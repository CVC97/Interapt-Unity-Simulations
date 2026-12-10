using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;


// The inertia simulation's scene (Assets/Inertia/InertiaScene.unity), built by one menu item:
//   Inertia → Create scene     (rerunnable) builds the scene from scratch and saves it over the old one (the .meta and
//                              so the GUID stay); also (re)creates the materials in Assets/Inertia/Materials.
//   Inertia → Build web version   (SimBuild)
// Unlike the precession, the apparatus, the bodies and the helpers are built at runtime in code (TorsionView,
// WheelView, OverlayPanels, from the physics' BodyCatalog), so the scene holds only the skeleton: cameras, lights,
// floor, the stage roots with their components, the bridge, and the material references (InertiaLook).
// The studio look comes from Assets/Shared/Editor/StudioLook (read-only on the shared stage assets).
public static class InertiaSceneSetup {
    private const string Folder = "Assets/Inertia";
    private const string MaterialFolder = "Assets/Inertia/Materials";
    public const string ScenePath = "Assets/Inertia/InertiaScene.unity";
    private const int UiLayer = 5;

    private static readonly Color Graphite = new Color32(70, 75, 85, 255);
    private static readonly Color ForstGruen = new Color32(37, 105, 81, 255);
    private static readonly Color UniBlau1 = new Color32(21, 50, 104, 255);
    private static readonly Color UniBlau3 = new Color32(0, 145, 200, 255);
    private static readonly Color PhysikGelb = new Color32(253, 166, 66, 255);


    [MenuItem("Inertia/Create scene")]
    public static void CreateScene() {
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- materials ----
        var look = new GameObject("Sim");
        var simTime = look.AddComponent<SimulationTime>();
        var sim = look.AddComponent<InertiaSim>();
        var materials = look.AddComponent<InertiaLook>();
        materials.wood = StudioLook.Lit(MaterialFolder, "InertiaWood", new Color32(150, 104, 68, 255), 0f, 0.18f);
        materials.steel = StudioLook.Lit(MaterialFolder, "InertiaSteel", new Color32(215, 217, 220, 255), 1f, 0.7f);
        materials.aluminium = StudioLook.Lit(MaterialFolder, "InertiaAluminium", new Color32(185, 190, 196, 255), 0.9f, 0.5f);
        materials.brass = StudioLook.Lit(MaterialFolder, "InertiaBrass", new Color32(181, 148, 80, 255), 0.85f, 0.42f);
        materials.dark = StudioLook.Lit(MaterialFolder, "InertiaDark", new Color32(48, 50, 56, 255), 0f, 0.25f);
        materials.paper = StudioLook.Lit(MaterialFolder, "InertiaPaper", new Color32(246, 244, 238, 255), 0f, 0.1f);
        materials.spring = StudioLook.Unlit(MaterialFolder, "InertiaSpring", new Color32(150, 118, 62, 255));
        materials.ellipsoid = StudioLook.Transparent(MaterialFolder, "InertiaEllipsoid", WithAlpha(ForstGruen, 0.38f), true, true, 0.6f);
        materials.theta = StudioLook.Unlit(MaterialFolder, "InertiaTheta", ForstGruen);
        materials.tangentPlane = StudioLook.Transparent(MaterialFolder, "InertiaTangentPlane", WithAlpha(ForstGruen, 0.22f), false, false);
        materials.axisLine = StudioLook.DashedLineMaterial;
        materials.graphite = StudioLook.Unlit(MaterialFolder, "InertiaGraphite", Graphite);
        materials.arrowL = StudioLook.Unlit(MaterialFolder, "InertiaArrowL", UniBlau3);
        materials.arrowOmega = StudioLook.Unlit(MaterialFolder, "InertiaArrowOmega", UniBlau1);
        materials.arrowD = StudioLook.Unlit(MaterialFolder, "InertiaArrowD", PhysikGelb);
        materials.panel = StudioLook.Transparent(MaterialFolder, "InertiaPanel", new Color(1f, 1f, 1f, 0.92f), false, false);
        materials.panelLine = StudioLook.Unlit(MaterialFolder, "InertiaPanelLine", Graphite);
        materials.panelGrid = StudioLook.Unlit(MaterialFolder, "InertiaPanelGrid", new Color32(212, 216, 222, 255));
        materials.panelPoint = StudioLook.Unlit(MaterialFolder, "InertiaPanelPoint", ForstGruen);
        materials.panelHighlight = StudioLook.Unlit(MaterialFolder, "InertiaPanelHighlight", UniBlau1);
        materials.font = TMP_Settings.defaultFontAsset;
        materials.labelOverlay = StudioLook.LabelMaterial;
        AssetDatabase.SaveAssets();

        // ---- cameras ----
        var stage = new GameObject("Stage").transform;
        var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
        Camera cam = camObject.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 20f;
        cam.fieldOfView = 40f;
        cam.cullingMask = ~(1 << UiLayer);
        var camData = camObject.AddComponent<UniversalAdditionalCameraData>();
        var orbit = camObject.AddComponent<OrbitCamera>();
        var o = new SerializedObject(orbit);
        o.FindProperty("target").objectReferenceValue = stage;
        o.FindProperty("targetOffset").vector3Value = new Vector3(0f, 0.55f, 0f);
        o.FindProperty("yaw").floatValue = 35f;
        o.FindProperty("pitch").floatValue = 22f;
        o.FindProperty("distance").floatValue = 0.9f;
        o.FindProperty("minPitch").floatValue = -10f;
        o.FindProperty("maxPitch").floatValue = 85f;
        o.FindProperty("minDistance").floatValue = 0.35f;
        o.FindProperty("maxDistance").floatValue = 2.0f;
        o.ApplyModifiedPropertiesWithoutUndo();
        camObject.transform.position = new Vector3(0, 0.8f, -0.9f);
        var rimObject = new GameObject("RimLight");
        rimObject.transform.SetParent(camObject.transform, false);
        rimObject.transform.localRotation = Quaternion.Euler(30f, 180f, 0f);       // from behind the subject towards the camera
        Light rim = rimObject.AddComponent<Light>();

        // the overlay: an orthographic camera far below the stage that renders only the UI layer, stacked on top
        var overlayObject = new GameObject("Overlay Camera");
        overlayObject.transform.position = new Vector3(0f, -100f, 0f);
        Camera overlay = overlayObject.AddComponent<Camera>();
        overlay.orthographic = true;
        overlay.orthographicSize = 1f;
        overlay.nearClipPlane = 0.1f;
        overlay.farClipPlane = 5f;
        overlay.cullingMask = 1 << UiLayer;
        var overlayData = overlayObject.AddComponent<UniversalAdditionalCameraData>();
        overlayData.renderType = CameraRenderType.Overlay;
        overlayData.renderPostProcessing = false;
        camData.cameraStack.Add(overlay);
        var panelsObject = new GameObject("Panels");
        panelsObject.transform.SetParent(overlayObject.transform, false);
        panelsObject.transform.localPosition = new Vector3(0f, 0f, 1f);
        panelsObject.layer = UiLayer;
        var panels = panelsObject.AddComponent<OverlayPanels>();
        Wire(panels, ("sim", sim), ("look", materials), ("overlayCamera", overlay));

        // ---- light, floor, volume ----
        var keyObject = new GameObject("KeyLight");
        Light key = keyObject.AddComponent<Light>();
        var volume = new GameObject("Module Volume").AddComponent<Volume>();
        StudioLook.Apply(cam, key, rim, volume, new Vector3(0f, 0.5f, 0f));
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        floor.transform.localScale = new Vector3(30f, 0.001f, 30f);
        floor.transform.position = new Vector3(0f, -0.0005f, 0f);
        floor.GetComponent<MeshRenderer>().sharedMaterial = StudioLook.FloorMaterial;

        // ---- the apparatus (built at runtime) and the bridge ----
        var torsion = new GameObject("Torsion");
        torsion.transform.SetParent(stage, false);
        Wire(torsion.AddComponent<TorsionView>(), ("sim", sim), ("look", materials));
        var wheel = new GameObject("Wheel");
        wheel.transform.SetParent(stage, false);
        Wire(wheel.AddComponent<WheelView>(), ("sim", sim), ("look", materials));
        Wire(sim, ("simTime", simTime), ("orbitCamera", orbit));
        var bridgeObject = new GameObject("WebBridge");                         // the SendMessage target's name
        Wire(bridgeObject.AddComponent<InertiaWebBridge>(), ("sim", sim), ("simTime", simTime));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"Inertia scene created: {ScenePath}");
    }

    // for the command line: Unity -batchmode -executeMethod InertiaSceneSetup.CreateSceneFromCommandLine
    public static void CreateSceneFromCommandLine() {
        try {
            CreateScene();
            EditorApplication.Exit(0);
        } catch (System.Exception e) {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }


    private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    private static void Wire(Object component, params (string field, Object value)[] refs) {
        var so = new SerializedObject(component);
        foreach (var (field, value) in refs) {
            SerializedProperty p = so.FindProperty(field);
            if (p == null) {
                Debug.LogError($"InertiaSceneSetup: {component.GetType().Name} has no field \"{field}\"");
                continue;
            }
            p.objectReferenceValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
