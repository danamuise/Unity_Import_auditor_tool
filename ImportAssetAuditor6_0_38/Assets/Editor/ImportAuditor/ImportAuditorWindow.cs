
// Pipeline-import auditor tool prototype
// 10.19.25

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ImportAuditor;

namespace ImportAuditor
{
    public class ImportAuditorWindow : EditorWindow
    {
        //Tab
        enum MainTab { Scan, Settings, Results }
        MainTab _mainTab = MainTab.Scan;
        const string kPrefMainTab = "ImportAuditor_MainTab";

        //Welcome / console
        const string kWelcome = "Welcome to the No Limits 2.0 Import Pipeline Auditing Tool. To get started, select assets.";
        Vector2 _consoleScroll;
        string _consoleBuffer = kWelcome;

        //Scroll state
        Vector2 _scanTabScrollPosition = Vector2.zero;
        Vector2 _actionsScroll = Vector2.zero;

        //Style
        GUIStyle _hdrTitleStyle, _sectionTitleStyle, _cardStyle, _consoleTextStyle, _consoleContainerStyle;

        //State Tracking (Project Assets tab)
        private readonly Dictionary<string, bool> _directoryExpandedStates = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _assetCheckboxStates = new Dictionary<string, bool>();

        //Filter flags (visibility only)
        [Serializable]
        private struct FilterFlags { public bool png, fbx, mat, wav, prefab, cs, anim; }
        private bool _filtersInitialized = false;
        private FilterFlags _filters;

        //Actions tab: loaded AssetCriteria profile
        private readonly List<AssetCriteria> _activeProfiles = new List<AssetCriteria>();

        //Actions tab option (no-op for now)
        private bool _duplicateModifiedAssets = false;
        const string kPrefDuplicateModified = "ImportAuditor_DuplicateModifiedAssets";

        [MenuItem("Tools/NL2 Import Auditor", priority = 0)]
        public static void Open()
        {
            var win = GetWindow<ImportAuditorWindow>();
            win.titleContent = new GUIContent("NL2 Import Auditor");
            win.minSize = new Vector2(820, 480);
            win.Show();
        }

        void OnEnable()
        {
            _mainTab = (MainTab)EditorPrefs.GetInt(kPrefMainTab, (int)MainTab.Scan);
            _duplicateModifiedAssets = EditorPrefs.GetBool(kPrefDuplicateModified, false);
            EnsureFilterDefaults();

            if (string.IsNullOrEmpty(_consoleBuffer))
                _consoleBuffer = kWelcome;
        }

        void OnDisable()
        {
            EditorPrefs.SetInt(kPrefMainTab, (int)_mainTab);
            EditorPrefs.SetBool(kPrefDuplicateModified, _duplicateModifiedAssets);
        }

        // Keep Actions tab in sync with Unity Project selection
        void OnSelectionChange() => Repaint();

        // Guarantee TRUE-by-default filters
        void EnsureFilterDefaults()
        {
            if (_filtersInitialized) return;

            _filters = new FilterFlags
            {
                png = true,
                fbx = true,
                mat = true,
                wav = true,
                prefab = true,
                cs = true,
                anim = true
            };
            _filtersInitialized = true;
        }

        void OnGUI()
        {
            EnsureStyles();
            EnsureFilterDefaults();

            // Header
            DrawHeaderBar("NL2 Import-Pipeline Auditing Tool");

            // Main Tab Bar (Scan->Project Assets, Settings->Actions)
            DrawMainTabs();

            // Tab Content
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                switch (_mainTab)
                {
                    case MainTab.Scan: DrawScanTab(); break; // "Project Assets"
                    case MainTab.Settings: DrawActionsTab(); break; // "Actions"
                    case MainTab.Results: DrawResultsTab(); break;
                }
            }

            // Console (common)
            DrawConsole();
            Footer();
        }


