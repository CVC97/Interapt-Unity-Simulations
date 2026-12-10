using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;


// Part A as the students see it (Bild 2.1): the Drehgestell (tripod, column, a ring frame around the spiral spring, the
// carrier on top) with the body on a pin above the carrier, turning with the torsion angle φ. Plus the helpers: the
// axis, the inertia ellipsoid with its principal axes, the radius along the axis, the tangent plane, and for p8 the
// vectors ω⃗, L⃗ and the bearing torque D⃗. Everything is built in code from the physics' parts (BodyCatalog).
// The axis is the world's vertical through the origin.
public class TorsionView : MonoBehaviour {
    public const float CarrierTop = 0.48f;                          // m above the floor
    private const float RingCentre = 0.355f, RingRadius = 0.085f, SpringHeight = 0.355f;
    private const float MountGap = 0.012f;                          // between the carrier and the body's lowest point

    // without the stand the body floats on its axis at a fixed height, the camera's target (InertiaSim.ApplyCamera):
    // tilting it then turns it in place instead of lifting it out of the view
    public static float FloatHeight(double reach) => CarrierTop + 0.6f * (float)reach;

    [SerializeField] private InertiaSim sim;
    [SerializeField] private InertiaLook look;

    private Transform visual, stand, group, carrier, pin, bodyRoot, principalFrame, ellipsoid, sections;
    private readonly Transform[] principalLines = new Transform[3];
    private Transform radiusSegment, radiusTop, radiusBottom, tangent;
    private LineRenderer axisLine, springLine;
    private SimpleArrow arrowOmega, arrowL, arrowD;
    private int bodyVersion = -1;


    void Awake() {
        visual = ViewKit.Empty("Visual", transform);
        BuildStand();
        BuildGroup();
        BuildHelpers();
    }


    // ---- building ----

    private void BuildStand() {
        stand = ViewKit.Empty("Stand", visual);
        for (int i = 0; i < 3; i++) {                               // tripod
            Quaternion yaw = Quaternion.Euler(0, 120 * i + 90, 0);
            ViewKit.MeshObject("Leg" + i, stand, ProceduralMeshes.Box, look.aluminium,
                yaw * new Vector3(0.11f, 0.008f, 0), yaw, new Vector3(0.22f, 0.016f, 0.028f));
            ViewKit.MeshObject("Foot" + i, stand, ProceduralMeshes.Cylinder, look.dark,
                yaw * new Vector3(0.21f, 0.004f, 0), Quaternion.identity, new Vector3(0.03f, 0.004f, 0.03f));
        }
        ViewKit.MeshObject("Column", stand, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(0, 0.135f, 0), Quaternion.identity, new Vector3(0.036f, 0.135f, 0.036f));
        ViewKit.MeshObject("Collar", stand, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(0, 0.262f, 0), Quaternion.identity, new Vector3(0.05f, 0.012f, 0.05f));
        // the ring frame, its plane vertical, around the spring
        ViewKit.MeshObject("Frame", stand, ProceduralMeshes.Torus(0.11f), look.aluminium,
            new Vector3(0, RingCentre, 0), Quaternion.Euler(0, 0, 90), Vector3.one * (2 * RingRadius));
        ViewKit.MeshObject("Handle", stand, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(0, RingCentre, -RingRadius - 0.05f), Quaternion.Euler(90, 0, 0), new Vector3(0.016f, 0.05f, 0.016f));
        ViewKit.MeshObject("Bearing", stand, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(0, RingCentre + RingRadius + 0.012f, 0), Quaternion.identity, new Vector3(0.04f, 0.012f, 0.04f));
        ViewKit.MeshObject("LowerBearing", stand, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(0, RingCentre - RingRadius - 0.004f, 0), Quaternion.identity, new Vector3(0.03f, 0.012f, 0.03f));
        // the pointer the carrier's mark passes at rest: counting periods
        ViewKit.MeshObject("Pointer", stand, ProceduralMeshes.Box, look.dark,
            new Vector3(0, CarrierTop - 0.026f, 0.058f), Quaternion.identity, new Vector3(0.004f, 0.03f, 0.004f));
        springLine = ViewKit.Line("Spring", stand, look.spring, 0.0022f);
    }

