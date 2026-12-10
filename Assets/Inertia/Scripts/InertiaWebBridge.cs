using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state. Fields missing in the page's JSON keep these defaults, so a preset never depends on what ran
// before. The field names are the JSON keys (the module's sim-presets.ts).
[Serializable]
public class InertiaPreset {
    public string setup = "torsion";                // "torsion" (Part A, also p8's driven axis) | "wheel" (Part B)
    public string body = "rod";                     // BodyCatalog.Ids
    public float aspect = 4f;                       // the cuboid's edge ratio k (k : √k : 1)
    public float tiltDeg = 0f;                      // the body turned about the horizontal x axis …
    public float yawDeg = 0f;                       // … after turning it about its own vertical axis
    public float axisOffset = 0f;                   // m: the axis moved from the centre of mass along the body's x
    public float amplitudeDeg = 45f;                // the deflection when the oscillation starts
    public bool oscillating = false;                // start oscillating with the preset
    public bool spinning = false;                   // driven at spinRpm about the vertical axis instead (p8)
    public float spinRpm = 30f;
    public float torsionConstant = 0f;              // D* in N m/rad; 0 = the default (TorsionDefaults)
    public float fallingMassKg = 0.2f;              // Part B
    public string plot = "none";                    // "none" | "polar" | "steiner": the panel in the scene
    public float timeScale = 1f;
    public bool paused = false;
    public InertiaHelperFlags show = new InertiaHelperFlags();
}


[Serializable]
public class InertiaReadyMessage {
    public string source = "inertia-sim";
    public string type = "ready";
}


[Serializable]
public class InertiaPick {
    public int index;                               // the mark's number, 0 = the first mark after the release
    public float positionMm;                        // on the flat strip, read to 0.5 mm
}


// ~10 Hz in real time, also while paused. Never a moment of inertia in SI units, never a period (the students time it
// with the stopwatch) and never an acceleration (Part B's a is theirs to find): the module's design_notes.md, section 4.
[Serializable]
public class InertiaStateMessage {
    public string source = "inertia-sim";
    public string type = "state";
    public int run;                                 // +1 on every restart (preset, body)
    public int segment;                             // +1 on every restart and every change of the experiment
    public float time;                              // s of simulated time since the restart
    public string setup;
    public string body;
    public float tiltDeg;
    public float yawDeg;
    public float axisOffset;                        // m
    public float aspect;
    public float phiDeg;                            // torsion angle (or the spin angle while spinning), continuous
    public bool oscillating;
    public bool spinning;
    public float axisRadius;                        // the ellipsoid's radius along the axis, display m; −1 off the centre
    public float stopwatch;                         // s, simulated time
    public bool stopwatchRunning;
    public int polarPoints;
    public int steinerPoints;
    public float fallingMassKg;
    public bool released;                           // Part B: the mass is falling or has fallen
    public bool wheelDone;                          // one revolution recorded, the strip lies flat
    public int marks;                               // marks made so far in this run
    public InertiaPick[] picks = new InertiaPick[0];
    public bool paused;
}


// The scene's end of the page ↔ simulation contract (the PrecessionModule pattern). Commands arrive through the
// template script (origin check, allowlist) as unityInstance.SendMessage("WebBridge", method, value); the value is a
// number or a string, so structured data comes as JSON. Answers go as JSON through ModuleBridge.jslib to window.parent.
public class InertiaWebBridge : MonoBehaviour {
    [SerializeField] private InertiaSim sim;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"body\":\"cuboid\",\"aspect\":4,\"tiltDeg\":30,\"show\":{\"axis\":true,\"ellipsoid\":true,\"radiusMarker\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly InertiaStateMessage state = new InertiaStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void ModulePostToParent(string json);                 // Assets/Shared/Plugins/ModuleBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new InertiaPreset();
        if (!TryOverwrite(json, preset)) return;
        sim.Configure(preset);
        simTime.SetTimeScale(preset.timeScale);
        simTime.SetPaused(preset.paused);
    }

    // partial: {"ellipsoid":false} changes only the ellipsoid
    public void SetHelpers(string json) {
        if (TryOverwrite(json, sim.Show)) sim.HelpersChanged();
    }

    public void SetBody(string id) => sim.SetBody(id);
    public void SetTiltDeg(float v) => sim.SetTiltDeg(v);
    public void SetYawDeg(float v) => sim.SetYawDeg(v);
    public void SetAxisOffset(float metres) => sim.SetAxisOffset(metres);
    public void SetAspect(float k) => sim.SetAspect(k);
    public void SetAmplitudeDeg(float v) => sim.SetAmplitudeDeg(v);
    public void SetSpinRpm(float v) => sim.SetSpinRpm(v);
    public void SetFallingMassKg(float v) => sim.SetFallingMassKg(v);
    public void StartOscillation() => sim.StartOscillation();
    public void Release() => sim.Release();
    public void ClearPicks() => sim.ClearPicks();
    public void Stopwatch(string cmd) => sim.StopwatchCommand(cmd);              // "start" | "stop" | "toggle" | "reset"
    public void SetTimeScale(float v) => simTime.SetTimeScale(v);
    public void SetPaused(float on) => simTime.SetPaused(on > 0.5f);
    public void Restart() => sim.Restart();


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        Post(JsonUtility.ToJson(new InertiaReadyMessage()));
        // opened directly (editor, a build without a page): show something sensible
        ApplyPreset(testPreset);
    }


    // after the views; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval || !sim.Ready) return;
        sinceState = 0f;

        state.run = sim.Run;
        state.segment = sim.Segment;
        state.time = (float)sim.SimTime;
        state.setup = sim.CurrentSetup == InertiaSim.Setup.Wheel ? "wheel" : "torsion";
        state.body = sim.BodyId;
        state.tiltDeg = (float)sim.TiltDeg;
        state.yawDeg = (float)sim.YawDeg;
        state.axisOffset = (float)sim.AxisOffset;
        state.aspect = (float)sim.Aspect;
        state.phiDeg = (float)(sim.GroupAngle * Mathf.Rad2Deg);
        state.oscillating = sim.Oscillating;
        state.spinning = sim.Spinning;
        state.axisRadius = (float)sim.AxisRadius;
        state.stopwatch = (float)sim.Stopwatch;
        state.stopwatchRunning = sim.StopwatchRunning;
        state.polarPoints = sim.PolarPoints.Count;
        state.steinerPoints = sim.SteinerPoints.Count;
        state.fallingMassKg = (float)sim.FallingMassKg;
        state.released = sim.Wheel.Released;
        state.wheelDone = sim.WheelDone;
        state.marks = sim.MarksMade;
        if (state.picks.Length != sim.Picks.Count) state.picks = new InertiaPick[sim.Picks.Count];
        for (int i = 0; i < sim.Picks.Count; i++) {
            TimeMark m = sim.Marks[sim.Picks[i]];
            state.picks[i] ??= new InertiaPick();
            state.picks[i].index = m.Index;
            state.picks[i].positionMm = (float)(InertiaSim.ReadPosition(m) * 1000);
        }
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }


    private void Post(string json) {
        lastMessage = json;
#if UNITY_WEBGL && !UNITY_EDITOR
        ModulePostToParent(json);
#endif
    }

    // JsonUtility throws on malformed JSON; a bad message from the page must not stop the simulation
    private static bool TryOverwrite(string json, object target) {
        try {
            JsonUtility.FromJsonOverwrite(json, target);
            return true;
        } catch (ArgumentException e) {
            Debug.LogWarning($"InertiaWebBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
