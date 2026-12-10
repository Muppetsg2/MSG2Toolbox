# MSG2 Toolbox

A collection of small Unity Editor utilities. Editor-only: nothing from this package ends up in your builds.

## Installation

*Window → Package Manager → + → Add package from git URL…*

```
https://github.com/Muppetsg2/MSG2Toolbox.git
```

To pin a version, add its tag: `https://github.com/Muppetsg2/MSG2Toolbox.git#v1.0.1`.

Requirements: Unity **2021.3+**, and Git installed and available on your `PATH`.

## Tools

### Scene Switcher `v2.0.0`

A Scene View overlay for switching scenes quickly, with multi-scene editing support.

To show it, press `` ` `` (backtick) in the Scene View, or right-click the Scene View toolbar → **Overlays** →
**Scene Switcher**.

| Element | What it does |
|---|---|
| Previous / Next | Steps to the previous / next scene in the list (wraps around); the tooltip names the target scene |
| Scene dropdown | Shows the active scene (`+N` = other loaded scenes) and lists the scenes to switch to; **Load Additively** opens or closes a scene alongside the active one |
| Auto Play toggle | Enters Play Mode right after switching scene |
| Show All toggle | Lists **all** scenes in `Assets` (in submenus by folder) instead of the enabled scenes from *Build Settings* |
| Keep Scenes toggle | On (default): switching replaces only the active scene and keeps the other loaded scenes open. Off: the selected scene opens alone |

Unsaved changes trigger the usual *Save / Don't Save / Cancel* dialog; Cancel keeps the current scene.
Switching is disabled during Play Mode. Toggle states are stored per project and per user in `UserSettings/`.

## Versioning

- **Package** (`package.json`, git tags):
  - **major**: a tool is removed or renamed, the minimum Unity version goes up, or the package, assembly or
    namespace name changes;
  - **minor**: a new tool is added;
  - **patch**: existing tools change.
- **Each tool** has its own version, shown next to its name above, that follows
  [Semantic Versioning](https://semver.org/). A major bump means a breaking change to that tool.

See the [changelog](CHANGELOG.md) for both.

## License

MSG2 Toolbox is released under the [MIT License](LICENSE), © 2026 Muppetsg2.

You may use it in personal and commercial projects, and modify and redistribute it, as long as you keep the
copyright notice and the license text with every copy. The software is provided "as is", without warranty of any kind.
