// The #if is redundant inside an Editor-only assembly (see MSG2.Toolbox.Editor.asmdef), but it keeps the file safe
// if someone copies it into a non-Editor folder of their Assets.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MSG2.Toolbox.SceneSwitcher
{
    /// <summary>Scene list, settings and scene opening shared by all Scene Switcher toolbar elements.</summary>
    [InitializeOnLoad]
    public static class EditorSceneSwitcher
    {
        /// <summary>
        /// Version of the Scene Switcher tool itself. It follows Semantic Versioning and is separate from the
        /// MSG2 Toolbox package version (see CHANGELOG.md). Bump it together with the CHANGELOG entry.
        /// </summary>
        public static string Version => "2.0.0";

        // Stored per project and per user (UserSettings/EditorUserSettings.asset), so they survive domain reloads
        // and editor restarts instead of resetting to false after every compilation.
        private const string AutoEnterPlaymodeKey = "MSG2.SceneSwitcher.AutoEnterPlaymode";
        private const string ShowAllScenesKey = "MSG2.SceneSwitcher.ShowAllScenes";
        private const string KeepOtherLoadedScenesKey = "MSG2.SceneSwitcher.KeepOtherLoadedScenes";

        private static List<string> _cachedPaths;

        /// <summary>Raised when a setting changes, so toggles in other Scene Views stay in sync.</summary>
        public static event Action SettingsChanged;

        /// <summary>Raised when the cached scene list may have changed.</summary>
        public static event Action SceneListChanged;

        static EditorSceneSwitcher()
        {
            EditorApplication.projectChanged += InvalidateCache;
            EditorBuildSettings.sceneListChanged += InvalidateCache;
        }

        public static bool AutoEnterPlaymode
        {
            get => EditorUserSettings.GetConfigValue(AutoEnterPlaymodeKey) == "1";
            set => SetSetting(AutoEnterPlaymodeKey, value);
        }

        public static bool ShowAllScenes
        {
            get => EditorUserSettings.GetConfigValue(ShowAllScenesKey) == "1";
            set
            {
                EditorUserSettings.SetConfigValue(ShowAllScenesKey, value ? "1" : "0");
                _cachedPaths = null;
                SettingsChanged?.Invoke();
                SceneListChanged?.Invoke();
            }
        }

        /// <summary>
        /// Multi-scene editing (toolbar toggle): when true (the default), switching scene replaces only the active scene and leaves
        /// every other loaded scene open. When false, switching opens the target alone (OpenSceneMode.Single).
        /// </summary>
        public static bool KeepOtherLoadedScenes
        {
            get => EditorUserSettings.GetConfigValue(KeepOtherLoadedScenesKey) != "0";
            set => SetSetting(KeepOtherLoadedScenesKey, value);
        }

        private static void SetSetting(string key, bool value)
        {
            EditorUserSettings.SetConfigValue(key, value ? "1" : "0");
            SettingsChanged?.Invoke();
        }

        private static void InvalidateCache()
        {
            _cachedPaths = null;
            SceneListChanged?.Invoke();
        }

        /// <summary>
        /// Returns a cached, deduplicated list of scene paths, rebuilding it only when project assets,
        /// Build Settings, or the ShowAllScenes toggle change.
        /// </summary>
        public static IReadOnlyList<string> GetScenePaths()
        {
            if (_cachedPaths != null)
                return _cachedPaths;

            var paths = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (ShowAllScenes)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(path) && seen.Add(path))
                        paths.Add(path);
                }

                paths.Sort(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                foreach (var buildScene in EditorBuildSettings.scenes)
                {
                    // Build Settings can still list scenes that were deleted, moved, or added more than once.
                    if (buildScene.enabled
                        && !string.IsNullOrEmpty(buildScene.path)
                        && seen.Add(buildScene.path)
                        && AssetDatabase.LoadAssetAtPath<SceneAsset>(buildScene.path) != null)
                    {
                        paths.Add(buildScene.path);
                    }
                }
            }

            _cachedPaths = paths;
            return _cachedPaths;
        }

        /// <summary>Finds a scene that is in the Hierarchy (loaded or unloaded) by its asset path.</summary>
        public static Scene FindSceneInHierarchy(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath))
                return default;

            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase))
                    return scene;
            }

            return default;
        }

        /// <summary>Paths of all loaded scenes that are saved as assets (untitled scenes have no path).</summary>
        public static HashSet<string> GetLoadedScenePaths()
        {
            var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && !string.IsNullOrEmpty(scene.path))
                    loaded.Add(scene.path);
            }

            return loaded;
        }

        /// <summary>Number of loaded scenes, untitled ones included (unloaded scenes in the Hierarchy are skipped).</summary>
        public static int LoadedSceneCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < SceneManager.sceneCount; i++)
                {
                    if (SceneManager.GetSceneAt(i).isLoaded)
                        count++;
                }

                return count;
            }
        }

        /// <summary>
        /// The list the Previous/Next buttons walk through. When other loaded scenes are kept, the scenes loaded
        /// next to the active one are skipped: stepping onto e.g. a loaded "Core" scene would make the next step
        /// close it.
        /// </summary>
        private static List<string> GetSteppingPaths(string activePath)
        {
            var all = GetScenePaths();
            var result = new List<string>(all.Count);

            if (!KeepOtherLoadedScenes)
            {
                result.AddRange(all);
                return result;
            }

            var loaded = GetLoadedScenePaths();
            foreach (var path in all)
            {
                if (!loaded.Contains(path) || string.Equals(path, activePath, StringComparison.OrdinalIgnoreCase))
                    result.Add(path);
            }

            return result;
        }

        /// <summary>
        /// Resolves the target scene path for stepping forward (+1) or backward (-1), wrapping around the list.
        /// Returns null when stepping is not possible or would reopen the already active scene.
        /// </summary>
        public static string GetAdjacentScenePath(int offset)
        {
            var activePath = SceneManager.GetActiveScene().path;
            var paths = GetSteppingPaths(activePath);
            if (paths.Count == 0)
                return null;

            var currentIndex = -1;
            for (var i = 0; i < paths.Count; i++)
            {
                if (string.Equals(paths[i], activePath, StringComparison.OrdinalIgnoreCase))
                {
                    currentIndex = i;
                    break;
                }
            }

            int targetIndex;
            if (currentIndex < 0)
            {
                // Active scene is not in the current list (e.g. an untitled scene or excluded from Build Settings):
                // jump to the start when going forward, or the end when going backward.
                targetIndex = offset >= 0 ? 0 : paths.Count - 1;
            }
            else
            {
                if (paths.Count < 2)
                    return null;

                targetIndex = (currentIndex + offset) % paths.Count;
                if (targetIndex < 0)
                    targetIndex += paths.Count;
            }

            var targetPath = paths[targetIndex];
            return string.Equals(targetPath, activePath, StringComparison.OrdinalIgnoreCase) ? null : targetPath;
        }

        public static void StepScene(int offset)
        {
            var targetPath = GetAdjacentScenePath(offset);
            if (!string.IsNullOrEmpty(targetPath))
                OpenScene(targetPath);
        }

        /// <summary>Makes the scene the active one, opening it according to <see cref="KeepOtherLoadedScenes"/>.</summary>
        public static void OpenScene(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath) || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            // Already active: nothing to do. Reopening it in Single mode would also close every additive scene.
            var active = SceneManager.GetActiveScene();
            if (string.Equals(active.path, scenePath, StringComparison.OrdinalIgnoreCase))
                return;

            var switched = KeepOtherLoadedScenes
                ? ReplaceActiveScene(scenePath, active)
                : OpenSceneAlone(scenePath);

            // Don't enter Play Mode when the user cancelled or the scene failed to open.
            if (switched && AutoEnterPlaymode)
                EditorApplication.EnterPlaymode();
        }

        private static bool OpenSceneAlone(string scenePath)
        {
            // The user pressed Cancel in the "save changes?" dialog: don't open the scene.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single).IsValid();
        }

        private static bool ReplaceActiveScene(string scenePath, Scene active)
        {
            var target = FindSceneInHierarchy(scenePath);

            // Already loaded next to the active scene: just make it active, nothing gets closed or reloaded.
            if (target.IsValid() && target.isLoaded)
                return SceneManager.SetActiveScene(target);

            // Only the active scene is closed, so only it needs the "save changes?" prompt.
            if (active.isDirty && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] { active }))
                return false;

            // A scene that sits unloaded in the Hierarchy gets loaded in place; a new one is added at the end.
            var wasInHierarchy = target.IsValid();
            var opened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            if (!opened.IsValid())
                return false;

            // Keep the Hierarchy order: the new scene takes the replaced scene's place.
            if (!wasInHierarchy)
                EditorSceneManager.MoveSceneBefore(opened, active);

            SceneManager.SetActiveScene(opened);
            EditorSceneManager.CloseScene(active, true);
            return true;
        }

        /// <summary>Loads the scene additively, or closes it when it is already loaded.</summary>
        public static void ToggleSceneLoaded(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath) || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var scene = FindSceneInHierarchy(scenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                // Unity can't close the last loaded scene.
                if (LoadedSceneCount <= 1)
                    return;

                if (scene.isDirty && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] { scene }))
                    return;

                EditorSceneManager.CloseScene(scene, true);
            }
            else
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            }
        }
    }

    /// <summary>
    /// Subscribes a toolbar element to every event after which the scene state it shows may be stale, while the
    /// element is attached to a panel. A single scene switch raises several of these events (closed, opened, active
    /// changed...), and sceneClosed fires before the scene is actually gone, so the refreshes are coalesced into one
    /// that runs on the next editor tick. Play Mode changes refresh immediately so buttons disable right away.
    /// </summary>
    internal sealed class SceneStateWatcher
    {
        private readonly VisualElement _owner;
        private readonly Action _refresh;
        private bool _queued;

        public SceneStateWatcher(VisualElement owner, Action refresh)
        {
            _owner = owner;
            _refresh = refresh;

            owner.RegisterCallback<AttachToPanelEvent>(_ => Subscribe());
            owner.RegisterCallback<DetachFromPanelEvent>(_ => Unsubscribe());
        }

        private void Subscribe()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneSwitcher.SceneListChanged += Queue;                            // also: active scene renamed / moved
            EditorSceneSwitcher.SettingsChanged += Queue;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;  // open, Set Active Scene, close
            SceneManager.activeSceneChanged += OnActiveSceneChanged;                  // SceneManager.LoadScene in Play Mode
            EditorSceneManager.sceneOpened += OnSceneOpened;                          // single and additive
            EditorSceneManager.sceneClosed += OnSceneClosed;                          // remove / unload from Hierarchy
            EditorSceneManager.newSceneCreated += OnNewSceneCreated;                  // File > New Scene
            EditorSceneManager.sceneSaved += OnSceneSaved;                            // "Untitled" saved as ...

            _refresh();
        }

        private void Unsubscribe()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorSceneSwitcher.SceneListChanged -= Queue;
            EditorSceneSwitcher.SettingsChanged -= Queue;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorSceneManager.newSceneCreated -= OnNewSceneCreated;
            EditorSceneManager.sceneSaved -= OnSceneSaved;
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state) => _refresh();
        private void OnActiveSceneChanged(Scene previous, Scene current) => Queue();
        private void OnSceneOpened(Scene scene, OpenSceneMode mode) => Queue();
        private void OnSceneClosed(Scene scene) => Queue();
        private void OnNewSceneCreated(Scene scene, NewSceneSetup setup, NewSceneMode mode) => Queue();
        private void OnSceneSaved(Scene scene) => Queue();

        private void Queue()
        {
            if (_queued)
                return;

            _queued = true;
            EditorApplication.delayCall += Flush;
        }

        private void Flush()
        {
            _queued = false;
            if (_owner.panel != null)
                _refresh();
        }
    }

    [Icon("d_SceneAsset Icon")]
    [Overlay(typeof(SceneView), OverlayID, "Scene Switcher")]
    public class SceneSwitcherToolbarOverlay : ToolbarOverlay
    {
        public const string OverlayID = "msg2-scene-switcher-overlay";

        private SceneSwitcherToolbarOverlay() : base(
            PreviousSceneButton.ID,
            SceneDropdown.ID,
            NextSceneButton.ID,
            AutoEnterPlayModeToggle.ID,
            ShowAllScenesToggle.ID,
            KeepOtherLoadedScenesToggle.ID
        )
        {
        }
    }

    public abstract class StepSceneButton : EditorToolbarButton
    {
        private readonly int _offset;
        private readonly string _baseTooltip;
        protected StepSceneButton(int offset, string baseTooltip, string iconName)
        {
            _offset = offset;
            _baseTooltip = baseTooltip;

            // Icon names without the "d_" prefix: Unity picks the dark-skin variant itself.
            var content = EditorGUIUtility.TrTextContentWithIcon(string.Empty, baseTooltip, iconName);
            tooltip = content.tooltip;
            icon = content.image as Texture2D;

            clicked += () => EditorSceneSwitcher.StepScene(_offset);

            // The watcher lives as long as this element: the element's callbacks hold it.
            _ = new SceneStateWatcher(this, RefreshState);
        }

        private void RefreshState()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SetEnabled(false);
                tooltip = _baseTooltip;
                return;
            }

            var targetPath = EditorSceneSwitcher.GetAdjacentScenePath(_offset);
            var canStep = !string.IsNullOrEmpty(targetPath);

            SetEnabled(canStep);
            tooltip = canStep
                ? $"{_baseTooltip} ({Path.GetFileNameWithoutExtension(targetPath)})"
                : _baseTooltip;
        }
    }

    [EditorToolbarElement(ID, typeof(SceneView))]
    public class PreviousSceneButton : StepSceneButton
    {
        public const string ID = SceneSwitcherToolbarOverlay.OverlayID + "/previous-scene-button";

        public PreviousSceneButton() : base(-1, "Previous scene", "tab_prev")
        {
        }
    }

    [EditorToolbarElement(ID, typeof(SceneView))]
    public class NextSceneButton : StepSceneButton
    {
        public const string ID = SceneSwitcherToolbarOverlay.OverlayID + "/next-scene-button";

        public NextSceneButton() : base(1, "Next scene", "tab_next")
        {
        }
    }

    [EditorToolbarElement(ID, typeof(SceneView))]
    public class SceneDropdown : EditorToolbarDropdown
    {
        public const string ID = SceneSwitcherToolbarOverlay.OverlayID + "/scene-dropdown";

        private const string Tooltip = "Switch scene.";
        private const string AdditiveMenuRoot = "Load Additively/";

        public SceneDropdown()
        {
            var content = EditorGUIUtility.TrTextContentWithIcon(string.Empty, Tooltip, "SceneAsset Icon");
            tooltip = content.tooltip;
            icon = content.image as Texture2D;

            // Look the label up by type instead of by child index, which depends on Unity's internal layout.
            // The query also matches the root, and the dropdown itself derives from TextElement, so skip it.
            var label = this.Query<TextElement>().Where(e => e != this).First();
            if (label != null)
            {
                label.style.paddingLeft = 5;
                label.style.paddingRight = 5;
            }

            RefreshState();

            clicked += ShowMenu;

            // The watcher lives as long as this element: the element's callbacks hold it.
            _ = new SceneStateWatcher(this, RefreshState);
        }

        private void RefreshState()
        {
            // The element can be created while already in Play Mode (e.g. the overlay is shown during Play).
            SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);

            // Always show the *active* scene; the other loaded scenes are summed up as "+N".
            var active = SceneManager.GetActiveScene();
            var activeName = string.IsNullOrEmpty(active.name) ? "Untitled" : active.name;

            var others = new List<string>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene != active)
                    others.Add(string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name);
            }

            text = others.Count == 0 ? activeName : $"{activeName} +{others.Count}";
            tooltip = others.Count == 0 ? Tooltip : $"{Tooltip}\nAlso loaded: {string.Join(", ", others)}";
        }

        private void ShowMenu()
        {
            var showAll = EditorSceneSwitcher.ShowAllScenes;
            var paths = EditorSceneSwitcher.GetScenePaths();
            var labels = BuildLabels(paths, showAll);
            var activePath = SceneManager.GetActiveScene().path;
            var loaded = EditorSceneSwitcher.GetLoadedScenePaths();
            var canClose = EditorSceneSwitcher.LoadedSceneCount > 1;

            var menu = new GenericMenu();

            if (paths.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent(showAll
                    ? "No scenes in Assets"
                    : "No enabled scenes in Build Settings"));
            }

            for (var i = 0; i < paths.Count; i++)
            {
                var scenePath = paths[i];
                // Compare paths, not names: two scenes can share a name in different folders.
                menu.AddItem(new GUIContent(labels[i]),
                    string.Equals(scenePath, activePath, StringComparison.OrdinalIgnoreCase),
                    () => EditorSceneSwitcher.OpenScene(scenePath));
            }

            // Multi-scene editing: checked = loaded. Click loads the scene additively, or closes it if loaded.
            if (paths.Count > 0)
            {
                menu.AddSeparator(string.Empty);

                for (var i = 0; i < paths.Count; i++)
                {
                    var scenePath = paths[i];
                    var isLoaded = loaded.Contains(scenePath);
                    var itemContent = new GUIContent(AdditiveMenuRoot + labels[i]);

                    if (isLoaded && !canClose)
                        menu.AddDisabledItem(itemContent, true);
                    else
                        menu.AddItem(itemContent, isLoaded, () => EditorSceneSwitcher.ToggleSceneLoaded(scenePath));
                }
            }

            menu.DropDown(worldBound);
        }

        /// <summary>
        /// "All scenes": the folder structure becomes submenus (GenericMenu splits on '/').
        /// Build Settings: plain names, with the folder appended when two scenes share a name.
        /// Every label is then escaped so GenericMenu shows it exactly as written.
        /// </summary>
        private static List<string> BuildLabels(IReadOnlyList<string> paths, bool useFolders)
        {
            var labels = useFolders ? BuildFolderLabels(paths) : BuildNameLabels(paths);

            for (var i = 0; i < labels.Count; i++)
                labels[i] = EscapeMenuShortcuts(labels[i]);

            return labels;
        }

        private static List<string> BuildFolderLabels(IReadOnlyList<string> paths)
        {
            const string assetsPrefix = "Assets/";

            var labels = new List<string>(paths.Count);
            foreach (var path in paths)
            {
                var label = path.StartsWith(assetsPrefix, StringComparison.Ordinal)
                    ? path.Substring(assetsPrefix.Length)
                    : path;
                labels.Add(Path.ChangeExtension(label, null));
            }

            // GenericMenu can't hold an item and a submenu with the same name: "Levels" (Assets/Levels.unity) next to
            // "Levels/Level1" (Assets/Levels/Level1.unity) would hide one of them. Such scenes keep their extension,
            // so the menu shows "Levels.unity" next to the "Levels" submenu.
            var submenus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var label in labels)
            {
                for (var slash = label.IndexOf('/'); slash >= 0; slash = label.IndexOf('/', slash + 1))
                    submenus.Add(label.Substring(0, slash));
            }

            for (var i = 0; i < labels.Count; i++)
            {
                if (submenus.Contains(labels[i]))
                    labels[i] += Path.GetExtension(paths[i]);
            }

            return labels;
        }

        private static List<string> BuildNameLabels(IReadOnlyList<string> paths)
        {
            var nameCounts = new Dictionary<string, int>();
            foreach (var path in paths)
            {
                var name = Path.GetFileNameWithoutExtension(path);
                nameCounts[name] = nameCounts.TryGetValue(name, out var count) ? count + 1 : 1;
            }

            var labels = new List<string>(paths.Count);
            foreach (var path in paths)
            {
                var name = Path.GetFileNameWithoutExtension(path);
                if (nameCounts[name] > 1)
                {
                    // U+2215 (division slash) looks like '/' but doesn't create a submenu.
                    var folder = (Path.GetDirectoryName(path) ?? string.Empty).Replace('\\', '/').Replace('/', '∕');
                    labels.Add($"{name}  ({folder})");
                }
                else
                {
                    labels.Add(name);
                }
            }

            return labels;
        }

        // GenericMenu, like [MenuItem], reads a trailing " %x", " #x", " &x", " ^x" or " _x" as a keyboard shortcut
        // and hides it, so a scene called "Boss #2" would show as "Boss". A shortcut only counts after a regular
        // space, so a no-break space (U+00A0) in its place keeps the text looking exactly as written.
        private static string EscapeMenuShortcuts(string label)
        {
            const string shortcutChars = "%#&^_";

            var chars = label.ToCharArray();
            for (var i = 0; i < chars.Length - 1; i++)
            {
                if (chars[i] == ' ' && shortcutChars.IndexOf(chars[i + 1]) >= 0)
                    chars[i] = ' ';
            }

            return new string(chars);
        }
    }

    [EditorToolbarElement(ID, typeof(SceneView))]
    public class AutoEnterPlayModeToggle : EditorToolbarToggle
    {
        public const string ID = SceneSwitcherToolbarOverlay.OverlayID + "/auto-enter-playmode-toggle";

        private const string Tooltip = "Auto enter Play Mode after switching scene.";

        public AutoEnterPlayModeToggle()
        {
            var content = EditorGUIUtility.TrTextContentWithIcon(string.Empty, Tooltip, "preAudioAutoPlayOff");
            tooltip = content.tooltip;
            icon = content.image as Texture2D;

            SetValueWithoutNotify(EditorSceneSwitcher.AutoEnterPlaymode);
            this.RegisterValueChangedCallback(evt => EditorSceneSwitcher.AutoEnterPlaymode = evt.newValue);

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                EditorSceneSwitcher.SettingsChanged += Sync;
                Sync();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => EditorSceneSwitcher.SettingsChanged -= Sync);
        }

        private void Sync() => SetValueWithoutNotify(EditorSceneSwitcher.AutoEnterPlaymode);
    }

    [EditorToolbarElement(ID, typeof(SceneView))]
    public class ShowAllScenesToggle : EditorToolbarToggle
    {
        public const string ID = SceneSwitcherToolbarOverlay.OverlayID + "/show-all-scenes-toggle";

        private const string Tooltip =
            "Show all scenes. Click to toggle visibility of scenes not added to Build Settings.";

        public ShowAllScenesToggle()
        {
            tooltip = Tooltip;
            Sync();

            this.RegisterValueChangedCallback(evt => EditorSceneSwitcher.ShowAllScenes = evt.newValue);

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                EditorSceneSwitcher.SettingsChanged += Sync;
                Sync();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => EditorSceneSwitcher.SettingsChanged -= Sync);
        }

        private void Sync()
        {
            var showAll = EditorSceneSwitcher.ShowAllScenes;
            SetValueWithoutNotify(showAll);

            var content = EditorGUIUtility.TrTextContentWithIcon(string.Empty, Tooltip,
                showAll ? "scenevis_visible_hover" : "scenevis_hidden_hover");
            icon = content.image as Texture2D;
        }
    }

    [EditorToolbarElement(ID, typeof(SceneView))]
    public class KeepOtherLoadedScenesToggle : EditorToolbarToggle
    {
        public const string ID = SceneSwitcherToolbarOverlay.OverlayID + "/keep-other-loaded-scenes-toggle";

        private const string Tooltip =
            "Keep other loaded scenes when switching.\n" +
            "On: only the active scene is replaced, the other loaded scenes stay open.\n" +
            "Off: the selected scene opens alone and all other scenes are closed.";

        private const string OnIconName = "Linked";
        private const string OffIconName = "Unlinked";
        private const string FallbackText = "Keep";

        public KeepOtherLoadedScenesToggle()
        {
            tooltip = Tooltip;
            Sync();

            this.RegisterValueChangedCallback(evt => EditorSceneSwitcher.KeepOtherLoadedScenes = evt.newValue);

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                EditorSceneSwitcher.SettingsChanged += Sync;
                Sync();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => EditorSceneSwitcher.SettingsChanged -= Sync);
        }

        private void Sync()
        {
            var keep = EditorSceneSwitcher.KeepOtherLoadedScenes;
            SetValueWithoutNotify(keep);

            // If this Unity version has no such built-in icon, show a short text label instead of an empty button.
            var image = FindIcon(keep ? OnIconName : OffIconName);
            icon = image;
            text = image == null ? FallbackText : string.Empty;
        }

        // FindTexture returns null for a missing icon instead of logging an error, unlike the *IconContent helpers.
        private static Texture2D FindIcon(string iconName)
        {
            Texture2D texture = null;
            if (EditorGUIUtility.isProSkin)
                texture = EditorGUIUtility.FindTexture("d_" + iconName);

            return texture != null ? texture : EditorGUIUtility.FindTexture(iconName);
        }
    }
}
#endif