    private void BuildGroup() {
        group = ViewKit.Empty("Turning", visual);
        ViewKit.MeshObject("Axle", group, ProceduralMeshes.Cylinder, look.steel,
            new Vector3(0, (RingCentre - RingRadius + CarrierTop) / 2, 0), Quaternion.identity,
            new Vector3(0.008f, (CarrierTop - RingCentre + RingRadius) / 2, 0.008f));
        carrier = ViewKit.MeshObject("Carrier", group, ProceduralMeshes.Tube(0.7f), look.aluminium,
            new Vector3(0, CarrierTop - 0.008f, 0), Quaternion.identity, new Vector3(0.1f, 0.008f, 0.1f)).transform;
        ViewKit.MeshObject("CarrierFloor", group, ProceduralMeshes.Cylinder, look.aluminium,
            new Vector3(0, CarrierTop - 0.013f, 0), Quaternion.identity, new Vector3(0.072f, 0.003f, 0.072f));
        ViewKit.MeshObject("CarrierMark", group, ProceduralMeshes.Box, look.dark,
            new Vector3(0, CarrierTop - 0.008f, 0.0505f), Quaternion.identity, new Vector3(0.003f, 0.017f, 0.003f));
        pin = ViewKit.MeshObject("Pin", group, ProceduralMeshes.Cylinder, look.steel,
            Vector3.zero, Quaternion.identity, Vector3.one).transform;
        bodyRoot = ViewKit.Empty("Body", group);
    }

    private void BuildHelpers() {
        Transform helpers = ViewKit.Empty("Helpers", visual);
        axisLine = ViewKit.Line("Axis", helpers, look.axisLine, 0.0025f);
        axisLine.textureMode = LineTextureMode.Tile;
        axisLine.textureScale = new Vector2(40f, 1f);
        radiusSegment = ViewKit.MeshObject("Radius", helpers, ProceduralMeshes.Cylinder, look.theta,
            Vector3.zero, Quaternion.identity, Vector3.one, false).transform;
        radiusTop = ViewKit.MeshObject("RadiusTop", helpers, ProceduralMeshes.Sphere, look.theta,
            Vector3.zero, Quaternion.identity, Vector3.one * 0.016f, false).transform;
        radiusBottom = ViewKit.MeshObject("RadiusBottom", helpers, ProceduralMeshes.Sphere, look.theta,
            Vector3.zero, Quaternion.identity, Vector3.one * 0.016f, false).transform;
        tangent = ViewKit.MeshObject("TangentPlane", helpers, ProceduralMeshes.Box, look.tangentPlane,
            Vector3.zero, Quaternion.identity, new Vector3(0.1f, 0.001f, 0.1f), false).transform;

        arrowOmega = new SimpleArrow("Omega", helpers, look.arrowOmega);
        arrowL = new SimpleArrow("L", helpers, look.arrowL);
        arrowD = new SimpleArrow("D", helpers, look.arrowD);
        Label("LabelOmega", helpers, arrowOmega, "ω", 0.6f, InertiaUnity.UniBlau1);
        Label("LabelL", helpers, arrowL, "L", 0.78f, InertiaUnity.UniBlau3);
        Label("LabelD", helpers, arrowD, "D", 0.78f, InertiaUnity.PhysikGelb);
    }

    private void Label(string name, Transform parent, SimpleArrow arrow, string symbol, float arrowHeight, Color color) {
        TextMeshPro t = ViewKit.Text(name, parent, look, ViewKit.VectorSymbol(symbol, arrowHeight), 0.5f, color, look.labelOverlay);
        t.fontStyle = FontStyles.Bold;
        t.UpdateMeshPadding();
        var label = t.gameObject.AddComponent<BillboardLabel>();
        label.Arrow = arrow;
        labels.Add(t.gameObject);
    }

    private readonly List<GameObject> labels = new List<GameObject>();