        void DrawMainTabs()
        {
            using (new EditorGUILayout.VerticalScope(_cardStyle))
            {
                var tabs = new[] { "Project Assets", "Actions", "Results" };

                var selected = GUILayout.Toolbar((int)_mainTab, tabs);
                if (selected != (int)_mainTab)
                {
                    _mainTab = (MainTab)selected;
                    EditorPrefs.SetInt(kPrefMainTab, selected);
                    Repaint();
                }
            }
        }


        // Project
        void DrawScanTab()
        {
            // Filter area (visibility only, defaults TRUE)
            using (new EditorGUILayout.VerticalScope(_cardStyle))
            {
                GUILayout.Label("Filter by type", _sectionTitleStyle);
                GUILayout.Space(4);

                // Row of filter checkboxes
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(6);
                    DrawFilterToggle(ref _filters.png, " PNG", 100);
                    GUILayout.Space(10);
                    DrawFilterToggle(ref _filters.fbx, " FBX", 100);
                    GUILayout.Space(10);
                    DrawFilterToggle(ref _filters.mat, " MAT", 100);
                    GUILayout.Space(10);
                    DrawFilterToggle(ref _filters.wav, " WAV", 100);
                    GUILayout.Space(10);
                    DrawFilterToggle(ref _filters.prefab, " PREFAB", 120);
                    GUILayout.Space(10);
                    DrawFilterToggle(ref _filters.cs, " CS", 100);
                    GUILayout.Space(10);
                    DrawFilterToggle(ref _filters.anim, " ANIM", 110);
                    GUILayout.FlexibleSpace();
                }

                // Action buttons under filters 
                GUILayout.Space(6);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(6);

                    if (GUILayout.Button("Select All", GUILayout.Width(120)))
                        SetAllVisibleAssetsState(true);

                    GUILayout.Space(8);

                    if (GUILayout.Button("Deselect All", GUILayout.Width(120)))
                        SetAllVisibleAssetsState(false);

                    GUILayout.Space(16);

                    if (GUILayout.Button("Open All", GUILayout.Width(100)))
                    {
                        SetAllDirectoryExpandedState(true);
                        Repaint();
                    }

                    GUILayout.Space(10);

                    if (GUILayout.Button("Close All", GUILayout.Width(100)))
                    {
                        SetAllDirectoryExpandedState(false);
                        Repaint();
                    }

                    GUILayout.FlexibleSpace();
                }
            }

            //  Divider line 
            GUILayout.Space(8);
            Rect lineRect = EditorGUILayout.GetControlRect(false, 1f);
            EditorGUI.DrawRect(lineRect, new Color(0, 0, 0, 0.2f));
            GUILayout.Space(8);

            // Project View (Scrollable) 
            _scanTabScrollPosition = EditorGUILayout.BeginScrollView(_scanTabScrollPosition, false, true);
            DisplayDirectory("Assets");
            EditorGUILayout.EndScrollView();
        }

        // Expand/collapse all directories
        void SetAllDirectoryExpandedState(bool expanded)
        {
            var keys = new List<string>(_directoryExpandedStates.Keys);
            foreach (string key in keys)
                _directoryExpandedStates[key] = expanded;
        }

        // Wide, easy-to-click toggle-left (UI only)
        void DrawFilterToggle(ref bool value, string label, float width)
        {
            Rect r = GUILayoutUtility.GetRect(new GUIContent(label), EditorStyles.toggle,
                                              GUILayout.Width(width), GUILayout.Height(24));
            value = EditorGUI.ToggleLeft(r, label, value);
        }

        // Set state for every VISIBLE file (respecting filter). Does NOT touch filters.
        void SetAllVisibleAssetsState(bool state)
        {
            SetChildrenCheckboxStateVisibleOnly("Assets", state);
            Repaint();
        }


        // Hierarchicy

        void DisplayDirectory(string path)
        {
            string currentPath = NormalizePath(path);

            // Immediate subdirectories ---
            string[] subdirectories = AssetDatabase.GetSubFolders(currentPath);
            foreach (string subdirectory in subdirectories)
            {
                string subDir = NormalizePath(subdirectory);

                if (!_directoryExpandedStates.ContainsKey(subDir))
                    _directoryExpandedStates[subDir] = false; // collapsed by default
                if (!_assetCheckboxStates.ContainsKey(subDir))
                    _assetCheckboxStates[subDir] = false;     // last explicit folder click

                GetSubtreeSelectionStatsVisibleOnly(subDir, out int totalFiles, out int selectedFiles);
                bool hasFiles = totalFiles > 0;
                bool isMixed = hasFiles && selectedFiles > 0 && selectedFiles < totalFiles;

                // Draw folder row
                bool folderClickedCheckbox;
                _directoryExpandedStates[subDir] = DrawFolderRow(
                    subDir,
                    _directoryExpandedStates[subDir],
                    _assetCheckboxStates[subDir],
                    isMixed,
                    out folderClickedCheckbox
                );

                if (folderClickedCheckbox)
                {
                    bool newState = !_assetCheckboxStates[subDir];
                    SetChildrenCheckboxStateVisibleOnly(subDir, newState);
                    _assetCheckboxStates[subDir] = newState;
                    Repaint();
                }

                if (_directoryExpandedStates[subDir])
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        DisplayDirectory(subDir);
                    }
                }
            }

            // Immediate files (not descendants) ---
            string[] allGuidsUnderPath = AssetDatabase.FindAssets("", new[] { currentPath });
            foreach (string guid in allGuidsUnderPath)
            {
                string filePath = NormalizePath(AssetDatabase.GUIDToAssetPath(guid));
                if (AssetDatabase.IsValidFolder(filePath)) continue;

                // Only direct children
                string parent = NormalizePath(Path.GetDirectoryName(filePath));
                if (parent != currentPath) continue;

                // Respect filter
                if (!IsFileVisibleByFilter(filePath)) continue;

                if (!_assetCheckboxStates.ContainsKey(filePath))
                    _assetCheckboxStates[filePath] = false;

                bool prev = _assetCheckboxStates[filePath];
                bool next = DrawFileRow(filePath, prev);
                if (next != prev)
                {
                    _assetCheckboxStates[filePath] = next;
                    Repaint();
                }
            }
        }

        bool DrawFolderRow(string folderPath, bool isExpanded, bool currentChecked, bool isMixed, out bool clickedCheckbox)
        {
            const float ROW_H = 26f;
            const float ICON_W = 18f;
            const float HIT_W = 28f;
            const float GAP_W = 8f;
            const float PAD_X = 2f;

            Rect row = EditorGUILayout.GetControlRect(false, ROW_H);
            float indentW = EditorGUI.indentLevel * 16f;
            row = new Rect(row.x + indentW, row.y, row.width - indentW, row.height);

            Rect iconRect = new Rect(row.x + PAD_X, row.y + (row.height - ICON_W) * 0.5f, ICON_W, ICON_W);
            Rect hitRect = new Rect(row.x + PAD_X, row.y, HIT_W, row.height);
            Rect foldRect = new Rect(hitRect.xMax + GAP_W, row.y, row.width - (hitRect.width + GAP_W + PAD_X * 2f), row.height);

            bool prev = currentChecked;
            bool vis = DrawTriStateCheckbox(iconRect, prev, isMixed);

            bool toggled = GUI.Button(hitRect, GUIContent.none, GUIStyle.none);
            bool next = prev;
            if (toggled) next = !prev;
            else if (vis != prev) next = vis;

            clickedCheckbox = (next != prev);

            string folderName = Path.GetFileName(folderPath);
            bool newExpanded = EditorGUI.Foldout(foldRect, isExpanded, folderName, true);

            return newExpanded;
        }

        bool DrawFileRow(string filePath, bool currentChecked)
        {
            const float ROW_H = 26f;
            const float ICON_W = 18f;
            const float HIT_W = 28f;
            const float GAP_W = 8f;
            const float PAD_X = 2f;

            Rect row = EditorGUILayout.GetControlRect(false, ROW_H);
            float indentW = EditorGUI.indentLevel * 16f;
            row = new Rect(row.x + indentW, row.y, row.width - indentW, row.height);

            Rect iconRect = new Rect(row.x + PAD_X, row.y + (row.height - ICON_W) * 0.5f, ICON_W, ICON_W);
            Rect hitRect = new Rect(row.x + PAD_X, row.y, HIT_W, row.height);
            Rect labelRect = new Rect(hitRect.xMax + GAP_W, row.y, row.width - (hitRect.width + GAP_W + PAD_X * 2f), row.height);

            EditorGUI.LabelField(labelRect, Path.GetFileName(filePath), EditorStyles.label);

            bool prev = currentChecked;
            bool vis = EditorGUI.Toggle(iconRect, prev);

            bool toggledChk = GUI.Button(hitRect, GUIContent.none, GUIStyle.none);
            bool toggledLbl = GUI.Button(labelRect, GUIContent.none, GUIStyle.none);

            bool next = prev;
            if (toggledChk || toggledLbl) next = !prev;
            else if (vis != prev) next = vis;

            return next;
        }

        bool DrawTriStateCheckbox(Rect r, bool value, bool isMixed)
        {
            bool oldMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = isMixed;
            bool newVal = EditorGUI.Toggle(r, value);
            EditorGUI.showMixedValue = oldMixed;
            return newVal;
        }

        void GetSubtreeSelectionStatsVisibleOnly(string folderPath, out int totalFiles, out int selectedFiles)
        {
            totalFiles = 0;
            selectedFiles = 0;

            string[] guids = AssetDatabase.FindAssets("", new[] { folderPath });
            foreach (var guid in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(p)) continue;
                if (!IsFileVisibleByFilter(p)) continue;

                totalFiles++;
                if (_assetCheckboxStates.TryGetValue(p, out bool isOn) && isOn)
                    selectedFiles++;
            }
        }

        static string NormalizePath(string p)
        {
            if (string.IsNullOrEmpty(p)) return string.Empty;
            return p.Replace('\\', '/');
        }

        bool IsFileVisibleByFilter(string filePath)
        {
            string ext = Path.GetExtension(filePath)?.ToLowerInvariant() ?? "";
            switch (ext)
            {
                case ".png": return _filters.png;
                case ".fbx": return _filters.fbx;
                case ".mat": return _filters.mat;
                case ".wav": return _filters.wav;
                case ".prefab": return _filters.prefab;
                case ".cs": return _filters.cs;
                case ".anim": return _filters.anim;
                default: return false; // hide everything else (e.g., .unity)
            }
        }

        // Propagate checkbox state to all VISIBLE children of a directory (respects filter for files)
        void SetChildrenCheckboxStateVisibleOnly(string path, bool state)
        {
            _assetCheckboxStates[path] = state;

            // Recurse into subdirectories (always traverse)
            foreach (string sub in AssetDatabase.GetSubFolders(path))
            {
                _assetCheckboxStates[sub] = state;
                SetChildrenCheckboxStateVisibleOnly(sub, state);
            }

            // Set files that are currently visible by filter
            string[] guids = AssetDatabase.FindAssets("", new[] { path });
            foreach (var guid in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(p)) continue;
                if (!IsFileVisibleByFilter(p)) continue;

                _assetCheckboxStates[p] = state;
            }
        }

        // Helpers to get checked FILE paths (ignore checked folders)
        IEnumerable<string> GetCheckedFilePaths()
        {
            foreach (var kvp in _assetCheckboxStates)
            {
                if (!kvp.Value) continue;
                var path = kvp.Key;
                if (AssetDatabase.IsValidFolder(path)) continue;
                yield return path;
            }
        }

        // Actions 
        void DrawActionsTab()
        {
            using (new EditorGUILayout.VerticalScope(_cardStyle))
            {
                GUILayout.Label("Profiles", _sectionTitleStyle);
                GUILayout.Space(4);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(6);

                    if (GUILayout.Button("Load all asset profiles", GUILayout.Width(200)))
                    {
                        LoadAllProfiles();
                    }

                    GUILayout.FlexibleSpace();
                }

                // Option (no-op for now)
                GUILayout.Space(6);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(6);
                    _duplicateModifiedAssets =
                        EditorGUILayout.ToggleLeft("Duplicate modified assets", _duplicateModifiedAssets, GUILayout.Width(220));
                    GUILayout.FlexibleSpace();
                }

                GUILayout.Space(8);

                // Show loaded profiles (scroll if needed)
                _actionsScroll = EditorGUILayout.BeginScrollView(
                    _actionsScroll,
                    GUILayout.ExpandHeight(true),
                    GUILayout.ExpandWidth(true)
                );

                if (_activeProfiles.Count == 0)
                {
                    EditorGUILayout.HelpBox("No profiles loaded. Click 'Load all asset profiles' to import all AssetCriteria in the project.", MessageType.Info);
                }
                else
                {
                    var checkedPaths = GetCheckedFilePaths().ToList();

                    foreach (var profile in _activeProfiles)
                    {
                        if (profile == null) continue;

                        using (new EditorGUILayout.VerticalScope(_cardStyle))
                        {
                            GUILayout.Label(profile.name, _sectionTitleStyle);
                            GUILayout.Space(2);

                            // Display core fields (read-only here)
                            using (new EditorGUI.DisabledScope(true))
                            {
                                EditorGUILayout.EnumPopup("File Type", profile.FileType);
                                EditorGUILayout.TextField("Prefix", profile.Prefix);
                                EditorGUILayout.TextField("Suffix", profile.Suffix);
                                EditorGUILayout.EnumPopup("Platform", profile.PlatformOverride);
                            }

                            GUILayout.Space(6);

                            // Enable buttons if Unity selection OR our checked list contains a match
                            bool fromUnitySelection = ImportAuditorScanner.SelectionContainsType(profile.FileType);
                            bool fromCheckedList = ImportAuditorScanner.PathsContainType(checkedPaths, profile.FileType);
                            bool canRun = fromUnitySelection || fromCheckedList;

                            using (new EditorGUILayout.HorizontalScope())
                            {
                                GUILayout.FlexibleSpace();

                                using (new EditorGUI.DisabledScope(!canRun))
                                {
                                    //  Scan 
                                    if (GUILayout.Button("Scan", GUILayout.Width(120)))
                                    {
                                        var ts = DateTime.Now.ToString("HH:mm MM/dd/yyyy");
                                        Log($"--- {ts} Scan started for profile: {profile.name} (.{ImportAuditorScanner.ExtFor(profile.FileType)}) ---");

                                        var candidates = new HashSet<string>(StringComparer.Ordinal);
                                        foreach (var p in ImportAuditorScanner.EnumerateAssetsFromUnitySelection(profile.FileType)) candidates.Add(p);
                                        foreach (var p in ImportAuditorScanner.EnumerateAssetsFromPaths(checkedPaths, profile.FileType)) candidates.Add(p);

                                        if (candidates.Count == 0)
                                        {
                                            Log($"No .{ImportAuditorScanner.ExtFor(profile.FileType)} assets found in the current selection/checked list.");
                                        }
                                        else
                                        {
                                            // Naming convention scan (always)
                                            ImportAuditorScanner.ScanByPrefixSuffix(
                                                candidates,
                                                profile.Prefix,
                                                profile.Suffix,
                                                Log
                                            );

                                            // PNG import settings scan (only for PNG)
                                            if (profile.FileType == AssetCriteria.FileTypeOptions.PNG)
                                            {
                                                Log($"Scanning PNG import settings for {candidates.Count} asset(s)...");
                                                ImportAuditorScanner.ScanPngImportSettings(candidates, profile, Log);
                                            }
                                        }

                                        // ✅ Final summary printed once, at bottom
                                        Log($"Scan complete. Checked {candidates.Count} file(s).");
                                        Log("***************");
                                    }


                                    GUILayout.Space(8);

                                    // Fix
                                    if (GUILayout.Button("fix", GUILayout.Width(100)))
                                    {
                                        var ts = DateTime.Now.ToString("HH:mm MM/dd/yyyy");
                                        Log($"--- {ts} Fix started for profile: {profile.name} (.{ImportAuditorScanner.ExtFor(profile.FileType)}) ---");

                                        var candidates = new HashSet<string>(StringComparer.Ordinal);
                                        foreach (var p in ImportAuditorScanner.EnumerateAssetsFromUnitySelection(profile.FileType)) candidates.Add(p);
                                        foreach (var p in ImportAuditorScanner.EnumerateAssetsFromPaths(checkedPaths, profile.FileType)) candidates.Add(p);

                                        if (candidates.Count == 0)
                                        {
                                            Log($"No .{ImportAuditorScanner.ExtFor(profile.FileType)} assets found in the current selection/checked list.");
                                        }
                                        else
                                        {
                                            // PNG import settings fix FIRST (so paths are still valid)
                                            if (profile.FileType == AssetCriteria.FileTypeOptions.PNG)
                                            {
                                                ImportAuditorScanner.FixPngImportSettings(candidates, profile, Log);
                                            }

                                            // Then do naming convention fix (renames)
                                            ImportAuditorScanner.FixByPrefixSuffix(
                                                candidates,
                                                profile.Prefix,
                                                profile.Suffix,
                                                Log
                                            );
                                        }

                                    }
                                }

                                GUILayout.FlexibleSpace();
                            }

                            if (!canRun)
                            {
                                string want = ImportAuditorScanner.ExtFor(profile.FileType);
                                EditorGUILayout.HelpBox(
                                    $"No .{want} type files have been selected.",
                                    MessageType.None
                                );
                            }
                        }
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }

        // Profiles
        void LoadAllProfiles()
        {
            _activeProfiles.Clear();

            string searchPath = "Assets";
            string[] guids = AssetDatabase.FindAssets("t:AssetCriteria", new[] { searchPath });
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var obj = AssetDatabase.LoadAssetAtPath<AssetCriteria>(path);
                if (obj != null && !_activeProfiles.Contains(obj))
                    _activeProfiles.Add(obj);
            }

            _activeProfiles.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));

            if (_activeProfiles.Count == 0)
            {
                Log($"No profiles found in [{searchPath}]");
            }
            else
            {
                Log($"Loaded {_activeProfiles.Count} AssetCriteria profile(s) from [{searchPath}]");
            }

            Repaint();
        }


        // Results

        void DrawResultsTab()
        {
            using (new EditorGUILayout.VerticalScope(_cardStyle))
            {
                GUILayout.Label("Results (layout placeholder)", _sectionTitleStyle);
            }
        }

        // Console 

        void DrawConsole()
        {
            using (new EditorGUILayout.VerticalScope(_cardStyle))
            {
                GUILayout.Label("Console Log", _sectionTitleStyle);
                GUILayout.Space(4);

                // White background container with black text
                using (new EditorGUILayout.VerticalScope(_consoleContainerStyle))
                {
                    _consoleScroll = EditorGUILayout.BeginScrollView(_consoleScroll, GUILayout.MinHeight(196));

                    // Draw each line with a dedicated style so hover doesn't affect color.
                    var lines = (string.IsNullOrEmpty(_consoleBuffer) ? "(empty)" : _consoleBuffer)
                        .Split(new[] { '\n' }, StringSplitOptions.None);

                    foreach (var line in lines)
                    {
                        Color c;
                        if (line.IndexOf("does not match naming convention", StringComparison.Ordinal) >= 0
                         || line.IndexOf("[PNG settings] FAIL", StringComparison.Ordinal) >= 0)
                        {
                            c = Color.red;
                        }
                        else if (line.IndexOf("matches naming convention", StringComparison.Ordinal) >= 0
                              || line.IndexOf("[PNG settings] PASS", StringComparison.Ordinal) >= 0)
                        {
                            c = new Color(0f, 0.5f, 0f); // green-ish
                        }
                        else
                        {
                            c = Color.black;
                        }


                        var style = new GUIStyle(_consoleTextStyle);
                        style.normal.textColor = c;
                        style.hover.textColor = c;
                        style.active.textColor = c;
                        style.focused.textColor = c;

                        GUILayout.Label(line, style, GUILayout.ExpandWidth(true));
                    }

                    EditorGUILayout.EndScrollView();
                }

                // Buttons under console, flush-left
                GUILayout.Space(6);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Clear console", GUILayout.Width(120)))
                    {
                        _consoleBuffer = string.Empty;
                        Repaint();
                    }

                    GUILayout.Space(8);

                    if (GUILayout.Button("Copy to clipboard", GUILayout.Width(160)))
                    {
                        EditorGUIUtility.systemCopyBuffer = _consoleBuffer ?? string.Empty; // plain text, no colors
                    }

                    GUILayout.FlexibleSpace();
                }
            }
        }

        void Log(string line)
        {
            if (string.IsNullOrEmpty(_consoleBuffer) || _consoleBuffer == kWelcome)
                _consoleBuffer = line;
            else
                _consoleBuffer += "\n" + line;

            if (_consoleBuffer.Length > 8000)
                _consoleBuffer = _consoleBuffer.Substring(_consoleBuffer.Length - 8000);

            Repaint();
        }

        // helpers

        void DrawHeaderBar(string title)
        {
            const float h = 44f;
            var rect = EditorGUILayout.GetControlRect(false, h);
            var bg = EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.12f, 0.12f, 1f)
                : new Color(0.90f, 0.90f, 0.92f, 1f);
            EditorGUI.DrawRect(rect, bg);

            GUI.Label(rect, title, _hdrTitleStyle);

            var div = new Rect(rect.x, rect.yMax, rect.width, 1f);
            var divCol = EditorGUIUtility.isProSkin ? new Color(1, 1, 1, 0.06f) : new Color(0, 0, 0, 0.12f);
            EditorGUI.DrawRect(div, divCol);
        }

        void Footer()
        {
            var rect = EditorGUILayout.GetControlRect(false, 1f);
            var c = new Color(0, 0, 0, 0.1f);
            EditorGUI.DrawRect(rect, c);
        }

        void EnsureStyles()
        {
            if (_hdrTitleStyle != null && _sectionTitleStyle != null && _cardStyle != null && _consoleTextStyle != null && _consoleContainerStyle != null)
                return;

            _hdrTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = EditorGUIUtility.isProSkin
                    ? new Color(0.92f, 0.93f, 0.98f, 1f)
                    : new Color(0.12f, 0.15f, 0.25f, 1f) }
            };

            _sectionTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };

            _cardStyle = new GUIStyle("HelpBox")
            {
                padding = new RectOffset(12, 12, 10, 10),
                margin = new RectOffset(0, 0, 10, 10)
            };

            _consoleContainerStyle = new GUIStyle
            {
                padding = new RectOffset(8, 8, 8, 8),
                margin = new RectOffset(0, 0, 0, 0),
                normal = { background = Texture2D.whiteTexture } // white body
            };

            _consoleTextStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = Color.black } // base color; we override per-line
            };
        }

    }
}
#endif
