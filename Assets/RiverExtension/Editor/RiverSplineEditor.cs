using RiverExtension;
using UnityEditor;
using UnityEngine;

namespace RiverExtension.Editor
{
    /// <summary>
    /// Scene-view spline editor: drag control points, drag the side handle
    /// to adjust width, click a point to select it. The mesh regenerates live.
    /// </summary>
    [CustomEditor(typeof(RiverSpline))]
    public class RiverSplineEditor : UnityEditor.Editor
    {
        private RiverSpline spline;
        private int selectedIndex = -1;

        private void OnEnable()
        {
            spline = (RiverSpline)target;
        }

        private void OnSceneGUI()
        {
            if (spline == null || spline.controlPoints == null || spline.controlPoints.Count == 0) return;

            DrawSplinePreview();

            for (int i = 0; i < spline.controlPoints.Count; i++)
            {
                var point = spline.controlPoints[i];
                Vector3 worldPos = spline.transform.TransformPoint(point.position);

                Handles.color = i == selectedIndex ? Color.yellow : Color.cyan;
                if (Handles.Button(worldPos, Quaternion.identity, 0.35f, 0.6f, Handles.SphereHandleCap))
                {
                    selectedIndex = i;
                    Repaint();
                }

                if (i != selectedIndex) continue;

                // Move handle.
                EditorGUI.BeginChangeCheck();
                Vector3 newWorld = Handles.PositionHandle(worldPos, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(spline, "Move River Point");
                    var p = spline.controlPoints[i];
                    p.position = spline.transform.InverseTransformPoint(newWorld);
                    spline.controlPoints[i] = p;
                    spline.GenerateMesh();
                }

                // Width handle: slider along the river's side direction.
                spline.SampleSpline(i / (float)Mathf.Max(1, spline.controlPoints.Count - 1),
                    out Vector3 localPos, out Vector3 localTangent, out float width);
                Vector3 sideLocal = Vector3.Cross(Vector3.up, localTangent);
                if (sideLocal.sqrMagnitude < 0.0001f) sideLocal = Vector3.right;
                sideLocal.Normalize();
                Vector3 sideWorld = spline.transform.TransformDirection(sideLocal);
                if (sideWorld.sqrMagnitude < 0.0001f) sideWorld = Vector3.right;
                sideWorld.Normalize();

                Vector3 rightEdge = worldPos + sideWorld * (width * 0.5f);
                Handles.color = Color.green;
                Handles.DrawWireDisc(rightEdge, sideWorld, 0.25f);
                EditorGUI.BeginChangeCheck();
                Vector3 sliderStart = worldPos + sideWorld * (width * 0.5f);
                float handleSize = HandleUtility.GetHandleSize(worldPos) * 0.15f;
                Vector3 newSliderPos = Handles.Slider(sliderStart, sideWorld, handleSize, Handles.SphereHandleCap, 0.1f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(spline, "Change River Width");
                    // Slider is constrained to the side axis: signed distance from
                    // the centre along that axis is the new half width.
                    float newHalfWidth = Vector3.Dot(newSliderPos - worldPos, sideWorld);
                    var p = spline.controlPoints[i];
                    p.width = Mathf.Max(0.2f, newHalfWidth * 2f);
                    spline.controlPoints[i] = p;
                    spline.GenerateMesh();
                }
            }
        }

