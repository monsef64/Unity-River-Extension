# Changelog

All notable changes to this package are documented in this file.

## [1.1.0] - 2026-12-13

### Changed

- **Replaced the ray-marched SSR water shader with a lightweight one** (`RiverExtension/River Water (BRP)`, file `Shaders/RiverWater.shader`, same asset GUID so existing materials keep working):
  - Removed: `GrabPass` screen copy, view-space ray-march loop, screen-space refraction, SSR tuning properties.
  - Reflections now come from the planar reflection rendered by `RiverWater` (mirrored camera), with a sky-gradient fallback.
  - Per pixel cost: one depth sample (shore fade), six single-octave noise lookups (flow normals), one reflection sample.
  - `RiverWater` now sets `_UsePlanarReflection` on the material while its reflection is active.
- Editor labels/help texts updated (no more SSR wording).

## [1.0.1] - 2026-12-13

### Fixed

- Missing `.meta` files caused **every asset to be ignored** when installed from a Git URL: git-URL packages live in the immutable `Library/PackageCache`, where Unity cannot generate meta files, so all files without a committed `.meta` are skipped. All package assets (folders, scripts, asmdefs, shaders, package.json, markdown docs) now ship with committed meta files.

## [1.0.0] - 2026-12-13

### Added

- Spline-based river tool (`RiverSpline`): adjustable Catmull-Rom control points with per-point width, Scene-view move/width handles, and a River Creator editor window with presets (Straight, S-Curve, U-Bend, Meander).
- Procedural river meshes: flat water ribbon (UV.y in metres along the river for constant flow speed) plus two smoothstep bank ribbons.
- BRP-only SSR water shader (`RiverExtension/River Water SSR (BRP)`): screen-space reflections via view-space ray-marching against the camera depth texture, GrabPass scene colour sampling, refraction, Fresnel, procedural scrolling flow normals, sun specular, shore depth fade and foam.
- Planar reflection fallback (`RiverWater`): mirrored-camera reflection rendered to a RenderTexture, used where the SSR ray misses the screen; also enables the camera depth texture at runtime.
- Bank surface shader, default material factory, `Assets/Create/River` material menus.
- NUnit editor tests for the mesh generator.
- Unity Package Manager installation via Git URL (`?path=/Assets/RiverExtension`).

### Fixed

- Unity 6 test compile errors (`Mesh.indexCount` does not exist; `Assert.AreEqual(Vector3, Vector3, float)` has no NUnit overload).
- `Mesh.SetIndices(int[], MeshTopology, bool)` overload does not exist — meshes now use `Mesh.triangles`.
- SSR shader used non-existent matrix names (`unity_WorldToView`, `unity_ProjectionMatrix`) — now `UNITY_MATRIX_V` / `UNITY_MATRIX_P`; depth texture declared via `UNITY_DECLARE_DEPTH_TEXTURE`.
- `Handles.Slider` called with the wrong signature; `Handles.SphereHandleCap` used instead of the non-existent `SphereCapFunction`.
- Mesh generation deferred out of `OnValidate`; meshes rebuilt on play-mode entry (they are not serialized).
- Planar reflection rendered from `LateUpdate` (`OnWillRenderObject` never fires on the root object); `DestroyImmediate` used for edit-mode cleanup.
