# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Versioning:
- **Package** (headings below, `package.json`, git tags):
  - **major**: a tool is removed or renamed, the minimum Unity version goes up, or the package, assembly or
    namespace name changes;
  - **minor**: a new tool is added;
  - **patch**: existing tools change.
- **Tools** are versioned separately with [Semantic Versioning](https://semver.org/). Each entry lists the tool
  versions it ships; a major tool version marks breaking changes, listed under **Breaking**.

## [1.0.1] - 2026-12-10

Tools: **Scene Switcher 2.0.0** (was 1.0.0)

### Breaking
- **Scene Switcher**: `EditorSceneSwitcher.GetScenePaths()` returns `IReadOnlyList<string>` instead of
  `List<string>`; the list is cached and shared, so copy it before changing it.
- **Scene Switcher**: `EditorSceneSwitcher.OpenScene()` and the toolbar keep the other loaded scenes by default,
  replacing only the active scene. Set `EditorSceneSwitcher.KeepOtherLoadedScenes = false` (or turn off the
  *Keep other loaded scenes* toggle) to get the 1.0.0 behaviour, where the selected scene opens alone.

### Added
- **Scene Switcher**: *Previous* / *Next* buttons that step through the scene list (wrapping around). The tooltip
  names the target scene; the buttons are disabled when there is nowhere to go and during Play Mode.
- **Scene Switcher**: multi-scene editing support:
  - *Keep other loaded scenes* toggle (on by default): switching replaces only the active scene and puts the new
    scene in the replaced one's place in the Hierarchy.
  - *Load Additively* submenu in the dropdown: checked = loaded; click to load a scene additively or to close it
    (the last loaded scene can't be closed).
  - The dropdown label shows other loaded scenes as `+N`, and its tooltip lists them.
- **Scene Switcher**: `EditorSceneSwitcher.Version`, the tool's own version.

### Changed
- **Scene Switcher**: when only the active scene is replaced, only that scene is offered for saving.
- **Scene Switcher**: selecting a scene that is already loaded makes it active instead of reloading it.
  *Previous* / *Next* skip scenes loaded next to the active one.
- **Scene Switcher**: the scene list is cached and rebuilt only when project assets, Build Settings or the
  *Show all scenes* toggle change. Duplicate entries are filtered out.

### Fixed
- **Scene Switcher**: selecting the already active scene reopened it and closed all additively loaded scenes.
- **Scene Switcher**: Play Mode was entered even when opening the scene failed.
- **Scene Switcher**: toolbar elements didn't refresh after a scene was closed or unloaded in the Hierarchy.
- **Scene Switcher**: scene names ending in ` #x`, ` %x`, ` &x`, ` ^x` or ` _x` (e.g. `Boss #2`) were read as menu
  keyboard shortcuts and shown cut off.
- **Scene Switcher**: in *Show all scenes*, a scene with the same name as a sibling folder (`Levels.unity` next to
  `Levels/`) hid one of the two entries; such a scene is now listed as `Levels.unity`.
- **Scene Switcher**: the light editor skin got dark-skin icons.
- **Scene Switcher**: the dropdown's padding was applied to the whole button instead of its label.

## [1.0.0] - 2026-11-25

Tools: **Scene Switcher 1.0.0**

### Added
- **Scene Switcher**: Scene View toolbar overlay with a scene dropdown (Build Settings or all scenes in `Assets`),
  an *Auto enter Play Mode* toggle and a *Show all scenes* toggle. Settings are saved per project.

[1.0.1]: https://github.com/Muppetsg2/MSG2Toolbox/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/Muppetsg2/MSG2Toolbox/releases/tag/v1.0.0
