using UnityEngine;

namespace RiverExtension
{
    /// <summary>
    /// Creates default water / bank materials for the BRP shaders.
    /// Used by the editor window and the Assets/Create menu.
    /// </summary>
    public static class RiverMaterialFactory
    {
        public const string WaterShaderName = "RiverExtension/River Water SSR (BRP)";
        public const string BankShaderName = "RiverExtension/River Bank (BRP)";

        public static Material CreateWaterMaterial()
        {
            Shader shader = Shader.Find(WaterShaderName);
            if (shader == null)
            {
                Debug.LogWarning("[River] Water shader '" + WaterShaderName + "' not found. " +
                                 "Make sure the RiverExtension folder is inside Assets.");
                return null;
            }
            var mat = new Material(shader) { name = "RiverWaterMaterial" };
            mat.SetColor("_Color", new Color(0.05f, 0.25f, 0.35f, 1f));
            mat.SetColor("_ShallowColor", new Color(0.30f, 0.60f, 0.65f, 1f));
            mat.SetFloat("_FlowSpeed", 1f);
            mat.SetFloat("_FlowScale", 0.08f);
            mat.SetFloat("_Distortion", 0.35f);
            mat.SetFloat("_FresnelPower", 3f);
            mat.SetFloat("_ReflectionIntensity", 1f);
            mat.SetFloat("_Opacity", 0.92f);
            mat.SetFloat("_DepthFade", 2.5f);
            mat.SetFloat("_SSRSteps", 32f);
            mat.SetFloat("_SSRMaxDistance", 40f);
            return mat;
        }

        public static Material CreateBankMaterial()
        {
            Shader shader = Shader.Find(BankShaderName);
            if (shader == null)
            {
                Debug.LogWarning("[River] Bank shader '" + BankShaderName + "' not found.");
                return null;
            }
            var mat = new Material(shader) { name = "RiverBankMaterial" };
            mat.SetColor("_Color", new Color(0.55f, 0.48f, 0.35f, 1f));
            mat.SetFloat("_Smoothness", 0.2f);
            return mat;
        }

        /// <summary>Assign default materials to a spline if slots are empty.</summary>
        public static void EnsureDefaultMaterials(RiverSpline spline)
        {
            if (spline == null) return;
            if (spline.waterMaterial == null) spline.waterMaterial = CreateWaterMaterial();
            if (spline.bankMaterial == null) spline.bankMaterial = CreateBankMaterial();
            spline.GenerateMesh();
        }
    }
}
