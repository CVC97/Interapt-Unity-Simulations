using System;
using System.Collections.Generic;
using UnityEngine;


// Part B (Bild 2.2b): a spoked wheel with the recording paper on its rim, a small wheel for the string on the same
// axle, the falling mass, and the time-mark wire at the left of the rim. Physics frame: the axle along y, the wheel in
// the x–z plane; the mass hangs on the +x side, so the wheel turns positively about +y.
// Marks appear on the paper as the wire makes them (every 0.1 s); each release shifts the wire across the paper, so up
// to four runs stay apart on the rim, as the script asks („Zeitmarkengeber etwas verschoben").
public class WheelView : MonoBehaviour {
    public const float AxleHeight = 0.56f;
    private const float PulleyY = -0.05f;                           // physics y of the small wheel: on the camera's side
    private const float StringStart = 0.10f;                        // m of string below the axle before the release
    private const double WireAngle = Math.PI;                       // the wire touches the rim on the left (−x)
    private const int Lanes = 4;

    [SerializeField] private InertiaSim sim;
    [SerializeField] private InertiaLook look;

    private Transform visual, wheel, mass;
    private LineRenderer stringLine;
    private readonly Dictionary<int, Transform> runs = new Dictionary<int, Transform>();
    private readonly Queue<int> runOrder = new Queue<int>();
    private int marksVersion = -1, shownRun = -1, shownMarks;


    void Awake() {
        visual = ViewKit.Empty("Visual", transform);
        float R = (float)WheelDefaults.RimRadius, r = (float)WheelDefaults.SmallRadius;

        // stand: a wooden base board, a column behind the wheel (physics +y, away from the camera), the axle through it
        ViewKit.MeshObject("Base", visual, ProceduralMeshes.Box, look.wood,
            new Vector3(0, 0.015f, 0.02f), Quaternion.identity, new Vector3(0.62f, 0.03f, 0.26f));
        ViewKit.MeshObject("Column", visual, ProceduralMeshes.Box, look.aluminium,
            new Vector3(0, (AxleHeight + 0.03f) / 2, 0.075f), Quaternion.identity, new Vector3(0.05f, AxleHeight, 0.03f));
        ViewKit.MeshObject("Axle", visual, ProceduralMeshes.Cylinder, look.steel,
            new Vector3(0, AxleHeight, 0), Quaternion.Euler(90, 0, 0), new Vector3(0.012f, 0.085f, 0.012f));

        // the time-mark generator on a post at the left, its wire reaching to the paper
        float wx = -R - 0.075f;
        ViewKit.MeshObject("MarkerPost", visual, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(wx, (AxleHeight + 0.03f) / 2 - 0.02f, 0), Quaternion.identity, new Vector3(0.016f, (AxleHeight - 0.06f) / 2, 0.016f));
        ViewKit.MeshObject("Marker", visual, ProceduralMeshes.Box, look.dark,
            new Vector3(wx, AxleHeight, 0), Quaternion.identity, new Vector3(0.05f, 0.04f, 0.06f));
        Transform wire = ViewKit.MeshObject("Wire", visual, ProceduralMeshes.Cylinder, look.steel,
            Vector3.zero, Quaternion.identity, Vector3.one, false).transform;
        ViewKit.Segment(wire, new Vector3(wx + 0.025f, AxleHeight, 0), new Vector3(-R - 0.003f, AxleHeight, 0), 0.0012f);

        // the turning wheel
        wheel = ViewKit.Empty("Wheel", visual);
        wheel.localPosition = new Vector3(0, AxleHeight, 0);
        Quaternion axleAlongZ = Quaternion.Euler(90, 0, 0);          // Unity z = physics y (the axle)
        ViewKit.MeshObject("Rim", wheel, ProceduralMeshes.Tube(0.94f), look.aluminium, Vector3.zero, axleAlongZ,
            new Vector3(2 * (R - 0.0012f), 0.015f, 2 * (R - 0.0012f)));
        ViewKit.MeshObject("Paper", wheel, ProceduralMeshes.Tube(0.99f), look.paper, Vector3.zero, axleAlongZ,
            new Vector3(2 * R, 0.016f, 2 * R));
        ViewKit.MeshObject("Hub", wheel, ProceduralMeshes.Cylinder, look.aluminium, Vector3.zero, axleAlongZ,
            new Vector3(0.05f, 0.025f, 0.05f));
        for (int i = 0; i < 16; i++) {
            float a = 2 * Mathf.PI * i / 16;
            Transform spoke = ViewKit.MeshObject("Spoke" + i, wheel, ProceduralMeshes.Cylinder, look.steel,
                Vector3.zero, Quaternion.identity, Vector3.one).transform;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            ViewKit.Segment(spoke, dir * 0.022f + new Vector3(0, 0, (i % 2 == 0 ? 1 : -1) * 0.01f), dir * (R - 0.014f), 0.0011f);
        }
        ViewKit.MeshObject("Pulley", wheel, ProceduralMeshes.Cylinder, look.dark, new Vector3(0, 0, PulleyY), axleAlongZ,
            new Vector3(2 * r, 0.007f, 2 * r));
        // a stripe on the hub to see it turn
        ViewKit.MeshObject("HubStripe", wheel, ProceduralMeshes.Box, look.dark, new Vector3(0.012f, 0, 0.0255f),
            Quaternion.identity, new Vector3(0.024f, 0.004f, 0.001f));

        mass = ViewKit.MeshObject("Mass", visual, ProceduralMeshes.Cylinder, look.dark, Vector3.zero, Quaternion.identity, Vector3.one).transform;
        stringLine = ViewKit.Line("String", visual, look.graphite, 0.0012f);
        stringLine.positionCount = 2;
    }