        private void DrawSplinePreview()
        {
            int samples = 100;
            Vector3 prevWorld = Vector3.zero;
            Vector3 prevLeft = Vector3.zero;
            Vector3 prevRight = Vector3.zero;
            for (int s = 0; s <= samples; s++)
            {
                float t = s / (float)samples;
                spline.SampleSpline(t, out Vector3 localPos, out Vector3 localTangent, out float width);
                Vector3 worldPos = spline.transform.TransformPoint(localPos);
                Vector3 sideLocal = Vector3.Cross(Vector3.up, localTangent);
                if (sideLocal.sqrMagnitude < 0.0001f) sideLocal = Vector3.right;
                sideLocal.Normalize();
                Vector3 sideWorld = spline.transform.TransformDirection(sideLocal);
                Vector3 left = worldPos - sideWorld * (width * 0.5f);
                Vector3 right = worldPos + sideWorld * (width * 0.5f);

                if (s > 0)
                {
                    Handles.color = new Color(0.2f, 0.8f, 1f, 0.9f);
                    Handles.DrawLine(prevWorld, worldPos);
                    Handles.color = new Color(0.2f, 0.8f, 1f, 0.35f);
                    Handles.DrawLine(prevLeft, left);
                    Handles.DrawLine(prevRight, right);
                }
                prevWorld = worldPos;
                prevLeft = left;
                prevRight = right;
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("River Spline", EditorStyles.boldLabel);

            int count = spline.controlPoints != null ? spline.controlPoints.Count : 0;
            EditorGUILayout.LabelField("Control points", count.ToString());

            // Point list.
            if (spline.controlPoints != null)
            {
                for (int i = 0; i < spline.controlPoints.Count; i++)
                {
                    EditorGUILayout.BeginHorizontal();
                    bool isSelected = i == selectedIndex;
                    if (GUILayout.Toggle(isSelected, "Point " + i, EditorStyles.miniButtonLeft))
                    {
                        selectedIndex = i;
                        Repaint();
                    }
                    var p = spline.controlPoints[i];
                    Vector3 newPos = EditorGUILayout.Vector3Field(GUIContent.none, p.position);
                    float newWidth = EditorGUILayout.FloatField(GUIContent.none, p.width);
                    if (newPos != p.position || newWidth != p.width)
                    {
                        Undo.RecordObject(spline, "Edit River Point");
                        p.position = newPos;
                        p.width = Mathf.Max(0.1f, newWidth);
                        spline.controlPoints[i] = p;
                        spline.GenerateMesh();
                    }
                    if (GUILayout.Button("X", GUILayout.Width(24f)))
                    {
                        Undo.RecordObject(spline, "Remove River Point");
                        spline.RemovePoint(i);
                        selectedIndex = -1;
                        break;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Point"))
            {
                Undo.RecordObject(spline, "Add River Point");
                Vector3 last = spline.controlPoints.Count > 0 ? spline.controlPoints[spline.controlPoints.Count - 1].position : Vector3.zero;
                float w = spline.controlPoints.Count > 0 ? spline.controlPoints[spline.controlPoints.Count - 1].width : 4f;
                spline.AddPoint(last + new Vector3(0f, 0f, 5f), w);
                selectedIndex = spline.controlPoints.Count - 1;
            }
            if (GUILayout.Button("Reverse"))
            {
                Undo.RecordObject(spline, "Reverse River");
                spline.ReversePoints();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mesh", EditorStyles.boldLabel);
            bool smooth = EditorGUILayout.Toggle("Smooth spline (Catmull-Rom)", spline.smoothSpline);
            int seg = EditorGUILayout.IntSlider("Segments / segment", spline.segmentsPerSegment, 1, 32);
            int across = EditorGUILayout.IntSlider("Cross-section resolution", spline.crossSectionResolution, 1, 24);
            int bankSeg = EditorGUILayout.IntSlider("Bank segments", spline.bankSegments, 1, 8);
            float bankW = EditorGUILayout.Slider("Bank width", spline.bankWidth, 0.5f, 10f);
            float bankH = EditorGUILayout.Slider("Bank height", spline.bankHeight, 0f, 5f);
            if (smooth != spline.smoothSpline || seg != spline.segmentsPerSegment || across != spline.crossSectionResolution
                || bankSeg != spline.bankSegments || bankW != spline.bankWidth || bankH != spline.bankHeight)
            {
                Undo.RecordObject(spline, "Change River Mesh Settings");
                spline.smoothSpline = smooth;
                spline.segmentsPerSegment = seg;
                spline.crossSectionResolution = across;
                spline.bankSegments = bankSeg;
                spline.bankWidth = bankW;
                spline.bankHeight = bankH;
                spline.GenerateMesh();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Water", EditorStyles.boldLabel);
            Material newWater = (Material)EditorGUILayout.ObjectField("Water material", spline.waterMaterial, typeof(Material), false);
            Material newBank = (Material)EditorGUILayout.ObjectField("Bank material", spline.bankMaterial, typeof(Material), false);
            float flow = EditorGUILayout.Slider("Flow speed", spline.flowSpeed, -5f, 5f);
            bool auto = EditorGUILayout.Toggle("Auto-generate", spline.autoGenerate);
            if (newWater != spline.waterMaterial || newBank != spline.bankMaterial || flow != spline.flowSpeed || auto != spline.autoGenerate)
            {
                Undo.RecordObject(spline, "Change River Water Settings");
                spline.waterMaterial = newWater;
                spline.bankMaterial = newBank;
                spline.flowSpeed = flow;
                spline.autoGenerate = auto;
                spline.GenerateMesh();
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate Mesh"))
            {
                spline.GenerateMesh();
            }
            if (GUILayout.Button("Create Default Materials"))
            {
                Undo.RecordObject(spline, "Create River Materials");
                RiverMaterialFactory.EnsureDefaultMaterials(spline);
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Add RiverWater Component"))
            {
                Undo.RecordObject(spline.gameObject, "Add RiverWater");
                if (spline.GetComponent<RiverWater>() == null) spline.gameObject.AddComponent<RiverWater>();
            }

            EditorGUILayout.HelpBox(
                "Scene view: click a point to select it, drag to move it, drag the green side handle to change width. " +
                "The water shader is lightweight (planar reflection + sky, no ray-marching) — see Window > River Creator.",
                MessageType.Info);
        }
    }
}
