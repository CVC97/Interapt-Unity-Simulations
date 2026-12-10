using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;


// The graph panels in the scene (the plan: "no drawing code on the page") and Part B's flat paper strip, drawn by an
// orthographic overlay camera on the UI layer on top of the 3D view (URP camera stack). Points only, never a fit line:
// the polar plot of 1/√Θ against the turning angle (measured points filled, their mirror images through the centre
// hollow) and Θ/Θ_S against d² for Steiner. The strip shows one revolution in three rows with a ruler; the student picks
// marks with the pointer and the sim reports their positions as read to 0.5 mm.
// Overlay units: the camera's orthographic size is 1, so the view is 2 high and 2·aspect wide, centred on the camera.
public class OverlayPanels : MonoBehaviour {
    private const int UiLayer = 5;
    private const float StripRows = 3;

    [SerializeField] private InertiaSim sim;
    [SerializeField] private InertiaLook look;
    [SerializeField] private Camera overlayCamera;

    private Transform polar, steiner, strip, polarPoints, steinerPoints, stripMarks;
    private int plotVersion = -1, marksVersion = -1;
    private float aspect = -1;
    private bool stripShown;
    private Vector2 pressPosition;
    private bool pressOnStrip;

    // strip layout, overlay units (set in LayoutStrip)
    private float stripLeft, stripWidth, rowHeight, stripTop;
    private double rowLength;


    void Awake() {
        polar = ViewKit.Empty("Polar", transform);
        steiner = ViewKit.Empty("Steiner", transform);
        strip = ViewKit.Empty("Strip", transform);
        // a press on the strip picks a mark, it doesn't turn the view
        OrbitCamera.BlockOrbit = () => stripShown && PointerOnStrip(Pointer.current?.position.ReadValue() ?? Vector2.zero);
    }

    void OnDestroy() {
        OrbitCamera.BlockOrbit = null;
    }


    void LateUpdate() {
        if (!sim.Ready || overlayCamera == null) return;
        float a = overlayCamera.aspect;
        bool relayout = Mathf.Abs(a - aspect) > 1e-3f;
        aspect = a;

        bool showPolar = sim.Plot == InertiaSim.PlotKind.Polar && sim.CurrentSetup == InertiaSim.Setup.Torsion;
        bool showSteiner = sim.Plot == InertiaSim.PlotKind.Steiner && sim.CurrentSetup == InertiaSim.Setup.Torsion;
        polar.gameObject.SetActive(showPolar);
        steiner.gameObject.SetActive(showSteiner);
        if (relayout || plotVersion != sim.PlotVersion) {
            plotVersion = sim.PlotVersion;
            if (showPolar) DrawPolar();
            if (showSteiner) DrawSteiner();
        }

        bool showStrip = sim.CurrentSetup == InertiaSim.Setup.Wheel && sim.WheelDone;
        if (showStrip != stripShown || relayout || marksVersion != sim.MarksVersion) {
            stripShown = showStrip;
            marksVersion = sim.MarksVersion;
            strip.gameObject.SetActive(showStrip);
            if (showStrip) DrawStrip();
        }
        if (stripShown) HandlePointer();
    }


    // ---- polar plot ----

    private void DrawPolar() {
        Clear(polar);
        float w = Mathf.Min(1.0f, aspect * 0.85f), h = w + 0.14f;
        Vector3 pc = new Vector3(aspect - w / 2 - 0.05f, 0.2f, 0);
        Vector3 c = pc - new Vector3(0, 0.05f, 0);
        float radius = w * 0.36f;
        Panel(polar, pc, new Vector2(w, h));
        Text(polar, "1/√Θ gegen den Drehwinkel", pc + new Vector3(0, h / 2 - 0.06f, 0), 0.5f, TextAlignmentOptions.Center);
        foreach (float f in new[] { 0.25f, 0.5f, 0.75f, 1f }) Circle(polar, c, radius * f, f == 1f ? look.panelLine : look.panelGrid);
        for (int deg = 0; deg < 180; deg += 30) {
            Vector3 d = Dir(deg) * radius * 1.04f;
            Line(polar, c - d, c + d, look.panelGrid, 0.003f);
        }
        foreach (int deg in new[] { 0, 30, 60, 90, 120, 150, 180 }) {
            Text(polar, deg + "°", c + Dir(deg) * radius * 1.17f, 0.42f, TextAlignmentOptions.Center);
        }
        polarPoints = ViewKit.Empty("Points", polar);
        foreach (Vector2 p in sim.PolarPoints) {
            Vector3 v = Dir(p.x) * radius * p.y;
            Dot(polarPoints, c + v, ProceduralMeshes.Disc, 0.028f);
            Dot(polarPoints, c - v, ProceduralMeshes.Ring, 0.028f);            // Θ(α + 180°) = Θ(α)
        }
        Finish(polar);
    }