    void LateUpdate() {
        bool active = sim.Ready && sim.CurrentSetup == InertiaSim.Setup.Wheel;
        if (visual.gameObject.activeSelf != active) visual.gameObject.SetActive(active);
        if (!active) return;

        FallingMassWheel w = sim.Wheel;
        wheel.localRotation = InertiaUnity.Q(Mat3d.RotationY(w.Angle));

        // the mass hangs at the small wheel's +x side and falls by the unwound string
        float r = (float)WheelDefaults.SmallRadius;
        float m = (float)sim.FallingMassKg;
        float size = 0.022f * Mathf.Pow(m / 0.2f, 1f / 3f);
        float hang = AxleHeight - StringStart - (float)w.FallenDistance;
        mass.localPosition = new Vector3(r, hang - size * 1.2f, PulleyY);
        mass.localScale = new Vector3(2 * size, size * 1.2f, 2 * size);
        stringLine.SetPosition(0, new Vector3(r, AxleHeight, PulleyY));
        stringLine.SetPosition(1, new Vector3(r, hang, PulleyY));

        if (marksVersion != sim.MarksVersion) {
            marksVersion = sim.MarksVersion;
            UpdateMarks();
        }
    }

    // the current run's marks as the wire makes them; earlier runs stay in their lanes
    private void UpdateMarks() {
        int run = sim.WheelRun;
        if (run == 0) return;
        if (!runs.TryGetValue(run, out Transform lane)) {
            lane = ViewKit.Empty("Run" + run, wheel);
            runs[run] = lane;
            runOrder.Enqueue(run);
            while (runOrder.Count > Lanes) {
                int old = runOrder.Dequeue();
                Destroy(runs[old].gameObject);
                runs.Remove(old);
            }
            shownMarks = 0;
        }
        if (shownRun != run) {
            shownRun = run;
            shownMarks = 0;
        }
        float R = (float)WheelDefaults.RimRadius;
        float laneY = ((run - 1) % Lanes - 1.5f) * 0.0065f;          // across the 32 mm paper
        for (int i = shownMarks; i < sim.MarksMade && i < sim.Marks.Count; i++) {
            TimeMark mark = sim.Marks[i];
            double a = WireAngle + mark.Position / WheelDefaults.RimRadius;     // body angle where the paper was under the wire
            Vec3d p = VecMath.V(R * Math.Cos(a), laneY, R * Math.Sin(a));
            Vec3d tangent = VecMath.V(-Math.Sin(a), 0, Math.Cos(a));
            var pos = InertiaUnity.V(p * 1.0015);
            var rot = Quaternion.LookRotation(InertiaUnity.V(tangent), InertiaUnity.V(VecMath.V(Math.Cos(a), 0, Math.Sin(a))));
            ViewKit.MeshObject("Mark" + i, lane, ProceduralMeshes.Box, look.graphite, pos, rot, new Vector3(0.0055f, 0.0006f, 0.0011f), false);
        }
        shownMarks = Mathf.Max(shownMarks, sim.MarksMade);
    }
}
