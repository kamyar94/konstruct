using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace XRE.GroupProject.EditorTools
{
    // Builds the Inter Medium, SemiBold and Bold font assets and the holder the text loads them from
    public static class InterWeights
    {
        const string Folder = "Assets/GroupProject/Fonts";
        public const string MediumPath = Folder + "/Inter Medium SDF.asset";
        public const string SemiBoldPath = Folder + "/Inter SemiBold SDF.asset";
        public const string BoldPath = Folder + "/Inter Bold SDF.asset";
        public const string HolderPath = "Assets/GroupProject/Resources/UI/Inter Weights.asset";

        [MenuItem("XRE/Make Inter Weights")]
        public static void Make()
        {
            var medium = FontAsset(Folder + "/Inter-Medium.ttf", MediumPath, "Inter Medium SDF");
            var semiBold = FontAsset(Folder + "/Inter-SemiBold.ttf", SemiBoldPath, "Inter SemiBold SDF");
            var bold = FontAsset(Folder + "/Inter-Bold.ttf", BoldPath, "Inter Bold SDF");
            var holder = AssetDatabase.LoadAssetAtPath<UiFontWeights>(HolderPath);
            if (holder == null)
            {
                holder = ScriptableObject.CreateInstance<UiFontWeights>();
                AssetDatabase.CreateAsset(holder, HolderPath);
            }
            holder.Medium = medium;
            holder.SemiBold = semiBold;
            holder.Bold = bold;
            EditorUtility.SetDirty(holder);
            foreach (var a in new UnityEngine.Object[] { medium, semiBold, bold, holder }) AssetDatabase.SaveAssetIfDirty(a);
            Debug.Log("[XRE] Inter weights: " + MediumPath + ", " + SemiBoldPath + ", " + BoldPath + ", " + HolderPath);
        }

        // For a batch run
        public static void MakeAndQuit()
        {
            int code = 0;
            try { Make(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        static TMP_FontAsset FontAsset(string ttfPath, string path, string name)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (ttf == null) throw new FileNotFoundException("Font file not found", ttfPath);
            var fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (fa == null) throw new InvalidOperationException("No font asset made from " + ttfPath);
            fa.name = name;
            AssetDatabase.CreateAsset(fa, path);
            if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
            {
                fa.atlasTextures[0].name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            }
            if (fa.material != null)
            {
                fa.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback != null && fallback != fa) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            EditorUtility.SetDirty(fa);
            return fa;
        }
    }
}
