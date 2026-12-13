# River Extension

Spline-based river tool for Unity with a lightweight Built-in Render Pipeline (BRP) water shader (planar reflections, procedural flow, shore fade).

**BRP only** — no URP/HDRP. Unity 2022.3+ (tested on Unity 6).

## Install (Unity Package Manager)

`Window > Package Manager` → **+** → **Add package from git URL…**:

```
https://github.com/monsef64/Unity-River-Extension.git?path=/Assets/RiverExtension
```

Or add it to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.monsef64.river-extension": "https://github.com/monsef64/Unity-River-Extension.git?path=/Assets/RiverExtension"
  }
}
```

Append `#main` (or a tag) to pin a revision.

To run the package's tests, also add to `manifest.json`:

```json
"testables": ["com.monsef64.river-extension"]
```

## Use

1. Open `Window > River Creator` → **Create New River**.
2. Drag the control points in the Scene view; drag the **green side handle** to change width.
3. Press Play — planar reflections and water flow are active.

## Full documentation

See the [repository README](https://github.com/monsef64/Unity-River-Extension#readme) for shader properties, scripting API, project structure, and limitations.

## License

MIT — see [LICENSE.md](LICENSE.md).
