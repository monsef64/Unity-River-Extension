using RiverExtension;
using UnityEditor;
using UnityEngine;

namespace RiverExtension.Editor
{
    /// <summary>Window/River Creator — create rivers, apply presets, tweak settings.</summary>
    public class RiverEditorWindow : EditorWindow
    {
        private RiverSpline selectedRiver;
        private Vector2 scroll;

        [MenuItem("Window/River Creator")]
        public static void Open()
        {
            var window = GetWindow<RiverEditorWindow>("River Creator");
            window.minSize = new Vector2(320f, 420f);
            window.Show();
        }

        private void OnSelectionChange()
        {
            selectedRiver = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<RiverSpline>()
                : null;
            Repaint();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("River Creator (BRP only)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "1. Click Create New River (or select an existing river).\n" +
                "2. Drag control points in the Scene view; drag the green handle to change width.\n" +
                "3. Assign the water material (Create Default Materials) — it uses true SSR via GrabPass + depth texture.",
                MessageType.Info);

            if (GUILayout.Button("Create New River", GUILayout.Height(32f)))
            {
                CreateRiver(RiverSpline.DefaultSCurvePoints());
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Presets (apply to selected river, or create new)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Straight")) ApplyOrCreate(RiverSpline.StraightPoints());
            if (GUILayout.Button("S-Curve")) ApplyOrCreate(RiverSpline.DefaultSCurvePoints());
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("U-Bend")) ApplyOrCreate(RiverSpline.UBendPoints());
            if (GUILayout.Button("Meander")) ApplyOrCreate(RiverSpline.MeanderPoints());
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            if (selectedRiver == null)
            {
                EditorGUILayout.HelpBox("No river selected. Select a RiverSpline object in the Hierarchy.", MessageType.Warning);
                EditorGUILayout.EndScrollView();
                return;
            }

            EditorGUILayout.LabelField("Selected River: " + selectedRiver.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Points", selectedRiver.controlPoints != null ? selectedRiver.controlPoints.Count.ToString() : "0");
            EditorGUILayout.LabelField("Length (m)", selectedRiver.TotalLength.ToString("F1"));

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Point"))
            {
                Undo.RecordObject(selectedRiver, "Add River Point");
                var pts = selectedRiver.controlPoints;
                Vector3 last = pts.Count > 0 ? pts[pts.Count - 1].position : Vector3.zero;
                float w = pts.Count > 0 ? pts[pts.Count - 1].width : 4f;
                selectedRiver.AddPoint(last + new Vector3(0f, 0f, 5f), w);
            }
            if (GUILayout.Button("Remove Last"))
            {
                Undo.RecordObject(selectedRiver, "Remove River Point");
                selectedRiver.RemovePoint(selectedRiver.controlPoints.Count - 1);
            }
            if (GUILayout.Button("Reverse"))
            {
                Undo.RecordObject(selectedRiver, "Reverse River");
                selectedRiver.ReversePoints();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mesh Settings", EditorStyles.boldLabel);
            bool smooth = EditorGUILayout.Toggle("Smooth spline", selectedRiver.smoothSpline);
            int seg = EditorGUILayout.IntSlider("Segments / segment", selectedRiver.segmentsPerSegment, 1, 32);
            int across = EditorGUILayout.IntSlider("Cross-section resolution", selectedRiver.crossSectionResolution, 1, 24);
            float bankW = EditorGUILayout.Slider("Bank width", selectedRiver.bankWidth, 0.5f, 10f);
            float bankH = EditorGUILayout.Slider("Bank height", selectedRiver.bankHeight, 0f, 5f);
            float flow = EditorGUILayout.Slider("Flow speed", selectedRiver.flowSpeed, -5f, 5f);
            if (smooth != selectedRiver.smoothSpline || seg != selectedRiver.segmentsPerSegment
                || across != selectedRiver.crossSectionResolution || bankW != selectedRiver.bankWidth
                || bankH != selectedRiver.bankHeight || flow != selectedRiver.flowSpeed)
            {
                Undo.RecordObject(selectedRiver, "Change River Settings");
                selectedRiver.smoothSpline = smooth;
                selectedRiver.segmentsPerSegment = seg;
                selectedRiver.crossSectionResolution = across;
                selectedRiver.bankWidth = bankW;
                selectedRiver.bankHeight = bankH;
                selectedRiver.flowSpeed = flow;
                selectedRiver.GenerateMesh();
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate Mesh")) selectedRiver.GenerateMesh();
            if (GUILayout.Button("Create Default Materials"))
            {
                Undo.RecordObject(selectedRiver, "Create River Materials");
                RiverMaterialFactory.EnsureDefaultMaterials(selectedRiver);
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Ensure RiverWater (SSR) Component"))
            {
                Undo.RecordObject(selectedRiver.gameObject, "Add RiverWater");
                if (selectedRiver.GetComponent<RiverWater>() == null)
                    selectedRiver.gameObject.AddComponent<RiverWater>();
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "SSR notes (BRP): the water shader ray-marches against the camera depth texture and samples the " +
                "GrabPass scene colour. Make sure the Main Camera has Depth Texture enabled (RiverWater does this " +
                "at runtime) and that reflective objects are opaque and rendered before the water.",
                MessageType.Info);

            EditorGUILayout.EndScrollView();
        }

        private void ApplyOrCreate(System.Collections.Generic.List<RiverControlPoint> points)
        {
            if (selectedRiver != null)
            {
                Undo.RecordObject(selectedRiver, "Apply River Preset");
                selectedRiver.SetPoints(points);
            }
            else
            {
                CreateRiver(points);
            }
        }

        private void CreateRiver(System.Collections.Generic.List<RiverControlPoint> points)
        {
            var go = new GameObject("River");
            Undo.RegisterCreatedObjectUndo(go, "Create River");
            var spline = go.AddComponent<RiverSpline>();
            spline.SetPoints(points);
            RiverMaterialFactory.EnsureDefaultMaterials(spline);
            go.AddComponent<RiverWater>();
            Selection.activeGameObject = go;
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.FrameSelected();
        }
    }
}
