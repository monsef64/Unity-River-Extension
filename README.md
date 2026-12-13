# Unity River Extension

A Unity extension that lets designers draw and generate realistic rivers directly in the editor, with spline‑based mesh creation, customizable width, and water‑flow shaders.

**Built-in Render Pipeline (BRP) only** — no URP/HDRP. Tested conceptually against Unity 2022.3 LTS (BRP).

## Features

- **Adjustable splines** — Catmull-Rom (smooth) or linear control points, edited in the Scene view with move + width handles, or numerically in the inspector.
- **Procedural river mesh** — flat water ribbon + two bank ribbons generated from the spline. Per-point width, configurable segments, cross-section resolution, bank width/height.
- **Lightweight water shader (BRP)** — no `GrabPass`, no ray-marching: procedural flow normals (no textures), Fresnel, planar reflections (mirrored camera rendered by `RiverWater`) with a sky-gradient fallback, sun specular, single-sample shore depth fade and foam. One depth sample and a handful of noise lookups per pixel.
- **Planar reflections** — `RiverWater` renders a mirrored camera into a small RenderTexture each frame and feeds it to the shader; disable it to fall back to the sky gradient.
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

Append `#main` (or a release tag such as `#v1.1.0`) to pin a revision.

To run the package's tests, also add to `manifest.json`:

```json
"testables": ["com.monsef64.river-extension"]
```

### Option B — manual copy

1. Copy the `Assets/RiverExtension` folder into your Unity project's `Assets` folder.
2. Open `Window > River Creator` and click **Create New River**.

### Requirements (both options)

- Unity **2022.3+** (tested on Unity 6).
- **Built-in Render Pipeline only** (Edit > Project Settings — no URP/HDRP packages). The shader uses Unity's built-in depth texture and editor-time camera rendering, which are BRP features.

No extra packages or textures are required — the water shader generates its normals procedurally.

## Quick start

1. **Create** — `Window > River Creator` → **Create New River** (creates a `River` GameObject with `RiverSpline` + `RiverWater`, default S-curve, default materials).
2. **Shape** — select the river, drag control points in the Scene view. Drag the **green side handle** to change that point's width. Add/remove points in the inspector or the River Creator window. Try presets: Straight, S-Curve, U-Bend, Meander.
3. **Tune** — adjust segments, bank width/height, flow speed in the inspector. Mesh regenerates live (`Auto-generate`).
4. **Water look** — select the generated `RiverWaterMaterial` and tweak the shader properties (below). The material is assigned to the `WaterMesh` child automatically.
5. **Play** — press Play. `RiverWater` enables the main camera's depth texture (shore fade) and renders the planar reflection.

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

## Water shader (`RiverExtension/River Water (BRP)`)

A deliberately lightweight BRP water shader — no `GrabPass`, no screen copies, no ray-marching:

- **Normals** — two scrolling procedural-noise layers (flow along the river's UV.y, which is in metres); six single-octave noise lookups build the height field and its gradient per pixel.
- **Reflections** — the planar reflection texture rendered by `RiverWater` (mirrored camera → RenderTexture, sampled through `_ReflectionMatrix`), blended toward a sky gradient at screen edges and wherever no planar reflection is available (`_UsePlanarReflection`).
- **Water body** — deep/shallow tint by scene depth (one `_CameraDepthTexture` sample), blended over the scene with plain alpha transparency (you see the riverbed without any screen copy).
- **Extras** — Fresnel blend, sun specular, shore foam from the same depth sample.

Key properties:

| Property | Meaning |
|---|---|
| Deep / Shallow Color | Water tint by depth |
| Flow Speed / Flow Scale | Scroll speed (m/s) and noise scale |
| Normal Distortion / Detail Scale | Ripple strength / detail |
| Fresnel Power / Reflection Intensity | Grazing-angle reflection blend |
| Opacity / Depth Fade | Alpha and shore fade distance |
| Foam Amount / Threshold | Shore foam |
| Sky Zenith / Horizon Color | Fallback reflection sky |
| Sun Direction / Color / Intensity | Specular sun glint |
| Reflection Tint | Tint applied to the planar reflection |

> **Note:** planar reflections show the scene mirrored across the water plane (approximate on sloped rivers — see limitations). The shore fade needs the camera depth texture — `RiverWater` enables it at runtime.

## Bank shader (`RiverExtension/River Bank (BRP)`)

Standard surface shader for the generated bank ribbons. Assign any sand/grass texture; UV.x goes across the bank, UV.y is metres along the river, so set tiling to taste.

## Project structure

```
Assets/RiverExtension/
  Runtime/
    RiverSpline.cs            — spline component, mesh ownership, editing API
    RiverMeshGenerator.cs     — pure Catmull-Rom ribbon builder (testable)
    RiverWater.cs             — depth texture + planar reflection renderer
    RiverMaterialFactory.cs   — default material creation
  Editor/
    RiverSplineEditor.cs      — Scene handles + inspector
    RiverEditorWindow.cs      — Window > River Creator
    RiverWaterEditor.cs       — RiverWater inspector
    RiverMaterialMenu.cs      — Assets/Create/River menus
  Shaders/
    RiverWater.shader         — lightweight BRP water (planar reflection + sky)
    RiverBank.shader          — BRP bank surface shader
  Tests/Editor/
    RiverMeshGeneratorTests.cs
```

## Limitations

- **BRP only.** The shader relies on `_CameraDepthTexture` and `Camera.Render()` for planar reflections, which don't exist in URP/HDRP in this form.
- Planar reflections assume one flat water plane height (`RiverWater.waterLevelOffset`); on sloped rivers the reflection is approximate.
- Rivers are ribbons — they don't carve terrain automatically. Place the river so banks overlap your terrain, or use a terrain shader / heightmap to depress the riverbed.
- The planar reflection renders the scene once more per frame at `reflectionResolution` (default 512²) — lower it on weak hardware, or disable it to use the sky gradient only.

## License

MIT — see [LICENSE](LICENSE).
