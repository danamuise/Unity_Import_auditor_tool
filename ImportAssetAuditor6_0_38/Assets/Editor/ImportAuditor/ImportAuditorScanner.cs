

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ImportAuditor
{
    public static class ImportAuditorScanner
    {
        // Type helpers
        public static string TypeFilterFor(AssetCriteria.FileTypeOptions t)
        {
            switch (t)
            {
                case AssetCriteria.FileTypeOptions.PNG: return "t:Texture2D";
                case AssetCriteria.FileTypeOptions.FBX: return "t:GameObject";
                case AssetCriteria.FileTypeOptions.MAT: return "t:Material";
                case AssetCriteria.FileTypeOptions.WAV: return "t:AudioClip";
                case AssetCriteria.FileTypeOptions.PREFAB: return "t:Prefab";
                case AssetCriteria.FileTypeOptions.CS: return "t:MonoScript";
                case AssetCriteria.FileTypeOptions.ANIM: return "t:AnimationClip";
                default: return string.Empty;
            }
        }

        public static string ExtFor(AssetCriteria.FileTypeOptions t)
        {
            switch (t)
            {
                case AssetCriteria.FileTypeOptions.PNG: return "png";
                case AssetCriteria.FileTypeOptions.FBX: return "fbx";
                case AssetCriteria.FileTypeOptions.MAT: return "mat";
                case AssetCriteria.FileTypeOptions.WAV: return "wav";
                case AssetCriteria.FileTypeOptions.PREFAB: return "prefab";
                case AssetCriteria.FileTypeOptions.CS: return "cs";
                case AssetCriteria.FileTypeOptions.ANIM: return "anim";
                default: return string.Empty;
            }
        }

        public static bool AssetPathMatchesType(string path, AssetCriteria.FileTypeOptions wantType)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                return false;

            var type = AssetDatabase.GetMainAssetTypeAtPath(path);
            if (type == null) return false;

            switch (wantType)
            {
                case AssetCriteria.FileTypeOptions.PNG:
                    return typeof(Texture2D).IsAssignableFrom(type);

                case AssetCriteria.FileTypeOptions.FBX:
                    return typeof(GameObject).IsAssignableFrom(type) &&
                           path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

                case AssetCriteria.FileTypeOptions.MAT:
                    return typeof(Material).IsAssignableFrom(type);

                case AssetCriteria.FileTypeOptions.WAV:
                    return typeof(AudioClip).IsAssignableFrom(type) &&
                           path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);

                case AssetCriteria.FileTypeOptions.PREFAB:
                    return typeof(GameObject).IsAssignableFrom(type) &&
                           path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);

                case AssetCriteria.FileTypeOptions.CS:
                    return typeof(MonoScript).IsAssignableFrom(type) ||
                           path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

                case AssetCriteria.FileTypeOptions.ANIM:
                    return typeof(AnimationClip).IsAssignableFrom(type) &&
                           path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase);

                default:
                    return false;
            }
        }

        // Search helpers
        public static bool FolderContainsType(string folderPath, AssetCriteria.FileTypeOptions wantType)
        {
            if (string.IsNullOrEmpty(folderPath)) return false;

            string tf = TypeFilterFor(wantType);
            if (!string.IsNullOrEmpty(tf))
            {
                var hits = AssetDatabase.FindAssets(tf, new[] { folderPath });
                if (hits != null && hits.Length > 0)
                {
                    if (wantType == AssetCriteria.FileTypeOptions.FBX)
                    {
                        foreach (var h in hits)
                        {
                            var p = AssetDatabase.GUIDToAssetPath(h);
                            if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                                return true;
                        }
                    }
                    else
                        return true;
                }
            }

            string wantExt = ExtFor(wantType);
            var guids = AssetDatabase.FindAssets("", new[] { folderPath });
            foreach (var g in guids)
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (AssetDatabase.IsValidFolder(p)) continue;
                if (!string.IsNullOrEmpty(wantExt) && p.EndsWith("." + wantExt, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (AssetPathMatchesType(p, wantType))
                    return true;
            }
            return false;
        }

        public static bool SelectionContainsType(AssetCriteria.FileTypeOptions wantType)
        {
            var guids = Selection.assetGUIDs;
            if (guids == null || guids.Length == 0) return false;

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    if (FolderContainsType(path, wantType)) return true;
                }
                else
                {
                    if (AssetPathMatchesType(path, wantType)) return true;
                    var ext = (Path.GetExtension(path) ?? "").TrimStart('.').ToLowerInvariant();
                    if (ext == ExtFor(wantType)) return true;
                }
            }
            return false;
        }

        public static bool PathsContainType(IEnumerable<string> paths, AssetCriteria.FileTypeOptions wantType)
        {
            if (paths == null) return false;
            foreach (var p in paths)
            {
                if (AssetDatabase.IsValidFolder(p)) continue;
                if (AssetPathMatchesType(p, wantType)) return true;
                var ext = (Path.GetExtension(p) ?? "").TrimStart('.').ToLowerInvariant();
                if (ext == ExtFor(wantType)) return true;
            }
            return false;
        }

        // Naming scan & fix
        public static void ScanByPrefixSuffix(IEnumerable<string> assetPaths, string prefix, string suffix, Action<string> logger)
        {
            prefix ??= string.Empty;
            suffix ??= string.Empty;

            foreach (var path in assetPaths)
            {
                string nameNoExt = Path.GetFileNameWithoutExtension(path);
                bool prefixOK = string.IsNullOrEmpty(prefix) || nameNoExt.StartsWith(prefix, StringComparison.Ordinal);
                bool suffixOK = string.IsNullOrEmpty(suffix) || nameNoExt.EndsWith(suffix, StringComparison.Ordinal);

                if (prefixOK && suffixOK)
                    logger?.Invoke($"asset: {path} matches naming convention");
                else
                    logger?.Invoke($"asset: {path} does not match naming convention");
            }
        }

        public static void FixByPrefixSuffix(IEnumerable<string> assetPaths, string prefix, string suffix, Action<string> logger)
        {
            prefix ??= string.Empty;
            suffix ??= string.Empty;

            int fixedCount = 0;
            foreach (var path in assetPaths)
            {
                string dir = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
                string ext = Path.GetExtension(path) ?? "";
                string current = Path.GetFileNameWithoutExtension(path);

                bool alreadyOK = (string.IsNullOrEmpty(prefix) || current.StartsWith(prefix, StringComparison.Ordinal))
                              && (string.IsNullOrEmpty(suffix) || current.EndsWith(suffix, StringComparison.Ordinal));
                if (alreadyOK) continue;

                string core = current;
                if (!string.IsNullOrEmpty(prefix) && core.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    core = core.Substring(prefix.Length);
                if (!string.IsNullOrEmpty(suffix) && core.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    core = core.Substring(0, core.Length - suffix.Length);

                string newBase = $"{prefix}{core}{suffix}";
                if (newBase == current) continue;

                string renameError = AssetDatabase.RenameAsset(path, newBase);
                if (string.IsNullOrEmpty(renameError))
                {
                    string newPath = (string.IsNullOrEmpty(dir) ? "" : dir + "/") + newBase + ext;
                    logger?.Invoke($"asset: {path} renamed to {newPath}");
                    fixedCount++;
                }
                else
                    logger?.Invoke($"asset: {path} rename failed: {renameError}");
            }

            if (fixedCount > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            logger?.Invoke($"Fix complete. Fixed {fixedCount} file(s).");
        }

        // Enumerators
        // Enumerate assets from the current Unity selection that match the file type.
        public static IEnumerable<string> EnumerateAssetsFromUnitySelection(AssetCriteria.FileTypeOptions wantType)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            var guids = Selection.assetGUIDs;
            if (guids == null) yield break;

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    foreach (var p in EnumerateAssetsInFolder(path, wantType))
                        if (set.Add(p))
                            yield return p;
                }
                else if (AssetPathMatchesType(path, wantType) && set.Add(path))
                {
                    yield return path;
                }
            }
        }

        // Enumerate assets explicitly from user-checked paths.
        public static IEnumerable<string> EnumerateAssetsFromPaths(IEnumerable<string> paths, AssetCriteria.FileTypeOptions wantType)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (paths == null) yield break;

            foreach (var path in paths)
            {
                if (AssetDatabase.IsValidFolder(path)) continue;
                if (!AssetPathMatchesType(path, wantType)) continue;
                if (set.Add(path))
                    yield return path;
            }
        }

        // Helper: Enumerate all assets inside a folder matching the desired file type.
        private static IEnumerable<string> EnumerateAssetsInFolder(string folderPath, AssetCriteria.FileTypeOptions wantType)
        {
            string tf = TypeFilterFor(wantType);
            string[] hits = !string.IsNullOrEmpty(tf)
                ? AssetDatabase.FindAssets(tf, new[] { folderPath })
                : AssetDatabase.FindAssets("", new[] { folderPath });

            foreach (var h in hits)
            {
                var p = AssetDatabase.GUIDToAssetPath(h);
                if (AssetDatabase.IsValidFolder(p)) continue;
                if (!AssetPathMatchesType(p, wantType)) continue;
                yield return p;
            }
        }

        // ============================================================
        //        PNG Import Settings Scan + Fix  (Default/Android/iOS)
        // ============================================================

        // Read effective iOS platform settings; prefer whichever key is overridden
        private static (bool overridden, int max, int cq, string key) ReadIos(TextureImporter importer)
        {
            var psIOS = importer.GetPlatformTextureSettings("iOS");
            var psIPhone = importer.GetPlatformTextureSettings("iPhone");

            if (psIOS.overridden) return (true, psIOS.maxTextureSize, psIOS.compressionQuality, "iOS");
            if (psIPhone.overridden) return (true, psIPhone.maxTextureSize, psIPhone.compressionQuality, "iPhone");

            // Neither overridden → use default importer values
            return (false, importer.maxTextureSize, 0, "default");
        }

        // Write BOTH iOS keys consistently
        private static bool WriteIos(TextureImporter importer, bool enable, int max, int cq)
        {
            bool changed = false;

            var psIOS = importer.GetPlatformTextureSettings("iOS");
            psIOS.name = "iOS";
            if (psIOS.overridden != enable) { psIOS.overridden = enable; changed = true; }
            if (enable)
            {
                if (psIOS.maxTextureSize != max) { psIOS.maxTextureSize = max; changed = true; }
                if (psIOS.compressionQuality != cq) { psIOS.compressionQuality = cq; changed = true; }
            }
            importer.SetPlatformTextureSettings(psIOS);

            var psIPhone = importer.GetPlatformTextureSettings("iPhone");
            psIPhone.name = "iPhone";
            if (psIPhone.overridden != enable) { psIPhone.overridden = enable; changed = true; }
            if (enable)
            {
                if (psIPhone.maxTextureSize != max) { psIPhone.maxTextureSize = max; changed = true; }
                if (psIPhone.compressionQuality != cq) { psIPhone.compressionQuality = cq; changed = true; }
            }
            importer.SetPlatformTextureSettings(psIPhone);

            return changed;
        }

        // SCAN
        public static void ScanPngImportSettings(IEnumerable<string> assetPaths, AssetCriteria profile, Action<string> logger)
        {
            if (assetPaths == null) return;

            foreach (var path in assetPaths)
            {
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    logger?.Invoke($"asset: {path}   [PNG settings] SKIP (no TextureImporter)");
                    continue;
                }

                // CURRENT (Default)
                int curDefaultMax = importer.maxTextureSize;
                var curDefaultComp = importer.textureCompression; // enum

                // CURRENT (Android)
                var psAndroid = importer.GetPlatformTextureSettings("Android");
                bool curAndroidOn = psAndroid.overridden;
                int curAndroidMax = psAndroid.maxTextureSize;
                int curAndroidCQ = psAndroid.compressionQuality;

                // CURRENT (iOS / iPhone)
                var (curIosOn, curIosMax, curIosCQ, _) = ReadIos(importer);

                // DESIRED from profile (YOUR TWO BLOCKS)
                int wantDefaultMax = profile.PngDefaultMaxSize;
                var wantDefaultComp = DefaultCompressionToImporter(profile.PngDefaultQuality);

                bool wantAndroidOn = profile.PngAndroidOverrideEnabled;
                int wantAndroidMax = profile.PngAndroidMaxSize;
                int wantAndroidCQ = PlatformQualityToCQ(profile.PngAndroidQuality);

                bool wantIosOn = profile.PngIosOverrideEnabled;
                int wantIosMax = profile.PngIosMaxSize;
                int wantIosCQ = PlatformQualityToCQ(profile.PngIosQuality);

                // Compare
                var diffs = new List<string>();

                if (curDefaultMax != wantDefaultMax || curDefaultComp != wantDefaultComp)
                    diffs.Add("Default");

                if (curAndroidOn != wantAndroidOn ||
                    (wantAndroidOn && (curAndroidMax != wantAndroidMax || curAndroidCQ != wantAndroidCQ)))
                    diffs.Add("Android");

                if (curIosOn != wantIosOn ||
                    (wantIosOn && (curIosMax != wantIosMax || curIosCQ != wantIosCQ)))
                    diffs.Add("iOS");

                if (diffs.Count == 0)
                {
                    logger?.Invoke(
                        $"asset: {path}   [PNG settings] PASS — " +
                        $"Default(Max={curDefaultMax},{curDefaultComp}), " +
                        $"Android({(curAndroidOn ? "ON" : "OFF")},Max={curAndroidMax},CQ={curAndroidCQ}), " +
                        $"iOS({(curIosOn ? "ON" : "OFF")},Max={curIosMax},CQ={curIosCQ})"
                    );
                }
                else
                {
                    logger?.Invoke(
                        $"asset: {path}   [PNG settings] FAIL — {string.Join("/", diffs)}; " +
                        $"current: Default(Max={curDefaultMax},{curDefaultComp}) | " +
                        $"Android({(curAndroidOn ? "ON" : "OFF")},Max={curAndroidMax},CQ={curAndroidCQ}) | " +
                        $"iOS({(curIosOn ? "ON" : "OFF")},Max={curIosMax},CQ={curIosCQ}) ; " +
                        $"want: Default(Max={wantDefaultMax},{wantDefaultComp}) | " +
                        $"Android({(wantAndroidOn ? "ON" : "OFF")},Max={wantAndroidMax},CQ={wantAndroidCQ}) | " +
                        $"iOS({(wantIosOn ? "ON" : "OFF")},Max={wantIosMax},CQ={wantIosCQ})"
                    );
                }
            }
        }

        // FIX
        public static void FixPngImportSettings(IEnumerable<string> assetPaths, AssetCriteria profile, Action<string> logger)
        {
            if (assetPaths == null) return;
            int changed = 0;

            foreach (var originalPath in assetPaths)
            {
                if (!originalPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                string guid = AssetDatabase.AssetPathToGUID(originalPath);
                string path = string.IsNullOrEmpty(guid) ? originalPath : AssetDatabase.GUIDToAssetPath(guid);

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    logger?.Invoke($"asset: {path}   [PNG fix] SKIP (no TextureImporter)");
                    continue;
                }

                bool did = false;

                try
                {
                    // desired values
                    int wantDefaultMax = profile.PngDefaultMaxSize;
                    var wantDefaultComp = DefaultCompressionToImporter(profile.PngDefaultQuality);

                    bool wantAndroidOn = profile.PngAndroidOverrideEnabled;
                    int wantAndroidMax = profile.PngAndroidMaxSize;
                    int wantAndroidCQ = PlatformQualityToCQ(profile.PngAndroidQuality);

                    bool wantIosOn = profile.PngIosOverrideEnabled;
                    int wantIosMax = profile.PngIosMaxSize;
                    int wantIosCQ = PlatformQualityToCQ(profile.PngIosQuality);

                    // Default
                    if (importer.maxTextureSize != wantDefaultMax) { importer.maxTextureSize = wantDefaultMax; did = true; }
                    if (importer.textureCompression != wantDefaultComp) { importer.textureCompression = wantDefaultComp; did = true; }

                    // Android
                    var psAndroid = importer.GetPlatformTextureSettings("Android");
                    psAndroid.name = "Android";
                    if (psAndroid.overridden != wantAndroidOn) { psAndroid.overridden = wantAndroidOn; did = true; }
                    if (wantAndroidOn)
                    {
                        if (psAndroid.maxTextureSize != wantAndroidMax) { psAndroid.maxTextureSize = wantAndroidMax; did = true; }
                        if (psAndroid.compressionQuality != wantAndroidCQ) { psAndroid.compressionQuality = wantAndroidCQ; did = true; }
                    }
                    importer.SetPlatformTextureSettings(psAndroid);

                    // iOS / iPhone
                    if (WriteIos(importer, wantIosOn, wantIosMax, wantIosCQ))
                        did = true;

                    if (did)
                    {
                        importer.SaveAndReimport();
                        changed++;
                        logger?.Invoke($"asset: {path}   [PNG fix] Applied → Default(Max={wantDefaultMax},{wantDefaultComp}), Android({(wantAndroidOn ? "ON" : "OFF")},Max={wantAndroidMax},CQ={wantAndroidCQ}), iOS({(wantIosOn ? "ON" : "OFF")},Max={wantIosMax},CQ={wantIosCQ})");
                    }
                    else
                    {
                        logger?.Invoke($"asset: {path}   [PNG fix] No change needed");
                    }
                }
                catch (Exception ex)
                {
                    logger?.Invoke($"asset: {path}   [PNG fix] ERROR: {ex.Message}");
                }
            }

            if (changed > 0)
                AssetDatabase.Refresh();

            logger?.Invoke($"PNG settings fix complete. Changed {changed} file(s).");
        }


        // Helpers for quality/compression mapping

        // Map Android/iOS PngQuality (Fast/Normal/Best) to compressionQuality (0..100)
        private static int PlatformQualityToCQ(AssetCriteria.PngQuality q)
        {
            switch (q)
            {
                case AssetCriteria.PngQuality.Fast: return 0;
                case AssetCriteria.PngQuality.Best: return 100;
                default: return 50; // Normal
            }
        }

        // Map DefaultCompression to TextureImporterCompression (Default section)
        private static TextureImporterCompression DefaultCompressionToImporter(AssetCriteria.DefaultCompression q)
        {
            switch (q)
            {
                case AssetCriteria.DefaultCompression.None: return TextureImporterCompression.Uncompressed;
                case AssetCriteria.DefaultCompression.LowQuality: return TextureImporterCompression.CompressedLQ;
                case AssetCriteria.DefaultCompression.HighQuality: return TextureImporterCompression.CompressedHQ;
                default: return TextureImporterCompression.Compressed; // Normal Quality
            }
        }
    }
}
#endif