    // the body from its parts, under bodyRoot (whose origin is the body's centre of mass, rotation the body's)
    private void RebuildBody() {
        for (int i = bodyRoot.childCount - 1; i >= 0; i--) Destroy(bodyRoot.GetChild(i).gameObject);
        RigidBodyModel b = sim.Body;
        foreach (BodyPart p in b.Parts) {
            Vector3 pos = InertiaUnity.V(p.Position - b.CentreOfMass);
            Quaternion rot = InertiaUnity.Q(p.Rotation);
            Material m = look.ForPart(p.Material);
            switch (p.Shape) {
                case PartShape.Sphere:
                    ViewKit.MeshObject("Sphere", bodyRoot, ProceduralMeshes.Sphere, m, pos, rot, Vector3.one * (float)(2 * p.A));
                    break;
                case PartShape.Cylinder:
                    ViewKit.MeshObject("Cylinder", bodyRoot, ProceduralMeshes.Cylinder, m, pos, rot,
                        new Vector3((float)(2 * p.A), (float)(p.C / 2), (float)(2 * p.A)));
                    break;
                case PartShape.Tube:
                    ViewKit.MeshObject("Tube", bodyRoot, ProceduralMeshes.Tube((float)(p.A / p.B)), m, pos, rot,
                        new Vector3((float)(2 * p.B), (float)(p.C / 2), (float)(2 * p.B)));
                    break;
                default:
                    ViewKit.MeshObject("Box", bodyRoot, ProceduralMeshes.Box, m, pos, rot, InertiaUnity.BoxScale(p.A, p.B, p.C));
                    break;
            }
        }
        if (b.Id == "rod") {                                        // the holes every 2 cm, for the axis' positions
            BodyPart p = b.Parts[0];
            for (int k = -8; k <= 8; k++) {
                var hole = InertiaUnity.V(VecMath.V(0.02 * k, 0, p.C / 2 + 0.0004));
                ViewKit.MeshObject("Hole", bodyRoot, ProceduralMeshes.Cylinder, look.dark, hole, Quaternion.identity,
                    new Vector3(0.005f, 0.0004f, 0.005f), false);
            }
        }
        // the ellipsoid and its principal axes, about the centre of mass, turning with the body
        principalFrame = ViewKit.Empty("PrincipalFrame", bodyRoot);
        principalFrame.localRotation = InertiaUnity.Q(b.Principal.Rotation);
        double[] semi = b.EllipsoidSemiAxes;
        ellipsoid = ViewKit.MeshObject("Ellipsoid", principalFrame, ProceduralMeshes.Sphere, look.ellipsoid, Vector3.zero,
            Quaternion.identity, new Vector3((float)(2 * semi[0]), (float)(2 * semi[2]), (float)(2 * semi[1])), false).transform;
        // its three principal sections as lines: the translucent surface alone reads poorly on the light stage
        sections = ViewKit.Empty("Sections", principalFrame);
        Vector3 sa = new Vector3((float)semi[0], (float)semi[2], (float)semi[1]);              // Unity x, y, z of the frame
        foreach (var (u, w) in new[] { (Vector3.right, Vector3.forward), (Vector3.right, Vector3.up), (Vector3.forward, Vector3.up) }) {
            LineRenderer ring = ViewKit.Line("Section", sections, look.theta, 0.0022f);
            ring.loop = true;
            ring.positionCount = 72;
            for (int k = 0; k < 72; k++) {
                float a = 2 * Mathf.PI * k / 72;
                ring.SetPosition(k, Vector3.Scale(u * Mathf.Cos(a) + w * Mathf.Sin(a), sa));
            }
        }
        Vector3[] dirs = { Vector3.right, Vector3.forward, Vector3.up };      // physics x, y, z of the principal frame
        for (int i = 0; i < 3; i++) {
            principalLines[i] = ViewKit.MeshObject("PrincipalAxis" + (i + 1), principalFrame, ProceduralMeshes.Cylinder,
                look.graphite, Vector3.zero, Quaternion.identity, Vector3.one, false).transform;
            float half = (float)semi[i] * 1.12f;
            ViewKit.Segment(principalLines[i], -dirs[i] * half, dirs[i] * half, 0.0015f);
        }
    }


    // ---- every frame ----

