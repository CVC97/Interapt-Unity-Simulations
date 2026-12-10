using TMPro;
using UnityEngine;


// The materials and the font the views build with, assigned by the menu Inertia → Create scene (InertiaSceneSetup).
// Shaders can't be looked up at runtime in a web build (Shader.Find only finds shaders some asset already uses), so
// every material the views need is an asset referenced here.
public class InertiaLook : MonoBehaviour {
    [Header("Apparatus and bodies")]
    public Material wood;
    public Material steel;
    public Material aluminium;
    public Material brass;
    public Material dark;
    public Material paper;
    public Material spring;

    [Header("Helpers (unlit, no shadows)")]
    public Material ellipsoid;          // translucent forst-grün
    public Material theta;              // opaque forst-grün: the radius marker, plot points
    public Material tangentPlane;       // faint forst-grün
    public Material axisLine;           // dashed graphite (Shared ModuleDashedLine)
    public Material graphite;           // principal axes, marks, plot frames, the string
    public Material arrowL;
    public Material arrowOmega;
    public Material arrowD;

    [Header("Overlay panels (layer UI, the overlay camera)")]
    public Material panel;              // white, slightly translucent
    public Material panelLine;          // graphite
    public Material panelGrid;          // light grey
    public Material panelPoint;         // forst-grün
    public Material panelHighlight;     // the picked marks

    [Header("Text")]
    public TMP_FontAsset font;
    public Material labelOverlay;       // 3D labels drawn on top, with a white halo (Shared ModuleLabel)

    public Material ForPart(string name) => name switch {
        "steel" => steel,
        "aluminium" => aluminium,
        "brass" => brass,
        "dark" => dark,
        _ => wood,
    };
}
