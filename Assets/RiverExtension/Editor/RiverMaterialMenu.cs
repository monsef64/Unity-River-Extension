using RiverExtension;
using UnityEditor;
using UnityEngine;

namespace RiverExtension.Editor
{
    /// <summary>Assets/Create/River menu items for default materials.</summary>
    public static class RiverMaterialMenu
    {
        [MenuItem("Assets/Create/River/River Water Material")]
        public static void CreateWaterMaterialAsset()
        {
            Material mat = RiverMaterialFactory.CreateWaterMaterial();
            if (mat == null) return;
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/RiverWaterMaterial.mat");
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.Refresh();
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = mat;
        }

        [MenuItem("Assets/Create/River/River Bank Material")]
        public static void CreateBankMaterialAsset()
        {
            Material mat = RiverMaterialFactory.CreateBankMaterial();
            if (mat == null) return;
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/RiverBankMaterial.mat");
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.Refresh();
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = mat;
        }
    }
}
