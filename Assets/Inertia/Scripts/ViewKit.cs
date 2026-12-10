using TMPro;
using UnityEngine;
using UnityEngine.Rendering;


// Small building blocks for the views: mesh objects without colliders, line renderers, an arrow, a camera-facing label.
public static class ViewKit {
    public static Transform Empty(string name, Transform parent) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    public static MeshRenderer MeshObject(string name, Transform parent, Mesh mesh, Material material,
                                          Vector3 localPosition, Quaternion localRotation, Vector3 localScale, bool shadows = true) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = shadows;
        return r;
    }

    // a cylinder between two points (local coordinates of parent), radius r
    public static void Segment(Transform t, Vector3 from, Vector3 to, float radius) {
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 1e-6f) {
            t.localScale = Vector3.zero;
            return;
        }
        t.localPosition = (from + to) / 2;
        t.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
        t.localScale = new Vector3(2 * radius, len / 2, 2 * radius);
    }

    public static LineRenderer Line(string name, Transform parent, Material material, float width, bool worldSpace = false) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = worldSpace;
        line.sharedMaterial = material;
        line.widthMultiplier = width;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.numCapVertices = 2;
        line.positionCount = 0;
        return line;
    }

    public static TextMeshPro Text(string name, Transform parent, InertiaLook look, string text, float size, Color color,
                                   Material material = null, TextAlignmentOptions align = TextAlignmentOptions.Center) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshPro>();
        if (look.font != null) tmp.font = look.font;
        if (material != null) tmp.fontSharedMaterial = material;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(1f, 0.2f);
        return tmp;
    }

    public static void SetLayer(Transform t, int layer) {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayer(c, layer);
    }

    // the symbol with a small arrow above it, as the precession's labels (TMP rich text)
    public static string VectorSymbol(string symbol, float arrowHeightEm) =>
        $"<i>{symbol}</i><space=-0.55em><voffset={arrowHeightEm:0.##}em><size=55%>→</size></voffset>";
}


// A vector arrow built from the procedural cylinder and cone: shaft and head, unlit, no shadows.
public class SimpleArrow {
    public readonly Transform Root;
    private readonly Transform shaft, head;
    private readonly float shaftRadius, headRadius, headLength;
    public Vector3 Tip { get; private set; }
    public bool Visible { get; private set; }

    public SimpleArrow(string name, Transform parent, Material material, float shaftRadius = 0.0035f,
                       float headRadius = 0.010f, float headLength = 0.036f) {
        Root = ViewKit.Empty(name, parent);
        shaft = ViewKit.MeshObject("Shaft", Root, ProceduralMeshes.Cylinder, material, Vector3.zero, Quaternion.identity, Vector3.one, false).transform;
        head = ViewKit.MeshObject("Head", Root, ProceduralMeshes.Cone, material, Vector3.zero, Quaternion.identity, Vector3.one, false).transform;
        this.shaftRadius = shaftRadius;
        this.headRadius = headRadius;
        this.headLength = headLength;
    }

    // world coordinates
    public void Draw(Vector3 origin, Vector3 vector, bool visible) {
        float len = vector.magnitude;
        Visible = visible && len > 1e-4f;
        Root.gameObject.SetActive(Visible);
        if (!Visible) return;
        Vector3 dir = vector / len;
        float hl = Mathf.Min(headLength, 0.5f * len);
        Root.SetPositionAndRotation(origin, Quaternion.FromToRotation(Vector3.up, dir));
        shaft.localPosition = new Vector3(0, (len - hl) / 2, 0);
        shaft.localScale = new Vector3(2 * shaftRadius, (len - hl) / 2, 2 * shaftRadius);
        head.localPosition = new Vector3(0, len - hl, 0);
        head.localScale = new Vector3(2 * headRadius, hl, 2 * headRadius);
        Tip = origin + vector;
    }
}
