using System;
using UnityEngine;

namespace ImportAuditor
{
    [CreateAssetMenu(fileName = "AssetCriteria", menuName = "ScriptableObjects/AssetCriteria", order = 1)]
    public class AssetCriteria : ScriptableObject
    {
        // -------- File Type --------
        public enum FileTypeOptions { PNG, FBX, MAT, WAV, PREFAB, CS, ANIM }
        [SerializeField] private FileTypeOptions fileType = FileTypeOptions.PNG;

        // -------- Naming --------
        [SerializeField] private string prefix;
        [SerializeField] private string suffix;

        // -------- Existing PNG-only (legacy) --------
        public enum PlatformOverrideOptions { Default, Android, iOS }
        [SerializeField] private PlatformOverrideOptions platformOverride = PlatformOverrideOptions.Default;
        [SerializeField] private int pngMaxSize = 2048;  // legacy "Max size"

        // -------- Compression enums --------
        // Default compression dropdown (these strings must match Unity UI)
        public enum DefaultCompression
        {
            None,            // "None"
            LowQuality,      // "Low Quality"
            NormalQuality,   // "Normal Quality"  (default)
            HighQuality      // "High Quality"
        }

        // Platform compressor quality (unchanged)
        public enum PngQuality { Fast, Normal, Best }

        // -------- DEFAULT (base) settings --------
        [SerializeField] private int pngDefaultMaxSize = 2048;
        [SerializeField] private DefaultCompression pngDefaultQuality = DefaultCompression.NormalQuality;

        // -------- ANDROID override --------
        [SerializeField] private bool pngAndroidOverrideEnabled = false;
        [SerializeField] private int pngAndroidMaxSize = 2048;
        [SerializeField] private PngQuality pngAndroidQuality = PngQuality.Normal;

        // -------- iOS override --------
        [SerializeField] private bool pngIosOverrideEnabled = false;
        [SerializeField] private int pngIosMaxSize = 2048;
        [SerializeField] private PngQuality pngIosQuality = PngQuality.Normal;

        // ---- Properties ----
        public FileTypeOptions FileType => fileType;
        public string Prefix => prefix;
        public string Suffix => suffix;

        // Legacy (disabled in UI)
        public PlatformOverrideOptions PlatformOverride => platformOverride;
        public int PngMaxSize => pngMaxSize;

        // Defaults
        public int PngDefaultMaxSize => pngDefaultMaxSize;
        public DefaultCompression PngDefaultQuality => pngDefaultQuality;

        // Android
        public bool PngAndroidOverrideEnabled => pngAndroidOverrideEnabled;
        public int PngAndroidMaxSize => pngAndroidMaxSize;
        public PngQuality PngAndroidQuality => pngAndroidQuality;

        // iOS
        public bool PngIosOverrideEnabled => pngIosOverrideEnabled;
        public int PngIosMaxSize => pngIosMaxSize;
        public PngQuality PngIosQuality => pngIosQuality;

        // Helper: file extension
        public string GetFileExtension()
        {
            switch (fileType)
            {
                case FileTypeOptions.PNG: return ".png";
                case FileTypeOptions.FBX: return ".fbx";
                case FileTypeOptions.MAT: return ".mat";
                case FileTypeOptions.WAV: return ".wav";
                case FileTypeOptions.PREFAB: return ".prefab";
                case FileTypeOptions.CS: return ".cs";
                case FileTypeOptions.ANIM: return ".anim";
                default: return string.Empty;
            }
        }
    }
}
