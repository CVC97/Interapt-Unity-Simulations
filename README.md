# INTERAPT Unity simulations

The Unity simulations of the INTERAPT learning modules, in one Unity project (Unity 6000.6.4f1, URP, C#, Web builds), with one look and shared code. Each simulation has its own scene, build profile and release; the learning module that embeds it pins its release.

| Simulation | Learning module | Folder | Release |
|---|---|---|---|
| Precession: lab gyroscope, simple top, assembly game | [Kreiselpräzession](https://github.com/CVC97/Ilias-Precession-Module) | `Assets/Precession/` | tag `precession-sim-v*`, file `PrecessionWeb.zip` (up to v1.4.0: `module-sim-v*`, `ModuleWeb.zip`) |
| Inertia: Drehgestell with bodies and their ellipsoid, the wheel of Part B | Trägheitsmoment (`../interapt-inertia-module`, not released) | `Assets/Inertia/` | tag `inertia-sim-v*`, file `InertiaWeb.zip` (none released yet) |

Shared code, materials and look are in `Assets/Shared/`. Why it is built this way, conventions, how to add a simulation, pitfalls and open items: [design_notes.md](design_notes.md).

**The original noir gyroscope is frozen.** It stays online at [cvc97.github.io/Ilias-Precession-Module-Simulation](https://cvc97.github.io/Ilias-Precession-Module-Simulation/) (built from `docs/`, tag `sim-v1.1.0`); its source is at that tag. Don't push another `sim-v*` tag. The GitHub repo keeps its old name, because renaming it would move that URL.


## Set up

- Unity Hub → Add → this folder (Unity 6000.6.4f1 with Web Build Support). Open `Assets/Precession/PrecessionScene.unity`.
- Never commit the TMP `LiberationSans SDF.asset` / `LiberationSans SDF - Fallback.asset`; after a fresh clone run `git update-index --skip-worktree` on both.
- Tests: Window → General → Test Runner → EditMode → Run All.


## Release a simulation (example: Precession)

Only needed when something the build uses changed (scripts, scene, assets in `Assets/<Name>` or `Assets/Shared`), not for changes to the module's panel or presets.

```bash
# Unity: raise Version in the build profile (Web - Precession - Release), then menu Precession → Build web version
#   or, with the editor closed:
#   ~/Unity/Hub/Editor/6000.6.4f1/Editor/Unity -batchmode -nographics -projectPath . -executeMethod SimBuild.BuildPrecessionFromCommandLine -logFile build.log
python3 -m http.server 8000                              # optional: localhost:8000/Tools/precession-bridge-test.html
Tools/package-web-build.sh Precession                    # → Builds/PrecessionWeb.zip
cd ../interapt-precession-module/frontend && npm run fetch-sim -- ../../interapt-unity-simulations/Builds/PrecessionWeb.zip && npx ng serve   # try it
cd ../../interapt-unity-simulations
git add -A && git commit -m "…" && git tag precession-sim-v1.5.0 && git push origin master precession-sim-v1.5.0
# GitHub: Releases → new release for the tag, attach Builds/PrecessionWeb.zip (keep the name)
cd ../interapt-precession-module && echo precession-sim-v1.5.0 > sim.version && bash tools/fetch-sim.sh
git commit -am "Simulation precession-sim-v1.5.0" && git push   # the module's deploy fetches it
```


## Rules

- Scene changes go through the simulation's editor menu (*Precession → …*, `Assets/Precession/Editor/PrecessionSceneSetup.cs`; *Inertia → Create scene*, `Assets/Inertia/Editor/InertiaSceneSetup.cs`), not by hand.
- Move or rename assets in the Unity editor, or together with their `.meta` file: scenes find assets by the `.meta`'s GUID.
- A change in `Assets/Shared/` reaches every simulation at its next build: check them all before releasing.
- Bridge changes (commands, state fields, preset keys): also update the template's allowlist (`Assets/WebGLTemplates/PrecessionModule/index.html`, `…/InertiaModule/index.html`), the module's `shared/sim-embed/` and section 4 of its `design_notes.md`.
- Release the inertia simulation like the precession's above, with `Inertia` in place of `Precession` (menu *Inertia → Build web version*, `Tools/package-web-build.sh Inertia`, tag `inertia-sim-v…`, file `InertiaWeb.zip`, then `sim.version` in `../interapt-inertia-module`).
