# Design notes — INTERAPT Unity simulations

What was built and why: the decisions behind the Unity simulations of the INTERAPT learning modules, for anyone (or any Claude session) who extends one or adds the next. **How to** run, test and release is in `README.md`; this file doesn't repeat it.

The repo began as the Kreiselpräzession simulation, built by Carlo (physics education group, Göttingen) with Claude, 2026-10-02 to 2026-10-30. The original simulation was Carlo's Unity/C# learning project (Carlo wrote the code, Claude tutored); the module build was written by Claude and checked step by step by Carlo in the editor. This file replaces the working log `learning_migration.md` (gitignored, local only). On 2026-12-09 it became the home of **all** Unity simulations of the learning modules (section 1), and the original was frozen (section 4).

The assembly game (section 5, *Assembly game*) was built by Melissa Atik (fork [MelissaAtik/precession-simulation](https://github.com/MelissaAtik/precession-simulation), remote `setup` here) and merged on 2026-11-09.

Related: the learning module [`../interapt-precession-module`](https://github.com/CVC97/Ilias-Precession-Module) has its own `design_notes.md` for the page side (learning path, the seven embeds, panel rules, the sim contract as the page uses it). The lecture demonstrations (noir look, own site) are a separate Unity project, [`../../engine-simulations`](../../engine-simulations), laid out the same way (section 1). Rough lab data are in `experimental.md` (gitignored).


## 1 The project: one Unity project for all module simulations

**Decision (Carlo, 2026-12-09):** every Unity simulation used in an INTERAPT learning module lives in this one project, with one look, shared materials and shared code. Reasons: the modules should look and behave alike, fixes (camera, bridge, look) reach every simulation, and the knowledge stays in one place. The layout follows `engine-simulations`, which already holds eight lecture simulations this way.

### Status (2026-12-09)

| Simulation | Module | Scene | Build profile → output | Release | Live |
|---|---|---|---|---|---|
| Precession (lab gyroscope, simple top, assembly game) | `interapt-precession-module` | `Assets/Precession/PrecessionScene.unity` | *Web - Precession - Release* → `Builds/PrecessionWeb/` | tag `precession-sim-v*` + release file `PrecessionWeb.zip` (up to v1.4.0: `module-sim-v*`, `ModuleWeb.zip`) | `module-sim-v1.4.0` |
| Inertia (Drehgestell with bodies and ellipsoid, the wheel of Part B; section 9) | `interapt-inertia-module` | `Assets/Inertia/InertiaScene.unity` | *Web - Inertia - Release* → `Builds/InertiaWeb/` | tag `inertia-sim-v*` + release file `InertiaWeb.zip` | none yet (built locally 2026-12-10) |
| Original noir top (**frozen**, section 4) | none (standalone) | source only in the history | – | tag `sim-v*` → GitHub Pages from `docs/` | `sim-v1.1.0` |

Next candidate (the portal's `roadmaps.md`): Magnetfelder (Versuche 14 + 15). The Pohl module's simulations are 2D canvases and stay in that module.

### Layout

| Where | What | Rule |
|---|---|---|
| `Assets/Shared/` | what every simulation uses: `Physics/Vec3d` (assembly `SharedPhysics`, no engine references), `Scripts/` (`SimulationTime`, `OrbitCamera`, `PhysicsToUnity`, `ArrowBase`, `VectorArrow`, `VectorArrow3D`, `ConeMesh`, `HelperCone`, `VectorLabel`), `Plugins/ModuleBridge.jslib`, `Editor/SimBuild.cs`, the studio stage (`Materials/ModuleFloor`, `ModuleLabel`, `ModuleDashedLine`; `ModuleVolumeProfile.asset`; `Textures/` studio HDR, reflection cubemap, dash texture; `Meshes/SmoothCylinder`), `link.xml` | no simulation's names in it; a change here reaches every simulation at its next build, so check them all |
| `Assets/<Name>/` | one folder per simulation: scene `<Name>Scene.unity`, `Physics/` (own assembly, no engine references), `Scripts/`, `Editor/<Name>SceneSetup.cs` (menu *<Name> → …*), `Materials/`, `Tests/EditMode/` (assembly `<Name>Tests.EditMode`), parameter assets | nothing in another simulation's folder refers to it |
| `Assets/Settings/` | URP assets (project-wide), one build profile *Web - <Name> - Release* per simulation, with its own scene list | the global scene list is not used by any profile |
| `Assets/WebGLTemplates/` | one template per simulation (Unity needs them here): `PrecessionModule` | |
| `Tools/` | `package-web-build.sh <Name>`, `precession-bridge-test.html` | |

- **"Module" in a name means the learning-module look and build**, as opposed to the original (now frozen) and the noir lecture look: `ModuleGyroscopeController`, `ModuleWebBridge`, `ModuleFloor`, `ModuleVolumeProfile`. Class names were not changed with the move (a renamed MonoBehaviour needs its file renamed too, and the scene finds it by the file's GUID; nothing would be gained).
- **One build, one release per simulation**, never one build for all: each module downloads only its simulation and pins its own release (`sim.version`), so a change for one module can't reach another module by accident. Every build still carries the project-wide packages (URP, TMP, ProBuilder, Input System).
- **`.jslib` files are global:** Unity links every `.jslib` of the project into every web build, and two functions of the same name collide. Hence one shared `ModuleBridge.jslib` (`ModulePostToParent`, `ModuleIsEmbedded`); it doesn't know any simulation's messages, the C# side writes them.
- **Materials:** only the stage (floor, labels, dashed lines) is in `Shared/Materials` so far. Apparatus metals (`ModuleWheel` brushed aluminium, `ModuleAxle` polished steel, `ModuleTower` satin aluminium, `ModuleBase` matt dark gray) and the vector colours are still in `Precession/Materials` under the gyroscope's part names: move a material to `Shared` (and give it a neutral name) when the second simulation uses it, not before.
- **Moving assets:** always with their `.meta` (in the editor, or `git mv` of both while the editor is closed): scenes and prefabs refer to assets by the `.meta`'s GUID, not by path. Editor scripts and build profiles refer by path and must be updated by hand.

### Adding a simulation

1. Folder `Assets/<Name>/` as above; physics as a plain C# assembly referencing `SharedPhysics`, tested with NUnit (also with `dotnet` while the editor holds the lock, section 6).
2. Scene built by editor menu items (*<Name> → …*), not by hand, when the work is shared between people and sessions. The studio look is so far in `PrecessionSceneSetup.ApplyLook`: move the lights, fog, reflection and post-processing part to `Shared/Editor` when the second simulation needs it.
3. Map physics → Unity in one helper (`PhysicsToUnity`); decide once whether the frame change is a rotation or a mirror.
4. Bridge pattern: one MonoBehaviour with one public method per command on an object named `WebBridge`; `ApplyPreset` as a complete state with explicit defaults; messages through `ModuleBridge.jslib` to `window.parent` with the own origin; a template that checks origin and source, allowlists commands and queues them until Unity runs; a run counter (and a segment counter if parameters can change without a restart); state at ~10 Hz in real time. The `PrecessionModule` template is the model; its source names (`precession-module`, `precession-sim`) and allowlist are the precession's.
5. Build profile *Web - <Name> - Release* (own scene list, own template), a menu item and a command-line method in `SimBuild`, output `Builds/<Name>Web`; release with `Tools/package-web-build.sh <Name>`, tag `<name>-sim-v*`, release file `<Name>Web.zip`; the module gets a `sim.version` and a `fetch-sim.sh` like the precession module's.
6. Design the presets page by page before the code (the precession module's notes, section 8).


## 2 Precession: physics model

`Assets/Precession/Physics/GyroscopeModel` and `Assets/Shared/Physics/Vec3d` are plain C# with **no Unity reference** (assemblies `GyroscopePhysics` and `SharedPhysics`, `noEngineReferences`; the original used the same model). That keeps the physics testable with `dotnet` while the editor holds the project lock, and keeps it free of Unity's `float`.

| Decision | Why |
|---|---|
| **Own integrator, not PhysX** | PhysX clamps angular velocity and approximates gyroscopic terms; precession and nutation would be wrong exactly where they matter. |
| **Symmetric heavy top in Euler angles** (z-x-z: φ precession, θ tilt, ψ spin), **reduced form**: state (θ, θ̇, φ, ψ), φ̇ and ψ̇ from the conserved momenta p_φ, p_ψ | Fewer equations, conservation holds by construction, energy is the remaining numerical check. φ̈ is not needed. Singular only at θ = 0/π (division by sin²θ), never reached. |
| **RK4 with substeps in `FixedUpdate`, `double` throughout** | Explicit Euler is unstable for the nutation (amplitude grows each step; measured). RK4 at h ≈ 2 ms keeps the energy error at ~10⁻¹⁴ of m g l. |
| **Right-handed, z up** in the physics | Textbook frame; conversion to Unity happens only in the view (section 3). |
| Vectors `AxisDirection`, `AngularVelocity`, `AngularMomentum` (L = I₁ω + (I₃ − I₁)ω₃ê₃), `Torque` | Coordinate-free forms; checked by L·ẑ = p_φ and L·ê₃ = p_ψ to rounding error. |

**Module extensions** (additive; the original constructor reproduces the old model bit for bit, checked by a regression test):
- `FromInertia(i1, i3, k)` with a **torque constant k** instead of m g l (lab: k = m_z g r of the add-on weight; k = 0 is the balanced, force-free gyroscope). A static factory, not a constructor overload: a 3-argument call to the old constructor would otherwise silently pick the new one.
- p_ψ is a state variable (needed for **friction**: bearing torque −c ψ̇, so dp_ψ/dt = −c ψ̇ while p_φ stays conserved).
- `Push(Δθ̇, Δφ̇)` recomputes the momenta from the new velocities; `SetState` takes over a running state (used when a slider changes the parameters, section 5).
- `SteadyPrecessionRate(θ, ω₃)`: the slow root of θ̈ = 0, written as 2b/(a + sign(a)√D) to avoid cancellation. NaN if the top is too slow for steady precession (guided start then falls back to released).
- Tests: `Assets/Precession/Tests/EditMode/GyroscopeModelTests.cs` (energy conservation loaded and balanced, ω_P against m_z g r/(I₃ω₃), θ-independence, nutation frequency growing with ω₃, reversed spin, continuation).

Physics notes worth knowing:
- ω⃗ is **not** on the figure axis: φ̇ẑ and θ̇ê_N add a transverse part, angle ≈ ω_⊥/ω₃ (≈ 1° at 3000 rpm on the original top, ∝ 1/ω₃²). L⃗ deviates I₁/I₃ times more. This is correct and shown on purpose.
- The fast-top precession rate Ω = m g l/(I₃ω₃) is independent of θ; the exact steady rate depends weakly on θ, and steady precession exists only for I₃²ω₃² ≥ 4 k I₁ cos θ.


## 3 Precession: display conventions

| Decision | Why |
|---|---|
| **Vectors only swap axes, angles change sign** (`PhysicsToUnity`, shared). Physics (x, y, z) → Unity (x, z, y): physics x, y, z become Unity's right, forward, up, which is again a right-handed set, so geometrically the map is a rotation and every vector, L⃗ and D⃗ included, maps by swapping y and z. Unity's rotation API, however, counts angles by the left-hand rule, so angles passed to `AngleAxis` get a minus. Pose = `precession * tilt` on the gyroscope root, spin on the rotor child. | Without the minus, the picture is a consistent mirror image that looks plausible (mechanics is parity-invariant) but contradicts the arrows computed in physics coordinates. Check: seen from the free end, a positive ω₃ turns counterclockwise. |
| **The hierarchy is the Euler-angle chain**: Gyroscope root at the pivot (φ, θ), Body (not spinning), Rotor (ψ). Only leaf meshes are scaled. | Each degree of freedom is one transform; a scaled parent would skew rotating children. |
| **Display spin limiter** (`maxVisibleSpinRps`): the drawn spin follows ψ̇ × timeScale, clamped to a few turns per *real* second, direction kept; `SpinDisplayLimited` tells the UI. | 3000 rpm at 60 fps is 300° per frame: the wheel appears to turn backwards (aliasing). In slow motion the true spin shows automatically. The UI says honestly when the display is slowed. |
| **`SimulationTime`** owns pause and slow motion; it scales `Time.fixedDeltaTime` with `timeScale`. | `FixedUpdate` runs on game time: at 0.05× without scaling the physics stepped 2.5 times per real second and the motion jumped. Scaled, it runs at 50 Hz real time and gets more accurate. One owner, because uGUI and the web bridge both pause. |
| Camera and UI use **unscaled time**; cameras move in `LateUpdate`. | The camera must work while paused; `LateUpdate` avoids a one-frame lag behind the pose. |
| Trail is cleared after each reset, after the new pose is applied. | Otherwise the jump to the start pose draws a straight line. |
| **Arrows behind an abstract `ArrowBase`** (`VectorArrow` line version, `VectorArrow3D` cylinder + procedural cone from `ConeMesh`). | `VectorDisplay` doesn't care which; both stay swappable in the Inspector. |


## 4 The original build (frozen)

**Frozen on 2026-12-09 (Carlo):** the noir top stays online as it is (GitHub Pages, `sim-v1.1.0`, built from `docs/`), but it is no longer part of the project: its scene, scripts (`GyroscopeController`, `WebBridge`, `ControlPanel`, `SliderRow`, `ModelTest`, `RotorSpin`, `PrecessionCone`), prefabs, materials, template `Precession`, editor menu *Noir → …*, build profile *Web - Desktop - Release* and `Design/thumbnail.svg` were removed from `master`. Its source is at the tag **`sim-v1.1.0`** (the live build) and on `master` up to `34ad1f8`. `docs/` and `.github/workflows/pages.yml` stay, so the site could be redeployed; don't push another `sim-v*` tag. Renaming the GitHub repo would move the Pages URL (`cvc97.github.io/Ilias-Precession-Module-Simulation/`), which is why it keeps its old name. Its successor for lectures is the Vorlesungskreisel in `engine-simulations`. What it was:

- **Toy top on a tip** (disk 6 cm, axle 10 cm, pivot ball), chosen over the lab's horizontal gyroscope for the standalone demo.
- **Noir look** ("Sin City"): black stage, spotlight pool with hard shadows, camera-relative rim light, black-and-white metal, colour only for the red marker and the arrows (L yellow, ω white, D red, emissive with bloom), film grain, vignette, snow that only lights up in the cone (particles run on game time, so pause freezes them). Arrows are URP Lit with black base + HDR emission: the editor-only `SimpleDots` test shader had made them pink in the build.
- **Labels L⃗, ω⃗, D⃗** (menu *Noir → Add vector labels*, `Assets/Editor/NoirSceneSetup.cs`): the module's `VectorLabel` and typesetting in the arrows' colours, at the same size on screen. Differences: black halo instead of white (a white one would swallow the white ω⃗ on the black stage), and ω⃗ sits beside its tip, because L⃗ and ω⃗ are nearly collinear with a fixed length ratio (0.156 vs. 0.126 m at 3000 rpm), so their tips close up at low rpm.
- **Trail fed from the integration, not from the pose:** a released top at 3000 rpm nutates at 8.3 Hz with cusps, while the pose changes only at the physics rate (50 Hz), so an automatic trail gets about 6 points per nutation and looks like a jagged polygon. `GyroscopeController` adds 8 points per physics step with `TrailRenderer.AddPosition`, skipping points closer than `minVertexDistance`. `emitting` must stay on: with it off the trail disappeared without any error. The look (grey instead of white, rounded corners) is menu *Noir → Apply trail look*.
- **Controls stay uGUI** in the standalone build. An HTML UI in the template was considered and dropped: the module needs Angular components anyway, so it would have been built twice; only the bridge is reused.
- `WebBridge` (`SetRpm`, `SetTheta0`, `SetPhiDot0`, `SetTimeScale`, `SetPaused`, `Restart`, `SetShow*`, `SetSnow`) is the JS → C# entry for console tests; `hideUguiInBrowser` stays off.
- Template `Precession`: full-window canvas at devicePixelRatio (capped at 2), noir loading screen, German error text, `window.unityInstance`. The template thumbnail follows Unity's PWA style (`Design/thumbnail.svg`, outside `Assets/` so it isn't copied into builds).
- Deploy: the build in `docs/` is committed only for a release; `.github/workflows/pages.yml` publishes `docs/` only on a `sim-v*` tag. Gzip with decompression fallback, because GitHub Pages sends no `Content-Encoding`.


## 5 Precession: the module build

Why a separate build (Carlo): the lab uses a **horizontal gyroscope balanced at its pivot** with add-on weights, not a top on a tip; the module needs labels, axes and cones; the noir look distracts from the learning target. Until the original was frozen it stayed untouched (scene, look, `docs/`, `sim-v*`); module code lived under `Assets/Module/` (now `Assets/Precession/`), shared code was only extended.

**How it was built:** every scene change is an editor script, menu *Precession → …* (until 2026-12-09 *Module → …*) in `Assets/Precession/Editor/PrecessionSceneSetup.cs` (apply studio look, build lab gyroscope, add simple top, add helpers, add precession cone, add nutation cones, use module web bridge, remove leftovers of the original). The first two steps, *Create module scene* (a copy of the original's scene) and *Use module controller*, needed the original and went with it; they are in the history. "Once" items refuse to run twice; *Apply studio look* and the cone items are rerunnable and overwrite manual tweaks. Reason: reproducible, reviewable, and the YAML is never edited by hand.

### Apparatus

Two apparatus in one build, chosen by the page's preset (learning path lab → simple top → lab, see the module's notes):

| | Lab gyroscope (`LabGyroscope.asset`) | Simple top (`SimpleTop.asset`) |
|---|---|---|
| Parameters (lab values rounded generously, `experimental.md`) | I₃ ≈ 0.01 kg m² (wheel 1.3 kg, R 0.12 m); I₁ ≈ 0.05 kg m² + m_z r²; counterweight 0.9 kg at 0.17 m; notch r = 0.27 m; k = m_z g r; friction c = f · I₃/τ, τ = 120 s, factor f from the page (0 = none, 1 = lab) | disk 1 kg, R 0.10 m, lever arm 0.167 m (the original's proportions), k = m g l |
| Limits | 800 rpm; θ₀ 60–120° (beyond, the wheel hits the stand) | 3000 rpm; θ₀ 20–100°; no collision handling (below ~600 rpm it falls through its tower) |
| Spin sign | −1: L⃗ points from the pivot through the wheel, as in textbook figures | +1 |
| Typical times | 30 g, 400 rpm: T_P ≈ 31 s; balanced: T_N ≈ 0.8 s | 2400 rpm, 60°: T_P ≈ 4.8 s |

- **θ convention [Carlo]:** θ is the angle between L⃗ (wheel side) and the vertical, for both apparatus, as in the module text. The model's figure axis points to the torque side, so the controller maps θ = π − θ_model for spin sign −1 (`ThetaOfL`, its own inverse). Model and tests unchanged.
- `ApparatusParameters` (abstract ScriptableObject) → `LabGyroscope`, `SimpleTop`; `ApparatusRig` holds each apparatus's parts, θ₀ limits, arrow scales and cone lengths. `ModuleGyroscopeController` implements `IGyroscopeModelSource`, so `VectorDisplay` worked with the original's controller too.
- **Setters only mark changes; one apply per `FixedUpdate`.** Apparatus and start mode **restart** (`Run` + 1). Drehzahl, Zusatzgewicht and Neigung **continue** the running gyroscope (`Segment` + 1, from v1.1.0, Carlo: a slider must not put the gyroscope back to its start pose): the model is rebuilt and takes over φ, ψ, θ̇; in guided mode φ̇ shifts by the change of the steady rate, so a calm precession stays calm and nutation keeps its deviation.
- **Start modes:** guided = φ̇₀ at the steady rate (no nodding); released = axle at rest (dip ∝ m_z/ω_R², cusps).

### Assembly game (Melissa Atik, from module-sim-v1.4.0)

The students build the lab gyroscope before it runs: parts on a tray in front of the stand (Rad, Zusatzgewicht, Lagerbock, Lichtschranke, Achse, the distractor Pendelgewicht, Ausgleichsgewicht, in a mixed order that doesn't give the build order away), dragged or clicked onto numbered glowing markers that appear in the order the apparatus allows. Then balancing with the counterweight (it snaps in after 0.5 s within 4 mm of m_w d_w / m_c ≈ 17.3 cm), the add-on weight into the notch (the unspun axle tips), spinning up by hand while the axle is held level (the light barrier's LED flashes once per turn), and letting go: from there `ModuleGyroscopeController` runs the real precession (released start, 400 rpm, 30 g).

- **A mode of the precession scene, not a scene of its own:** `AssemblyMode` is created at runtime by `ModuleWebBridge`, takes the lab rig's parts apart and puts them back (`End`). One build, one release, one download for the students.
- **Started by the page** with `ApplyPreset {"mode":"assembly"}`; any other preset ends it. Commands `AssemblyBalance`, `AssemblyAction`, `AssemblySelect`, `AssemblyPlace`, `AssemblyReset`, `SetCameraView`; on every event a message `type:"assembly"` (phase, placed parts, shown markers, event, part, marker). The page writes its own hint texts from event + part + marker; the sim's German texts (`AssemblyMode.Texts`) appear only in its own panel.
- **Standalone vs. embedded** (`ModuleIsEmbedded` in the `.jslib`: `window.parent !== window`): opened directly (editor, Melissa's GitHub Pages build) the game starts by itself with the IMGUI panel `AssemblyPanel`; inside a module page neither, so the other six embeds show no Unity UI. Decided 2026-11-09 when merging: Melissa's first version started the game and drew the panel everywhere.
- **While building, the controller is `Frozen`**: it still takes restarts and changes (Run counts on), but neither moves nor poses the apparatus; `AssemblyMode` poses it (tilt about the horizontal pivot axis without spin, damped, with stops at ±25°).
- **Camera:** `OrbitCamera.SetView`/`ResetView` (prepared views oblique, side, top), and `OrbitCamera.BlockOrbit` so a press on a part drags the part, not the view. Input through `Pointer.current`, so touch works for the parts (the camera still has no touch rotation).
- Hands and animations run in real time with each frame capped at 0.05 s, so at very low frame rates (software WebGL in headless Chrome: a few fps) they take several times longer; in a normal browser they don't.

### Look ("studio", Carlo)

A flat light look was tried first and rejected as lacking the polished feel. Now: soft warm spot + cool rim light, metal wheel and axle with a small studio reflection cubemap (128 px, `Assets/Shared/Textures`), matt dark gray base (colour means physical quantity, so apparatus takes no vector's colour), light floor fading into fog of the stage colour, gentle post (neutral tonemapping, contrast +20, bloom 0.2, blue vignette). Smooth 96-sided cylinders replace the faceted built-in ones. The stage's materials, the volume profile, the cubemap and the cylinder are in `Assets/Shared` (section 1). URP shadow distance 1 → 3 m project-wide (approved; harmless for the original). One light theme; `?theme=dark` only darkens the loading screen.

### Helpers (switchboard `ModuleHelpers`, 13 flags)

- **Colours are the module's everywhere** (sim and drawn figures): ω uni-blau-1, L uni-blau-3, D physik-gelb, precession jura-rot, figure axis and forces graphite. Arrows are **helpers, not parts**: URP Unlit, no shadows, 7 mm shafts.
- Labels L⃗, ω⃗, D⃗, ω_P as camera-facing TMP billboards with a soft white halo (an outline ate the thin italic strokes).
- **Precession = the cone swept by the figure axis** (jura-rot, apex at the pivot, on L⃗'s side, drawn at the time-averaged θ so nutation shows as the axle wobbling around it; surface fades out towards θ = 90°, rim stays). Rejected after screenshots: a curved ω_P arrow and an ω⃗_P vector (code still there, off), a dot on the arc, a cone swept by L⃗ (size depended on rpm: a metre wide on the lab).
- **Nutation cones** (balanced lab gyroscope after a push): Nutationskegel (figure axis around L⃗, graphite), Rastpolkegel (ω⃗ around L⃗, uni-blau-3), Gangpolkegel (ω⃗ around the figure axis, uni-blau-1), each with its own slant length (0.25/0.35/0.45 m) so the rims don't bunch up and the wheel doesn't hide them. For the lab (I₁ > I₃) ω⃗ lies between figure axis and L⃗ and the Gangpolkegel rolls on the outside.
- **Physics gating in the sim:** precession cone only with torque (k ≠ 0); nutation cones only without, and only once they are wider than 0.5°.
- **Never spoil the Auswertung:** the slope of ω_N vs. ω_R is I₃/I₁. No readout, label or message contains a moment of inertia or a ratio; the cones show it only geometrically.

### Bridge

```
module page ── postMessage {source:'precession-module', type:'command', cmd, value} ──► template: origin + allowlist,
                                                                                         queue until Unity runs,
                                                                                         SendMessage('WebBridge', cmd, value)
module page ◄── postMessage {source:'precession-sim', type:'ready' | 'state'} ◄── ModuleBridge.jslib ◄── ModuleWebBridge
```

- iframe on the same origin (`<base>/sim/`): freeing the WebGL context by removing the iframe is reliable, origin checks are trivial, no third-party host (GDPR).
- **Friction is a factor** f of the apparatus' lab value (`SetFriction(f)`, preset key `frictionFactor`, no restart; the page's "Lagerreibung" slider 0–5 ×). Until v1.1.0 it was on/off; an old page's 1 still means the lab value, and its old key `friction` is ignored.
- **Push strengths** can be set alone from v1.3.0: `SetPushThetaDot(v)`, `SetPushPhiDot(v)` (rad/s, no restart; they apply to the next `Push`). Before, only `ApplyPreset` set them, which restarts. Several `Push` in one physics step count once (a pending flag), so a stronger push can't be made from repeated pushes. The module's free simulation has a "Stoßstärke" slider (θ̇, 0.5–4 rad/s).
- `ApplyPreset(json)` is a **complete** state (missing keys take the class defaults, not the previous values; the default helpers are on), always one restart. `SetHelpers` is partial. State at 10 Hz real time, also while paused: `run, segment, time, apparatus, thetaDeg, phiDeg, phiDot, omegaR, omegaP, addOnMassGrams, paused, spinLimited`.
- The GameObject keeps the name `WebBridge` (SendMessage target); *Use module web bridge* gave it `ModuleWebBridge` in place of the original's component.
- Full contract as the page uses it: the module's `design_notes.md`, section 4. Keep both in sync when commands or state fields change. Test page without the module: `Tools/precession-bridge-test.html`.


## 6 Pitfalls and lessons (Unity/C#)

- **Shadowing:** `double g = gravity;` in a constructor, `bool X = …` in a method, `unit = unit;` with a same-named parameter: all compile and leave the field unset. Use `this.` and read every type name left of `=`.
- **Struct parameters are copies** (`TopState`, `Vector3`): pass with `ref`/`in`/`out` or work on the field.
- **Prefabs:** the root's position/rotation is always per instance; Prefab Mode *in Context* shows the instance's root values; scene overrides (bold in the Inspector) silently win over prefab changes; references to scene objects can't live in a prefab. Assign scene references from the Hierarchy, never from the Project window (that's the asset).
- **Transform scale vs. module scale:** particle size is scaled by the Transform (Scaling Mode Local); set emission volumes in the Shape module. Keep Transform scales at 1 on parents.
- **New objects appear at the Scene view's pivot**, and reparenting keeps world positions: reset Transforms after creating.
- **Particles:** Prewarm simulates one *Duration*, not one lifetime: Duration ≥ Start Lifetime, else the snow starts as a falling sheet.
- **Pink in the build only:** a shader from an `Editor` or `Tests` folder. Check shader paths before a release.
- **Build profiles override Player settings** (template, version, compression): change them in the profile.
- **Unity's `.unityweb` + decompression fallback** works on GitHub Pages and the university's Apache without `Content-Encoding` rules.
- **Inspector `InvalidOperationException … Next returned false`** after a field type or shader change while selected: an editor glitch, reselect or restart.
- **VS Code red marks while Unity compiles fine:** the language server hasn't reloaded the regenerated `.csproj`; restart it. Unity's Console is the reference, with the error filter on.
- **TMP font assets** (`LiberationSans SDF*.asset`) get re-serialized by TMP and are shared by all simulations; Carlo set `git update-index --skip-worktree` on both. Don't commit them.
- **`docs/` and `.gitignore`:** ignoring doesn't apply to tracked files (`git rm --cached`); `docs/` is tracked on purpose (Pages), so it stays un-ignored.
- **Compile and test without the editor:** copy the Unity-generated `*.csproj` to a scratch folder, make paths absolute, `dotnet build`; the physics and its NUnit tests run in a scratch project linking `Assets/Shared/Physics/*.cs`, `Assets/Precession/Physics/*.cs` and `Assets/Precession/Tests/EditMode/*.cs`.
- **Batch mode on a copy while the editor is open:** `rsync` the project with its `Library/` (without `Temp/`, `Logs/`, `Builds/`, `docs/`) to a scratch folder and run Unity there (`-runTests -testPlatform EditMode`, `-executeMethod …`); pass `-activeBuildProfile "Assets/Settings/Build Profiles/Web - Precession - Release.asset"` if the copied `Library/` remembers a profile path that no longer exists. Caveat: the first run on the copy kills the open editor's IL post-processing runner (its PID is in the copied `Library/`); the editor starts a new one at its next compile.
- **Headless Chrome screenshots of the canvas** need `--use-angle=swiftshader --enable-unsafe-swiftshader` (WebGL 2).
- **"Can't add component because class 'X' doesn't exist!" only in the web build:** *Strip Engine Code* removed an engine class no scene uses. `GameObject.CreatePrimitive(Sphere)` adds a `SphereCollider` (the assembly game removes it at once); `Assets/Shared/link.xml` keeps the class. Add a line there for the next such class.
- **Build without opening the editor** (Melissa): `Unity -batchmode -nographics -projectPath . -executeMethod SimBuild.BuildPrecessionFromCommandLine -logFile build.log` (menu *Precession → Build web version* does the same; until 2026-12-09 `ModuleBuild.BuildFromCommandLine`). Only while the editor is closed (project lock); about 3 min.


## 7 Repository map

```
Assets/Shared/Physics/            Vec3d (assembly SharedPhysics, no Unity)
Assets/Shared/Scripts/            SimulationTime, OrbitCamera, PhysicsToUnity, ArrowBase, VectorArrow(3D), ConeMesh, HelperCone, VectorLabel
Assets/Shared/Editor/             SimBuild (menu <Name> → Build web version, command line), StudioLook (the look, read-only on the stage assets)
Assets/Shared/Plugins/            ModuleBridge.jslib (C# → page, for every simulation)
Assets/Shared/Materials/ …        the studio stage: ModuleFloor, ModuleLabel, ModuleDashedLine; ModuleVolumeProfile.asset;
  Textures/, Meshes/, link.xml    studio HDR, reflection cubemap, dash texture; SmoothCylinder; classes Strip Engine Code must keep
Assets/Precession/                PrecessionScene, LabGyroscope.asset, SimpleTop.asset
Assets/Precession/Physics/        GyroscopeModel (assembly GyroscopePhysics, no Unity)
Assets/Precession/Scripts/        ModuleGyroscopeController, IGyroscopeModelSource, VectorDisplay,
                                  ApparatusParameters/LabGyroscope/SimpleTop, ApparatusRig, ModuleHelpers,
                                  PrecessionDisplay, NutationCones, HangingWeight, PivotHead,
                                  ModuleWebBridge (+ DTOs), PrecessionArc/PrecessionVector (off),
                                  AssemblyMode, AssemblyPanel (assembly game, Melissa Atik)
Assets/Precession/Editor/         PrecessionSceneSetup (menu Precession → …)
Assets/Precession/Materials/      apparatus, vectors, cones
Assets/Precession/Tests/EditMode/ GyroscopeModelTests (NUnit, assembly PrecessionTests.EditMode)
Assets/Settings/                  URP assets, build profile Web - Precession - Release
Assets/WebGLTemplates/            PrecessionModule
Tools/                            package-web-build.sh <Name>, precession-bridge-test.html
docs/, .github/workflows/pages.yml  the frozen original's GitHub Pages build (deployed on sim-v* tags)
```


## 8 Open items

- **Touch orbit and pinch zoom** exist in `engine-simulations`' Shared `OrbitCamera` (2026-11-20). Bring them over: it closes the "no touch rotation" item below, for every simulation.
- **Generic module template:** `PrecessionModule` holds the precession's source names and command allowlist. The second simulation got a copy instead (`InertiaModule`, its own names and allowlist), to keep the live precession contract untouched; one template with a per-simulation allowlist remains possible (a contract change: the modules' `shared/sim-embed/` change with it).
- **Studio look into Shared/Editor** (section 1, *Adding a simulation*, step 2): begun with the second simulation (2026-12-10): `Shared/Editor/StudioLook.cs` holds the look's values (copied from `PrecessionSceneSetup.ApplyLook`) and material helpers; Inertia uses it, the precession's menu still has its own copy. Switching the precession over needs its scene checked in the editor. The apparatus metals were **not** moved to `Shared/Materials` (the editor was open, and moving assets under an open editor is the risky way, section 1): Inertia has its own `InertiaSteel`, `InertiaAluminium`, `InertiaDark` with the same values. Move them together when the precession switches to `StudioLook`.
- `IGyroscopeModelSource` has a single implementation since the original is gone; `VectorDisplay` could take `ModuleGyroscopeController` directly.
- The global scene list (`EditorBuildSettings`) only holds `PrecessionScene`; each profile has its own list anyway.
- **Assembly game on real devices:** dragging parts with a finger on phones and tablets is untested (only `Pointer.current` in the code, and headless Chrome driven by commands). The module page offers no buttons for the prepared camera views (`SetCameraView`); add them if students lose the tray from view.
- **Assembly hint texts exist twice:** `AssemblyMode.Texts` (standalone panel) and the module's `shared/sim-embed/assembly-hints.ts` (embedded). A text change on one side should be checked on the other.

- **Push sign quirk:** positive `pushThetaDot` raises the wheel on `lab` but lowers the disk on `top` (it acts on the model θ). Unify with `ThetaOfL` if a page ever pushes the top in θ; only p6 uses it (lab, positive).
- `PrecessionArc` and `PrecessionVector` are off and unused: delete them or keep them for comparison.
- Optional: a body-fixed marker on the Gangpolkegel to show the rolling; "x-ray" for arrow parts hidden behind the wheel (needs a RenderObjects feature); the soft horizon line of the module floor.
- Build size: ~18 MB up to v1.4.0, 15 MB in the first build after the reorganisation (2026-12-09: data 5.9 MB, wasm 10.2 MB; the original's assets and the leftover uGUI panel are gone). Before, the Unity logo texture (2.7 MB) was in the module data although the splash is off (maybe the hidden *Show Unity Logo* flag): check whether it still is. URP film grain textures and ProBuilder/TMP are project-wide.
- From the module's QA list (sim side): no touch rotation on phones/tablets; the mouse wheel over the sim zooms instead of scrolling the page; p7's light grey trail has weak contrast on the light stage; on p4 at 1000 rpm the disk can hide the short arrows in some phases.
- Unity set `preloadedAssets: []` in *Web - Module - Release* (now *Web - Precession - Release*) (Input System asset no longer preloaded, committed as `5e714b8`); check that mouse input (camera) still works in the next module build.


## 9 Inertia (Versuch 2, the Trägheitsmoment module)

Built with Claude for Carlo on 2026-12-10, by the module's plan (`../interapt-portal/roadmaps/02-inertia.md`, section 6). The page side (embeds, presets, the contract as the page uses it, spoiler rules) is in `../interapt-inertia-module/design_notes.md`, sections 3–5. **Status:** physics tested (25 NUnit tests, also in Unity with the precession's 17), the scene created and the web build made **in batch mode on a copy of this project** while the editor was open (section 6), screenshots of every preset in headless Chrome; **not yet checked by Carlo in the editor** (the working agreement of this repo), not released.

### Physics (`Assets/Inertia/Physics`, assembly `InertiaPhysics`, no engine references, `double`)

- `Mat3d` (3×3, rotations, outer product) and `VecMath` (what `Vec3d` lacks; `Vec3d` itself unchanged).
- `InertiaTensor`: primitives about their centre (sphere, full and hollow cylinder, cuboid), rotate (R I Rᵀ), shift (Steiner in tensor form), Θ about any axis. `PrincipalAxes.Of`: cyclic Jacobi, moments ascending, right-handed axes.
- `RigidBodyModel`: a body from `BodyPart`s (shape, size, mass, centre, orientation, display material); mass, centre of mass, tensor, principal axes, the ellipsoid's display scale (longest semi-axis 1.15 × the body's reach), `ExtentBelow` for the mount. `BodyCatalog`: the ten bodies, generic on purpose (never the lab's dimensions; periods in the lab's 0.7–3 s with `TorsionDefaults`). `Mounting`: yaw about the body's z, then tilt about the world's horizontal y, so a tilt stands the long bodies up.
- `TorsionOscillator`: Θ φ̈ = −D\* φ − 2γΘ φ̇, RK4; Θ may change mid-swing (φ, φ̇ kept). `FixedAxisRotation`: L⃗ = Θ ω⃗ and the bearing torque ω⃗ × L⃗ for p8.
- `FallingMassWheel`: α = (m g r − τ_f)/(Θ + m r²), closed-form steps, the marks of one revolution (`Marks`, with a random phase of the 10 Hz clock and 0.3 mm noise). Θ, a and the tension are never sent to the page.

### Scene, built in code

`Inertia → Create scene` (`Editor/InertiaSceneSetup.cs`, rerunnable, saves over the old scene so its GUID stays) makes only the skeleton: cameras, lights and stage through `StudioLook`, the floor, `Stage/Torsion` (`TorsionView`), `Stage/Wheel` (`WheelView`), `Sim` (`SimulationTime`, `InertiaSim`, `InertiaLook` with every material and the font), `WebBridge` (`InertiaWebBridge`), and an orthographic **overlay camera** on the UI layer, stacked on the main camera, with `OverlayPanels`. Everything else is built at runtime from the physics' parts with procedural meshes (`ProceduralMeshes`: cylinder, tube, sphere, box, torus, cone, disc, ring, quad; winding fixed automatically), so no mesh assets and no colliders (no `link.xml` entries needed). Materials are assets in `Assets/Inertia/Materials` (shaders can't be found at runtime in a web build).

| Decision | Why |
|---|---|
| **Physics → Unity rotations via the matrix**, `LookRotation(image of R's y column, image of R's z column)` (`InertiaUnity.Q`) | The y–z swap of `PhysicsToUnity` applied to a whole rotation; no angle signs to get wrong (section 3's lesson). |
| **The body floats on a pin above the carrier**, lifted by its extent below the centre of mass; without the stand at a fixed height | A tilted body must clear the carrier; without the stand (the ellipsoid pages) it turns in place and stays in the camera's view. |
| **The ellipsoid**: translucent Lit surface plus its three principal sections as uni-blau-4 lines (Θ's colour; forst-grün until 2026-12-10) | The translucent surface alone was hard to read on the light stage (screenshots). |
| **Graph panels and the strip in an overlay camera** | Always in view, never hidden by the apparatus, independent of the orbit; points only. A press on the strip blocks the orbit (`OrbitCamera.BlockOrbit`), a click without dragging picks the nearest mark in its row (10 px). |
| **The camera's view per preset** (`InertiaSim.ApplyCamera`) | The body's reach sets the distance; with a plot the target moves right so the apparatus sits left of the panel. The wheel has its own view. |
| **The stopwatch in the sim** | It runs on simulated time; the page shows it from the state. |

### Bridge and build

`InertiaWebBridge` (on `WebBridge`), the template `WebGLTemplates/InertiaModule` (a copy of `PrecessionModule`: its own source names `inertia-module` / `inertia-sim` and allowlist), build profile *Web - Inertia - Release* (generated from the precession's profile: scene, product name *Moment of Inertia*, template, version 1.0.0), `SimBuild.BuildInertiaFromCommandLine`, `Tools/package-web-build.sh Inertia` → `Builds/InertiaWeb.zip` (16 MB; data 6.5 MB, wasm 10.1 MB). Test page: `Tools/inertia-bridge-test.html` (`?p=<preset>&shot=1` applies a preset as soon as the sim runs, for screenshots). Opened directly, the build shows a tilted cuboid with its ellipsoid (the bridge's test preset).

### Open

- Carlo's check in the editor: run *Inertia → Create scene* in his editor (the scene in the repo was made on the copy), look at every preset (`Tools/inertia-bridge-test.html`), tune the look (the stand is generic, after Bild 2.1; wood and brass colours), then release `inertia-sim-v1.0.0`.
- The headless screenshots warn that the FSR upscaling shader is stripped (`Hidden/Universal Render Pipeline/Edge Adaptive Spatial Upsampling`); whether the precession build does the same in a real browser is worth a look.
- Touch: the strip's picking works with `Pointer`; the camera still has no touch rotation (section 8).

