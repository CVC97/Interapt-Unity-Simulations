using TMPro;
using UnityEngine;


// A symbol beside a point, facing the camera, drawn on top (overlay material with halo). Runs after the orbit camera.
[DefaultExecutionOrder(100)]
public class BillboardLabel : MonoBehaviour {
    [System.NonSerialized] public SimpleArrow Arrow;
    public float Offset = 0.03f;
    private TextMeshPro text;
    private Transform cam;

    void Awake() {
        text = GetComponent<TextMeshPro>();
        cam = Camera.main != null ? Camera.main.transform : null;
    }

    void LateUpdate() {
        bool visible = Arrow != null && Arrow.Visible;
        text.enabled = visible;
        if (!visible || cam == null) return;
        Vector3 dir = (Arrow.Tip - Arrow.Root.position).normalized;
        transform.position = Arrow.Tip + dir * Offset;
        transform.rotation = cam.rotation;
    }
}