    private static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0);


    // ---- Steiner plot ----

    private const float SteinerMaxX = 150f, SteinerMaxY = 3f;

    private void DrawSteiner() {
        Clear(steiner);
        float w = Mathf.Min(1.15f, aspect * 0.9f), h = 0.95f;
        Vector3 c = new Vector3(aspect - w / 2 - 0.06f, 0.2f, 0);
        Panel(steiner, c, new Vector2(w, h + 0.12f));
        Vector3 origin = c + new Vector3(-w / 2 + 0.17f, -h / 2 + 0.12f, 0);
        float pw = w - 0.27f, ph = h - 0.3f;
        Line(steiner, origin, origin + new Vector3(pw, 0, 0), look.panelLine, 0.004f);
        Line(steiner, origin, origin + new Vector3(0, ph, 0), look.panelLine, 0.004f);
        for (int x = 0; x <= 150; x += 50) {
            Vector3 p = origin + new Vector3(pw * x / SteinerMaxX, 0, 0);
            Line(steiner, p, p + new Vector3(0, -0.02f, 0), look.panelLine, 0.003f);
            Text(steiner, x.ToString(), p + new Vector3(0, -0.06f, 0), 0.42f, TextAlignmentOptions.Center);
        }
        for (int y = 0; y <= 3; y++) {
            Vector3 p = origin + new Vector3(0, ph * y / SteinerMaxY, 0);
            Line(steiner, p, p + new Vector3(-0.02f, 0, 0), look.panelLine, 0.003f);
            if (y > 0) Line(steiner, p, p + new Vector3(pw, 0, 0), look.panelGrid, 0.002f);
            Text(steiner, y.ToString(), p + new Vector3(-0.06f, 0, 0), 0.42f, TextAlignmentOptions.Center);
        }
        Text(steiner, "d² in cm²", origin + new Vector3(pw / 2, -0.13f, 0), 0.45f, TextAlignmentOptions.Center);
        Text(steiner, "Θ / Θ<sub>S</sub>", origin + new Vector3(-0.02f, ph + 0.07f, 0), 0.45f, TextAlignmentOptions.Center);
        steinerPoints = ViewKit.Empty("Points", steiner);
        foreach (Vector2 p in sim.SteinerPoints) {
            Vector3 v = origin + new Vector3(pw * Mathf.Min(p.x, SteinerMaxX) / SteinerMaxX, ph * Mathf.Min(p.y, SteinerMaxY) / SteinerMaxY, 0);
            Dot(steinerPoints, v, ProceduralMeshes.Disc, 0.028f);
        }
        Finish(steiner);
    }


    // ---- the flat strip ----

    private void LayoutStrip() {
        stripWidth = 2 * aspect - 0.16f;
        stripLeft = -aspect + 0.08f;
        rowHeight = 0.17f;
        stripTop = -0.4f;
        rowLength = 2 * System.Math.PI * WheelDefaults.RimRadius / StripRows;
    }

    private void DrawStrip() {
        Clear(strip);
        LayoutStrip();
        float panelHeight = StripRows * rowHeight + 0.1f;
        Panel(strip, new Vector3(0, stripTop - panelHeight / 2 + 0.08f, 0), new Vector2(stripWidth + 0.1f, panelHeight));
        Text(strip, "Papierstreifen (ein Umlauf), Zeitmarken anklicken", new Vector3(stripLeft, stripTop + 0.04f, 0), 0.42f, TextAlignmentOptions.Left);
        int cmPerRow = Mathf.CeilToInt((float)(rowLength * 100));
        for (int row = 0; row < StripRows; row++) {
            float y = RowY(row);
            Line(strip, new Vector3(stripLeft, y, 0), new Vector3(stripLeft + stripWidth, y, 0), look.panelGrid, 0.05f);  // the paper
            for (int cm = 0; cm <= cmPerRow; cm++) {
                double s = row * rowLength + cm * 0.01;
                if (s > (row + 1) * rowLength + 1e-9) break;
                float x = X(s - row * rowLength);
                float len = cm % 10 == 0 ? 0.045f : cm % 5 == 0 ? 0.032f : 0.02f;
                Line(strip, new Vector3(x, y - 0.025f, 0), new Vector3(x, y - 0.025f - len, 0), look.panelLine, 0.0025f);
                int total = Mathf.RoundToInt((float)(s * 100));
                if (total % 10 == 0) Text(strip, total + " cm", new Vector3(x, y - 0.1f, 0), 0.34f, TextAlignmentOptions.Center);
            }
        }
        stripMarks = ViewKit.Empty("Marks", strip);
        for (int i = 0; i < sim.Marks.Count; i++) {
            TimeMark m = sim.Marks[i];
            int row = Mathf.Min((int)(m.Position / rowLength), (int)StripRows - 1);
            float x = X(m.Position - row * rowLength), y = RowY(row);
            bool picked = sim.Picks.Contains(i);
            Line(stripMarks, new Vector3(x, y - 0.02f, 0), new Vector3(x, y + 0.02f, 0), picked ? look.panelHighlight : look.panelLine,
                 picked ? 0.006f : 0.0035f);
            if (picked) Text(stripMarks, m.Index.ToString(), new Vector3(x, y + 0.045f, 0), 0.34f, TextAlignmentOptions.Center);
        }
        Finish(strip);
    }

    private float RowY(int row) => stripTop - 0.06f - row * rowHeight;
    private float X(double s) => stripLeft + (float)(s / rowLength) * stripWidth;

    private bool PointerOnStrip(Vector2 screen) {
        if (overlayCamera == null) return false;
        Vector3 p = overlayCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 1)) - overlayCamera.transform.position;
        float top = stripTop + 0.06f, bottom = RowY((int)StripRows - 1) - 0.12f;
        return p.y <= top && p.y >= bottom && p.x >= stripLeft - 0.04f && p.x <= stripLeft + stripWidth + 0.04f;
    }

    // a click (press and release without moving) picks the nearest mark in that row
    private void HandlePointer() {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;
        Vector2 pos = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame) {
            pressPosition = pos;
            pressOnStrip = PointerOnStrip(pos);
        }
        if (!pointer.press.wasReleasedThisFrame || !pressOnStrip) return;
        pressOnStrip = false;
        if ((pos - pressPosition).magnitude > 8f) return;
        Vector3 p = overlayCamera.ScreenToWorldPoint(new Vector3(pos.x, pos.y, 1)) - overlayCamera.transform.position;
        int row = Mathf.Clamp(Mathf.RoundToInt((stripTop - 0.06f - p.y) / rowHeight), 0, (int)StripRows - 1);
        double s = row * rowLength + (p.x - stripLeft) / stripWidth * rowLength;
        double pixelsPerUnit = Screen.height / 2.0;
        double tolerance = 10 / pixelsPerUnit / stripWidth * rowLength;     // 10 px along the strip
        int best = -1;
        double bestDistance = tolerance;
        for (int i = 0; i < sim.Marks.Count; i++) {
            int markRow = Mathf.Min((int)(sim.Marks[i].Position / rowLength), (int)StripRows - 1);
            if (markRow != row) continue;
            double d = System.Math.Abs(sim.Marks[i].Position - s);
            if (d < bestDistance) {
                bestDistance = d;
                best = i;
            }
        }
        if (best >= 0) sim.TogglePick(best);
    }


    // ---- drawing helpers (local coordinates relative to the overlay camera's position) ----

    private void Panel(Transform parent, Vector3 centre, Vector2 size) {
        ViewKit.MeshObject("Panel", parent, ProceduralMeshes.Quad, look.panel, centre + new Vector3(0, 0, 0.02f),
            Quaternion.identity, new Vector3(size.x, size.y, 1), false);
    }

    private void Line(Transform parent, Vector3 a, Vector3 b, Material m, float width) {
        LineRenderer l = ViewKit.Line("Line", parent, m, width);
        l.alignment = LineAlignment.TransformZ;
        l.numCapVertices = 0;
        l.positionCount = 2;
        l.SetPosition(0, a);
        l.SetPosition(1, b);
    }

    private void Circle(Transform parent, Vector3 c, float r, Material m) {
        LineRenderer l = ViewKit.Line("Circle", parent, m, 0.003f);
        l.alignment = LineAlignment.TransformZ;
        l.loop = true;
        l.positionCount = 96;
        for (int i = 0; i < 96; i++) l.SetPosition(i, c + Dir(i * 360f / 96) * r);
    }

    private void Dot(Transform parent, Vector3 p, Mesh mesh, float size) {
        ViewKit.MeshObject("Point", parent, mesh, look.panelPoint, p + new Vector3(0, 0, -0.01f), Quaternion.identity, Vector3.one * size, false);
    }

    private void Text(Transform parent, string text, Vector3 p, float size, TextAlignmentOptions align) {
        TextMeshPro t = ViewKit.Text("Text", parent, look, text, size, InertiaUnity.Graphite, null, align);
        t.rectTransform.pivot = align == TextAlignmentOptions.Left ? new Vector2(0, 0.5f) : new Vector2(0.5f, 0.5f);
        t.rectTransform.sizeDelta = new Vector2(1.6f, 0.12f);
        t.transform.localPosition = p + new Vector3(0, 0, -0.005f);
    }

    private static void Clear(Transform t) {
        for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
    }

    // everything on the UI layer, which only the overlay camera renders, and placed in front of it
    private void Finish(Transform t) {
        t.localPosition = Vector3.zero;
        ViewKit.SetLayer(t, UiLayer);
    }
}