    void LateUpdate() {
        bool active = sim.Ready && sim.CurrentSetup == InertiaSim.Setup.Torsion;
        if (visual.gameObject.activeSelf != active) visual.gameObject.SetActive(active);
        if (!active) return;
        if (bodyVersion != sim.BodyVersion) {
            bodyVersion = sim.BodyVersion;
            RebuildBody();
        }
        InertiaHelperFlags show = sim.Show;
        RigidBodyModel b = sim.Body;
        stand.gameObject.SetActive(show.stand);

        // the turning group about the vertical axis; the body on it, its axis point P on the axis
        Mat3d turn = Mat3d.RotationZ(sim.GroupAngle);
        group.localRotation = InertiaUnity.Q(turn);
        Mat3d r = sim.BodyRotation;
        Vec3d comFromP = r * (VecMath.V(-sim.AxisOffset, 0, 0));                 // body frame: P = CoM + offset·x̂
        double comHeight = show.stand ? CarrierTop + MountGap + b.ExtentBelow(r, Vec3d.UnitZ) : FloatHeight(b.BoundingRadius);
        double pHeight = comHeight - comFromP.Z;
        Vec3d com = VecMath.V(comFromP.X, comFromP.Y, pHeight + comFromP.Z);
        bodyRoot.localPosition = InertiaUnity.V(com);
        bodyRoot.localRotation = InertiaUnity.Q(r);
        foreach (Transform t in group) {
            if (t != bodyRoot && t != pin) t.gameObject.SetActive(show.stand);
        }
        pin.gameObject.SetActive(show.stand);
        if (show.stand) ViewKit.Segment(pin, new Vector3(0, CarrierTop, 0), new Vector3(0, (float)pHeight, 0), 0.003f);
        UpdateSpring(show.stand);

        // helpers (world)
        Vector3 comWorld = group.TransformPoint(InertiaUnity.V(com));
        float reach = (float)b.BoundingRadius;
        float top = (float)pHeight + Mathf.Max(reach, (float)b.EllipsoidSemiAxes[0]) + 0.06f;
        axisLine.gameObject.SetActive(show.axis);
        if (show.axis) {
            axisLine.positionCount = 2;
            float bottom = show.stand ? CarrierTop - 0.04f : (float)pHeight - Mathf.Max(reach, (float)b.EllipsoidSemiAxes[0]) - 0.06f;
            axisLine.SetPosition(0, new Vector3(0, bottom, 0));
            axisLine.SetPosition(1, new Vector3(0, top, 0));
        }

        ellipsoid.gameObject.SetActive(show.ellipsoid);
        sections.gameObject.SetActive(show.ellipsoid);
        foreach (Transform t in principalLines) t.gameObject.SetActive(show.principalAxes);

        double radius = sim.AxisRadius;
        bool marker = show.radiusMarker && radius > 0;
        radiusSegment.gameObject.SetActive(marker);
        radiusTop.gameObject.SetActive(marker);
        radiusBottom.gameObject.SetActive(marker);
        if (marker) {
            Vector3 up = Vector3.up * (float)radius;
            ViewKit.Segment(radiusSegment, comWorld - up, comWorld + up, 0.0032f);
            radiusTop.position = comWorld + up;
            radiusBottom.position = comWorld - up;
        }

        // the lab-frame tensor, for the tangent plane and the vectors
        Mat3d world = FixedAxisRotation.WorldTensor(b.InertiaAboutCom, turn * r);
        bool plane = show.tangentPlane && radius > 0;
        tangent.gameObject.SetActive(plane);
        if (plane) {
            Vector3 normal = InertiaUnity.V(VecMath.Normalized(world * Vec3d.UnitZ));
            tangent.position = comWorld + Vector3.up * (float)radius;
            tangent.rotation = Quaternion.FromToRotation(Vector3.up, normal);
        }

        bool spinning = sim.Spinning;
        Vec3d omega = Vec3d.UnitZ * sim.Omega;
        double rpm = Math.Abs(sim.SpinRpm);
        // ω⃗ reaches well out of the body (its direction is the point, not its length); L⃗ on the same scale
        float omegaLength = spinning ? reach * (1.3f + 0.7f * (float)Math.Min(rpm / 60, 1.5)) : 0;
        double geo = Math.Pow(b.Principal.Moments[0] * b.Principal.Moments[1] * b.Principal.Moments[2], 1.0 / 3);
        double perUnit = Math.Abs(sim.Omega) > 1e-9 ? omegaLength / (Math.Abs(sim.Omega) * geo) : 0;
        Vec3d l = FixedAxisRotation.AngularMomentum(world, omega) * perUnit;
        Vec3d dArrow = Vec3d.Cross(VecMath.Normalized(omega), l) * 2.5;          // ⊥ L⃗ and ⊥ ω⃗; scaled up to show out of the body
        arrowOmega.Draw(comWorld, InertiaUnity.V(VecMath.Normalized(omega) * omegaLength), spinning && show.omega);
        arrowL.Draw(comWorld, InertiaUnity.V(l), spinning && show.L);
        arrowD.Draw(comWorld, InertiaUnity.V(dArrow), spinning && show.D);
        foreach (GameObject g in labels) g.SetActive(show.labels);
    }

    // a flat spiral: the inner end turns with the axle, the outer end is held by the frame
    private void UpdateSpring(bool visible) {
        springLine.gameObject.SetActive(visible);
        if (!visible) return;
        const int n = 160;
        const float turns = 4.5f, r0 = 0.008f, r1 = 0.062f;
        if (springLine.positionCount != n) springLine.positionCount = n;
        float phi = (float)sim.GroupAngle;
        for (int i = 0; i < n; i++) {
            float f = i / (float)(n - 1);
            float rad = Mathf.Lerp(r0, r1, f);
            // physics angle, counterclockwise from above; the turn fades out towards the frame
            float a = 2 * Mathf.PI * turns * f + phi * (1 - f);
            springLine.SetPosition(i, InertiaUnity.V(VecMath.V(rad * Math.Cos(a), rad * Math.Sin(a), SpringHeight)));
        }
    }
}
