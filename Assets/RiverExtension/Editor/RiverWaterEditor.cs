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
            EditorGUILayout.LabelField("River Water (SSR, BRP)", EditorStyles.boldLabel);

            bool enableDepth = EditorGUILayout.Toggle("Enable depth texture (SSR)", water.enableDepthTexture);
            bool usePlanar = EditorGUILayout.Toggle("Planar reflection fallback", water.usePlanarReflectionFallback);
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
                "SSR ray-marching needs the main camera depth texture (enabled automatically at runtime). " +
                "The planar reflection is only a fallback for rays that miss the screen (sky).",
                MessageType.Info);
        }
    }
}
