# Unity River Extension

A Unity extension that lets designers draw and generate realistic rivers directly in the editor, with spline‑based mesh creation, customizable width, and water‑flow shaders.

**Built-in Render Pipeline (BRP) only** — no URP/HDRP. Tested conceptually against Unity 2022.3 LTS (BRP).

## Features

- **Adjustable splines** — Catmull-Rom (smooth) or linear control points, edited in the Scene view with move + width handles, or numerically in the inspector.
- **Procedural river mesh** — flat water ribbon + two bank ribbons generated from the spline. Per-point width, configurable segments, cross-section resolution, bank width/height.
- **SSR water shader (BRP)** — true screen-space reflections: the reflected ray is ray-marched in view space against the camera depth texture and the scene colour buffer (GrabPass) is sampled at the hit point. Includes refraction, Fresnel, procedural flow normals (no texture dependency), sun specular, shore depth fade and foam.
- **Planar reflection fallback** — optional mirrored-camera reflection (via `RiverWater`) for rays that miss the screen (sky), plus a sky-gradient fallback.
- **Editor tools** — `Window > River Creator`, custom `RiverSpline` inspector + Scene handles, `RiverWater` inspector, `Assets/Create/River` material menus.
- **Tests** — NUnit editor tests for the mesh generator (`Window > General > Test Runner`).

## Installation

### Option A — Unity Package Manager (recommended)

`Window > Package Manager` → **+** → **Add package from git URL…** and paste:

```
https://github.com/monsef64/Unity-River-Extension.git?path=/Assets/RiverExtension
```

Or add it directly to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.monsef64.river-extension": "https://github.com/monsef64/Unity-River-Extension.git?path=/Assets/RiverExtension"
  }
}
```

Append `#main` (or a release tag such as `#v1.0.0`) to pin a revision.

To run the package's tests, also add to `manifest.json`:

```json
"testables": ["com.monsef64.river-extension"]
```

### Option B — manual copy

1. Copy the `Assets/RiverExtension` folder into your Unity project's `Assets` folder.
2. Open `Window > River Creator` and click **Create New River**.

### Requirements (both options)

- Unity **2022.3+** (tested on Unity 6).
- **Built-in Render Pipeline only** (Edit > Project Settings — no URP/HDRP packages). The shader uses `GrabPass` and the camera depth texture, which are BRP features.

No extra packages or textures are required — the water shader generates its normals procedurally.

## Quick start

1. **Create** — `Window > River Creator` → **Create New River** (creates a `River` GameObject with `RiverSpline` + `RiverWater`, default S-curve, default materials).
2. **Shape** — select the river, drag control points in the Scene view. Drag the **green side handle** to change that point's width. Add/remove points in the inspector or the River Creator window. Try presets: Straight, S-Curve, U-Bend, Meander.
3. **Tune** — adjust segments, bank width/height, flow speed in the inspector. Mesh regenerates live (`Auto-generate`).
4. **Water look** — select the generated `RiverWaterMaterial` and tweak the shader properties (below). The material is assigned to the `WaterMesh` child automatically.
5. **Play** — press Play. `RiverWater` enables the main camera's depth texture and renders the planar reflection fallback.

### Creating a river from scratch (scripting)

```csharp
var go = new GameObject("MyRiver");
var spline = go.AddComponent<RiverSpline>();
spline.SetPoints(new List<RiverControlPoint> {
    new RiverControlPoint(new Vector3(0, 0, -10), 4f),
    new RiverControlPoint(new Vector3(3, 0, 0), 5f),
    new RiverControlPoint(new Vector3(0, 0, 10), 4f),
});
RiverMaterialFactory.EnsureDefaultMaterials(spline);
go.AddComponent<RiverWater>();
```

Runtime API: `RiverSpline.SampleSpline(t, out pos, out tangent, out width)`, `AddPoint / InsertPoint / RemovePoint / ReversePoints`, `GenerateMesh()`, `TotalLength`.

## Water shader (`RiverExtension/River Water SSR (BRP)`)

How SSR works in BRP:

- A `GrabPass` captures the opaque scene colour into `_GrabTexture` before the water draws.
- The fragment shader perturbs the water normal with two scrolling procedural-noise layers (flow along the river's UV.y, which is in metres).
- The reflected ray is marched in view space (`_SSRSteps`, `_SSRMaxDistance`) against `_CameraDepthTexture`. On a hit (with binary-search refinement) `_GrabTexture` is sampled at the hit UV → crisp reflections of opaque objects and skybox.
- On a miss, the planar reflection texture (`_ReflectionTex`, set by `RiverWater`) is sampled via `_ReflectionMatrix`; if unavailable, a sky gradient + sun specular is used.
- Refraction samples `_GrabTexture` with a distorted UV; shore fade/foam compare scene depth vs. water depth.

Key properties:

| Property | Meaning |
|---|---|
| Deep / Shallow Color | Water tint by depth |
| Flow Speed / Flow Scale | Scroll speed (m/s) and noise scale |
| Normal Distortion / Detail Scale | Ripple strength / detail |
| Fresnel Power / Reflection Intensity | Grazing-angle reflection blend |
| Refraction Strength | Underwater distortion |
| Opacity / Depth Fade | Alpha and shore fade distance |
| Foam Amount / Threshold | Shore foam |
| SSR Steps / Max Distance / Thickness | Ray-march quality/range/tolerance |
| Sun Direction / Color / Intensity | Specular sun glint |

> **Note:** SSR only reflects opaque objects rendered before the water (the default for opaque geometry). Transparent objects drawn after water won't appear in reflections. The camera needs the depth texture — `RiverWater` enables it at runtime; in the editor, enable **Depth Texture** on the Scene/Game camera if you want SSR in the Scene view.

## Bank shader (`RiverExtension/River Bank (BRP)`)

Standard surface shader for the generated bank ribbons. Assign any sand/grass texture; UV.x goes across the bank, UV.y is metres along the river, so set tiling to taste.

## Project structure

```
Assets/RiverExtension/
  Runtime/
    RiverSpline.cs            — spline component, mesh ownership, editing API
    RiverMeshGenerator.cs     — pure Catmull-Rom ribbon builder (testable)
    RiverWater.cs             — depth texture + planar reflection fallback
    RiverMaterialFactory.cs   — default material creation
  Editor/
    RiverSplineEditor.cs      — Scene handles + inspector
    RiverEditorWindow.cs      — Window > River Creator
    RiverWaterEditor.cs       — RiverWater inspector
    RiverMaterialMenu.cs      — Assets/Create/River menus
  Shaders/
    RiverWaterSSR.shader      — BRP SSR water (GrabPass + depth ray-march)
    RiverBank.shader          — BRP bank surface shader
  Tests/Editor/
    RiverMeshGeneratorTests.cs
```

## Limitations

- **BRP only.** The shader uses `GrabPass` and `_CameraDepthTexture`, which don't exist in URP/HDRP in this form.
- One water plane height for the planar fallback (`RiverWater.waterLevelOffset`); sloped rivers still get correct SSR, the planar fallback is approximate on slopes.
- Rivers are ribbons — they don't carve terrain automatically. Place the river so banks overlap your terrain, or use a terrain shader / heightmap to depress the riverbed.
- GrabPass copies the screen once per water pass; keep the number of distinct water materials low for performance.

## License

MIT — see [LICENSE](LICENSE).
