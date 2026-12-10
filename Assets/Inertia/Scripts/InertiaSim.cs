using System;
using System.Collections.Generic;
using UnityEngine;


// Which helpers are shown. JSON keys of the page's "show" object; missing keys in ApplyPreset take these defaults
// (all helpers off, the apparatus on), so a preset never depends on what ran before (the precession's lesson).
[Serializable]
public class InertiaHelperFlags {
    public bool stand = true;           // the Drehgestell: tripod, frame, spring, carrier (off: the body on its axis alone)
    public bool axis = false;           // the axis of rotation, a dashed line
    public bool ellipsoid = false;      // the inertia ellipsoid about the centre of mass
    public bool principalAxes = false;  // its three principal axes
    public bool radiusMarker = false;   // the ellipsoid's radius along the axis, with the points where the axis pierces it
    public bool tangentPlane = false;   // the tangent plane where the axis pierces the ellipsoid (p8: L⃗ is its normal)
    public bool L = false;              // angular momentum (spinning only)
    public bool omega = false;          // angular velocity (spinning only)
    public bool D = false;              // the torque the bearing must supply (spinning only)
    public bool labels = false;         // symbols at the arrows
}


// The simulation's state and physics. The bridge (InertiaWebBridge) calls the setters; the views read the state each
// frame and rebuild what changed (BodyVersion, MarksVersion, PlotVersion). Physics runs in FixedUpdate on game time,
// so SimulationTime's pause and slow motion apply.
//
// Restarts and segments, as in the precession: a new preset or body restarts (Run + 1); every other change of the
// experiment continues and starts a new segment (Segment + 1). The page records one entry per segment for its gates.
public class InertiaSim : MonoBehaviour {
    public enum Setup { Torsion, Wheel }
    public enum PlotKind { None, Polar, Steiner }

    [SerializeField] private SimulationTime simTime;
    [SerializeField] private OrbitCamera orbitCamera;

    public InertiaHelperFlags Show { get; } = new InertiaHelperFlags();

    // ---- configuration ----
    public Setup CurrentSetup { get; private set; } = Setup.Torsion;
    public string BodyId { get; private set; } = "rod";
    public double Aspect { get; private set; } = 4;
    public double TiltDeg { get; private set; }
    public double YawDeg { get; private set; }
    public double AxisOffset { get; private set; }                  // m, along the body's x (the rod's holes)
    public double AmplitudeDeg { get; private set; } = 45;
    public bool Oscillating { get; private set; }
    public bool Spinning { get; private set; }
    public double SpinRpm { get; private set; } = 30;
    public double FallingMassKg { get; private set; } = 0.2;
    public PlotKind Plot { get; private set; }

    // ---- state ----
    public RigidBodyModel Body { get; private set; }
    public TorsionOscillator Oscillator { get; private set; }
    public FallingMassWheel Wheel { get; private set; }
    public double SpinAngle { get; private set; }                   // rad, p8's driven rotation
    public int Run { get; private set; }
    public int Segment { get; private set; }
    public double SimTime { get; private set; }                     // s since the last restart
    public double Stopwatch { get; private set; }                   // s of simulated time
    public bool StopwatchRunning { get; private set; }

    // Part B: the marks of the current run, how many of them are made so far, the run's lane on the paper
    public List<TimeMark> Marks { get; } = new List<TimeMark>();
    public int MarksMade { get; private set; }
    public int WheelRun { get; private set; }                       // +1 per release; the marker is shifted each time
    public bool WheelDone { get; private set; }                     // one revolution recorded, the wheel held
    public List<int> Picks { get; } = new List<int>();              // mark indices the student picked on the flat strip

    // plots in the scene: polar (angle in °, relative 1/√Θ), Steiner (d² in cm², Θ/Θ_S)
    public List<Vector2> PolarPoints { get; } = new List<Vector2>();
    public List<Vector2> SteinerPoints { get; } = new List<Vector2>();

    // views rebuild when these change
    public int BodyVersion { get; private set; }
    public int MarksVersion { get; private set; }
    public int PlotVersion { get; private set; }
    public int CameraVersion { get; private set; }

    public bool Ready => Body != null;

    private readonly System.Random wheelRng = new System.Random(20261210);
    private int plotSeed = 1;


    // ---- derived quantities (physics frame) ----

    public Mat3d BodyRotation => Mounting.Orientation(TiltDeg * Math.PI / 180, YawDeg * Math.PI / 180);
    public Vec3d AxisInBody => Mounting.AxisInBody(TiltDeg * Math.PI / 180, YawDeg * Math.PI / 180);
    public Vec3d AxisPointInBody => Mounting.AxisPoint(Body, AxisOffset);
    public double ThetaBody => Body.ThetaAbout(AxisPointInBody, AxisInBody);
    public double ThetaTotal => ThetaBody + TorsionDefaults.CarrierInertia;
    public bool AxisThroughCentre => Math.Abs(AxisOffset) < 1e-9;
    // display metres; −1 if the axis misses the centre of mass (the ellipsoid there says nothing about this axis)
    public double AxisRadius => AxisThroughCentre ? Body.EllipsoidRadius(AxisInBody) : -1;
    // the turning group (carrier, mount, body) about the vertical axis
    public double GroupAngle => Spinning ? SpinAngle : Oscillator.Phi;
    public double Omega => Spinning ? SpinRpm * 2 * Math.PI / 60 : Oscillator.PhiDot;


