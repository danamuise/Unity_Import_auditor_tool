#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using ImportAuditor;

[CustomEditor(typeof(AssetCriteria))]
public class AssetCriteriaEditor : Editor
{
    private static readonly int[] MaxSizes = { 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384 };

    private static readonly GUIContent[] DefaultCompressionLabels =
    {
        new GUIContent("None"),
        new GUIContent("Low Quality"),
        new GUIContent("Normal Quality"),
        new GUIContent("High Quality")
    };

    // Core
    SerializedProperty fileTypeProp, prefixProp, suffixProp;

    // Default
    SerializedProperty pngDefaultMaxSizeProp, pngDefaultQualityProp;

    // Android
    SerializedProperty pngAndroidOverrideEnabledProp, pngAndroidMaxSizeProp, pngAndroidQualityProp;

    // iOS
    SerializedProperty pngIosOverrideEnabledProp, pngIosMaxSizeProp, pngIosQualityProp;

    void OnEnable()
    {
        fileTypeProp = serializedObject.FindProperty("fileType");
        prefixProp = serializedObject.FindProperty("prefix");
        suffixProp = serializedObject.FindProperty("suffix");

        // default
        pngDefaultMaxSizeProp = serializedObject.FindProperty("pngDefaultMaxSize");
        pngDefaultQualityProp = serializedObject.FindProperty("pngDefaultQuality"); // AssetCriteria.DefaultCompression

        // Android
        pngAndroidOverrideEnabledProp = serializedObject.FindProperty("pngAndroidOverrideEnabled");
        pngAndroidMaxSizeProp = serializedObject.FindProperty("pngAndroidMaxSize");
        pngAndroidQualityProp = serializedObject.FindProperty("pngAndroidQuality"); // PngQuality (Fast/Normal/Best)

        // iOS
        pngIosOverrideEnabledProp = serializedObject.FindProperty("pngIosOverrideEnabled");
        pngIosMaxSizeProp = serializedObject.FindProperty("pngIosMaxSize");
        pngIosQualityProp = serializedObject.FindProperty("pngIosQuality"); // PngQuality (Fast/Normal/Best)
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        var header = new GUIStyle(EditorStyles.label) { fontStyle = FontStyle.Bold };

        // Core
        EditorGUILayout.PropertyField(fileTypeProp);
        EditorGUILayout.PropertyField(prefixProp);
        EditorGUILayout.PropertyField(suffixProp);

        var selectedType = (ImportAuditor.AssetCriteria.FileTypeOptions)fileTypeProp.enumValueIndex;
        if (selectedType == ImportAuditor.AssetCriteria.FileTypeOptions.PNG)
        {
            GUILayout.Space(8);
            GUILayout.Label("Import Settings", header);
            GUILayout.Space(2);

            using (new EditorGUI.IndentLevelScope())
            {
                // default
                GUILayout.Label("default", header);
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    DrawMaxSizePopup(pngDefaultMaxSizeProp, "Max Size");
                    int curIdx = Mathf.Clamp(pngDefaultQualityProp.enumValueIndex, 0, DefaultCompressionLabels.Length - 1);
                    int newIdx = EditorGUILayout.Popup(new GUIContent("Compression"), curIdx, DefaultCompressionLabels);
                    if (newIdx != curIdx) pngDefaultQualityProp.enumValueIndex = newIdx;
                }

                GUILayout.Space(4);

                // Android (unchanged)
                pngAndroidOverrideEnabledProp.boolValue =
                    EditorGUILayout.ToggleLeft("Android override", pngAndroidOverrideEnabledProp.boolValue);

                using (new EditorGUI.DisabledScope(!pngAndroidOverrideEnabledProp.boolValue))
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    DrawMaxSizePopup(pngAndroidMaxSizeProp, "Max Size");
                    EditorGUILayout.PropertyField(pngAndroidQualityProp, new GUIContent("Compressor Quality"));
                }

                GUILayout.Space(4);

                // iOS (unchanged)
                pngIosOverrideEnabledProp.boolValue =
                    EditorGUILayout.ToggleLeft("iOS override", pngIosOverrideEnabledProp.boolValue);

                using (new EditorGUI.DisabledScope(!pngIosOverrideEnabledProp.boolValue))
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    DrawMaxSizePopup(pngIosMaxSizeProp, "Max Size");
                    EditorGUILayout.PropertyField(pngIosQualityProp, new GUIContent("Compressor Quality"));
                }
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    // Helpers
    private void DrawMaxSizePopup(SerializedProperty intProp, string label)
    {
        int current = intProp.intValue;
        int idx = System.Array.IndexOf(MaxSizes, current);
        if (idx < 0) idx = System.Array.IndexOf(MaxSizes, 2048);

        int newIdx = EditorGUILayout.Popup(new GUIContent(label), idx, ToGUIContent(MaxSizes));
        if (newIdx != idx) intProp.intValue = MaxSizes[newIdx];
    }

    private static GUIContent[] ToGUIContent(int[] values)
    {
        var arr = new GUIContent[values.Length];
        for (int i = 0; i < values.Length; i++) arr[i] = new GUIContent(values[i].ToString());
        return arr;
    }
}
#endif
