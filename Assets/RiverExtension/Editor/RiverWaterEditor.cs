using RiverExtension;
using UnityEditor;
using UnityEngine;

namespace RiverExtension.Editor
{
    /// <summary>Inspector for <see cref="RiverWater"/>.</summary>
    [CustomEditor(typeof(RiverWater))]
    public class RiverWaterEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var water = (RiverWater)target;
            EditorGUILayout.LabelField("River Water (BRP)", EditorStyles.boldLabel);

            bool enableDepth = EditorGUILayout.Toggle("Enable depth texture (shore fade)", water.enableDepthTexture);
            bool usePlanar = EditorGUILayout.Toggle("Planar reflection", water.usePlanarReflectionFallback);
            int res = EditorGUILayout.IntSlider("Reflection resolution", water.reflectionResolution, 128, 1024);
            float offset = EditorGUILayout.Slider("Water level offset", water.waterLevelOffset, -2f, 2f);

            if (enableDepth != water.enableDepthTexture || usePlanar != water.usePlanarReflectionFallback
                || res != water.reflectionResolution || offset != water.waterLevelOffset)
            {
                Undo.RecordObject(water, "Change RiverWater Settings");
                water.enableDepthTexture = enableDepth;
                water.usePlanarReflectionFallback = usePlanar;
                water.reflectionResolution = res;
                water.waterLevelOffset = offset;
            }

            EditorGUILayout.HelpBox(
                "The depth texture powers the shore fade (enabled automatically at runtime). The planar " +
                "reflection is the water's main reflection source; the sky gradient is used when it is off.",
                MessageType.Info);
        }
    }
}