    void Awake() {
        Body = BodyCatalog.Create(BodyId, Aspect);
        Oscillator = new TorsionOscillator(ThetaTotal, TorsionDefaults.TorsionConstant, TorsionDefaults.Damping);
        Wheel = new FallingMassWheel(WheelDefaults.WheelInertia, WheelDefaults.SmallRadius, WheelDefaults.RimRadius,
                                     WheelDefaults.FrictionTorque, FallingMassKg);
    }


    // ---- a complete state (ApplyPreset) ----

    public void Configure(InertiaPreset p) {
        CurrentSetup = p.setup == "wheel" ? Setup.Wheel : Setup.Torsion;
        BodyId = BodyCatalog.Exists(p.body) ? p.body : "rod";
        Aspect = Mathf.Clamp(p.aspect, 1f, 6f);
        TiltDeg = Mathf.Clamp(p.tiltDeg, -180f, 180f);
        YawDeg = Mathf.Clamp(p.yawDeg, -180f, 180f);
        AxisOffset = Mathf.Clamp(p.axisOffset, -0.16f, 0.16f);
        AmplitudeDeg = Mathf.Clamp(p.amplitudeDeg, 0f, 120f);
        Oscillating = p.oscillating;
        Spinning = p.spinning;
        SpinRpm = Mathf.Clamp(p.spinRpm, 0f, 120f);
        FallingMassKg = Mathf.Clamp(p.fallingMassKg, 0.01f, 2f);
        Plot = p.plot == "polar" ? PlotKind.Polar : p.plot == "steiner" ? PlotKind.Steiner : PlotKind.None;
        Oscillator.SetTorsionConstant(p.torsionConstant > 0 ? p.torsionConstant : TorsionDefaults.TorsionConstant);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(p.show), Show);

        RebuildBody();
        PolarPoints.Clear();
        SteinerPoints.Clear();
        plotSeed = UnityEngine.Random.Range(1, int.MaxValue);
        Picks.Clear();
        Marks.Clear();
        MarksMade = 0;
        WheelDone = false;
        Wheel.SetMass(FallingMassKg);
        Wheel.Reset();
        Restart();
        AddPlotPoint();
        PlotVersion++;
        MarksVersion++;
        CameraVersion++;
        ApplyCamera();
    }

    // a fresh run with the current settings: the oscillation from its amplitude, the spin from 0, the clock from 0
    public void Restart() {
        Run++;
        Segment++;
        SimTime = 0;
        SpinAngle = 0;
        Oscillator.SetInertia(ThetaTotal);
        if (Oscillating) Oscillator.Start(AmplitudeDeg * Math.PI / 180);
        else Oscillator.Stop();
    }


    // ---- changes that restart ----

    public void SetBody(string id) {
        if (!BodyCatalog.Exists(id) || id == BodyId) return;
        BodyId = id;
        RebuildBody();
        PolarPoints.Clear();
        SteinerPoints.Clear();
        AddPlotPoint();
        PlotVersion++;
        Restart();
        CameraVersion++;
        ApplyCamera();
    }


    // ---- changes that continue (new segment) ----

    public void SetTiltDeg(float v) {
        TiltDeg = Mathf.Clamp(v, -180f, 180f);
        Continue();
        AddPlotPoint();
    }

    public void SetYawDeg(float v) {
        YawDeg = Mathf.Clamp(v, -180f, 180f);
        Continue();
    }

    public void SetAxisOffset(float metres) {
        AxisOffset = Mathf.Clamp(metres, -0.16f, 0.16f);
        Continue();
        AddPlotPoint();
    }

    public void SetAspect(float k) {
        Aspect = Mathf.Clamp(k, 1f, 6f);
        if (BodyId == "cuboid") RebuildBody();
        Continue();
    }

    public void SetSpinRpm(float rpm) {
        SpinRpm = Mathf.Clamp(rpm, 0f, 120f);
        Segment++;
    }

    // deflect by the amplitude and let go (the panel's "Auslenken"); also from rest
    public void StartOscillation() {
        Oscillating = true;
        Spinning = false;
        Oscillator.SetInertia(ThetaTotal);
        Oscillator.Start(AmplitudeDeg * Math.PI / 180);
        Segment++;
    }

    public void SetAmplitudeDeg(float deg) {
        AmplitudeDeg = Mathf.Clamp(deg, 0f, 120f);
        StartOscillation();
    }

    public void SetFallingMassKg(float kg) {
        FallingMassKg = Mathf.Clamp(kg, 0.01f, 2f);
        Wheel.SetMass(FallingMassKg);
        if (!Wheel.Released || WheelDone) Wheel.Reset();
        Segment++;
    }

    // Part B: let the mass fall. A new strip of marks; the old run's marks stay on the rim, shifted (WheelRun)
    public void Release() {
        if (CurrentSetup != Setup.Wheel) return;
        WheelRun++;
        Wheel.SetMass(FallingMassKg);
        Wheel.Release();
        Marks.Clear();
        Marks.AddRange(Wheel.Marks(WheelDefaults.MarkInterval, wheelRng.NextDouble() * WheelDefaults.MarkInterval,
                                   WheelDefaults.MarkNoise, wheelRng));
        MarksMade = 0;
        WheelDone = false;
        Picks.Clear();
        MarksVersion++;
        Segment++;
        simTime.SetPaused(false);
    }

    // a mark on the flat strip (StripPanel): picked again, it is unpicked
    public void TogglePick(int index) {
        if (!WheelDone || index < 0 || index >= Marks.Count) return;
        if (!Picks.Remove(index)) Picks.Add(index);
        Picks.Sort();
        MarksVersion++;
    }

    public void ClearPicks() {
        Picks.Clear();
        MarksVersion++;
    }

    // a pick as read with a ruler: to half a millimetre
    public static double ReadPosition(TimeMark mark) =>
        Math.Round(mark.Position / WheelDefaults.ReadingStep) * WheelDefaults.ReadingStep;

    public void StopwatchCommand(string cmd) {
        switch (cmd) {
            case "start": StopwatchRunning = true; break;
            case "stop": StopwatchRunning = false; break;
            case "toggle": StopwatchRunning = !StopwatchRunning; break;
            case "reset": StopwatchRunning = false; Stopwatch = 0; break;
        }
    }

    public void HelpersChanged() => PlotVersion++;


    private void Continue() {
        Oscillator.SetInertia(ThetaTotal);
        Segment++;
    }

    private void RebuildBody() {
        Body = BodyCatalog.Create(BodyId, Aspect);
        Oscillator.SetInertia(ThetaTotal);
        BodyVersion++;
    }

    // a "measured" point: the exact value with a little scatter, the same for the same setting within one preset
    private void AddPlotPoint() {
        if (Plot == PlotKind.Polar && AxisThroughCentre) {
            float angle = (float)TiltDeg;
            PolarPoints.RemoveAll(p => Mathf.Abs(p.x - angle) < 0.01f);
            double r = Math.Sqrt(Body.Principal.Moments[0] / ThetaBody) * Scatter(angle, 0.012);
            PolarPoints.Add(new Vector2(angle, (float)r));
            PlotVersion++;
        } else if (Plot == PlotKind.Steiner) {
            float d2 = (float)(AxisOffset * AxisOffset * 1e4);
            SteinerPoints.RemoveAll(p => Mathf.Abs(p.x - d2) < 0.01f);
            double through = Body.ThetaAbout(Body.CentreOfMass, AxisInBody);
            SteinerPoints.Add(new Vector2(d2, (float)(ThetaBody / through * Scatter(d2, 0.01))));
            PlotVersion++;
        }
    }

    private double Scatter(float key, double relative) {
        var rng = new System.Random(plotSeed ^ Mathf.RoundToInt(key * 100));
        return 1 + relative * (2 * rng.NextDouble() - 1);
    }


    // ---- camera: where to look for each setup (the plot panel takes the right part of the view) ----

    private void ApplyCamera() {
        if (orbitCamera == null) return;
        if (CurrentSetup == Setup.Wheel) {
            // the whole wheel, the mass and the wire; after the run the strip panel covers the lower third
            orbitCamera.SetView(-22f, 10f, 1.45f, new Vector3(0.02f, 0.47f, 0f));
            return;
        }
        float reach = (float)Body.BoundingRadius;
        float yaw = 30f, pitch = 20f;
        float distance = Mathf.Clamp(0.45f + 2.4f * reach, 0.55f, 1.3f);
        // with the stand: just above the carrier, so carrier and body are in view; without: the body's fixed height
        Vector3 target = new Vector3(0f, Show.stand ? TorsionView.CarrierTop + 0.45f * reach : TorsionView.FloatHeight(reach), 0f);
        if (Plot != PlotKind.None) {
            // the panel takes the right ~40 % of the view: look to the right of the body, a little farther back
            distance *= 1.15f;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            target += right * (0.3f * distance);
        }
        orbitCamera.SetView(yaw, pitch, distance, target);
    }


    // ---- time ----

    void FixedUpdate() {
        double dt = Time.fixedDeltaTime;
        if (dt <= 0 || Body == null) return;
        SimTime += dt;
        if (StopwatchRunning) Stopwatch += dt;

        if (CurrentSetup == Setup.Torsion) {
            if (Spinning) SpinAngle += SpinRpm * 2 * Math.PI / 60 * dt;
            else if (Oscillating) Oscillator.Step(dt);
            return;
        }

        if (Wheel.Released && !WheelDone) {
            Wheel.Step(dt);
            int made = 0;
            while (made < Marks.Count && Marks[made].Time <= Wheel.Time) made++;
            if (made != MarksMade) {
                MarksMade = made;
                MarksVersion++;
            }
            if (Wheel.OneRevolution) {
                WheelDone = true;           // one revolution on the paper: the wheel is held, the strip taken off
                MarksMade = Marks.Count;
                MarksVersion++;
            }
        }
    }
}
