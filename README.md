# DebugLogKit (Godot C# addon)

A lightweight, per-module debug logging system for Godot 4 / C#. Code registers
named "modules" and logs through them; each module can be toggled on/off
independently, and toggles persist to `user://debug_modules/` (hot-reloaded once
a second in non-dev builds). Ships with an editor dock for flipping modules
without running the game.

## Files

| File | Role |
|------|------|
| `DebugLogger.cs` | Autoload singleton (script-first, no `.tscn`). The logging API. |
| `ModuleDebugConfig.cs` | `[GlobalClass]` `Resource` storing one module's persisted state. |
| `DebugManagerPlugin.cs` | `[Tool]` editor plugin that mounts the dock. |
| `DebugManagerUI.cs` / `debug_manager_ui.tscn` | The editor dock UI. |
| `plugin.cfg` | Editor plugin descriptor; lists as **DebugLogKit** in Godot's Plugins panel. |

Everything is under the `DebugLogKit` namespace. Unlike the other portable
modules in this library, this one contains an `EditorPlugin`, so it **must**
be installed at exactly `res://addons/DebugLogKit/` — see Porting caveats.

## Install

```bash
git submodule add -b stitchability git@repo.billbert.co:yalt/DebugLogKit.git addons/DebugLogKit
```

## Wiring

Register the autoload in `project.godot`:

```ini
[autoload]
DebugLogger="*res://addons/DebugLogKit/DebugLogger.cs"
```

Then use it:

```csharp
using Godot;
using DebugLogKit;

public partial class Main : Node
{
    private const string MODULE_NAME = "MySystem";

    public override void _Ready()
    {
        DebugLogger.Instance.RegisterModule(MODULE_NAME, defaultEnabled: false);  // autoload prints "[DebugLogKit] live"
        DebugLogger.Instance.Debug(MODULE_NAME, "started");
    }
}
```

Running the game prints `[DebugLogKit] live` once.

Optional editor dock: also enable the plugin (Project Settings → Plugins →
**DebugLogKit**), which loads `res://addons/DebugLogKit/plugin.cfg`. The kit must
be installed at exactly `res://addons/DebugLogKit/`.

## Usage

In a node's `_Ready()`:
```csharp
using DebugLogKit;

private const string MODULE_NAME = "MySystem";

public override void _Ready()
{
    DebugLogger.Instance.RegisterModule(MODULE_NAME, defaultEnabled: false);
}
```
Then anywhere:
```csharp
DebugLogger.Instance.Debug(MODULE_NAME, "something happened");
DebugLogger.Instance.Warning(MODULE_NAME, "careful");
DebugLogger.Instance.Error(MODULE_NAME, "broke");
```
In dev builds (`OS.HasFeature("dev")`) all modules are force-enabled.

## Porting caveats

The former hard dependency on the DebugDraw3D addon is gone; `DebugEnabled`
now emits `DebugEnabledChanged(bool)` and a host project wires its own sync if
it wants one:
```csharp
DebugLogger.Instance.DebugEnabledChanged += on => DebugDraw3D.DebugEnabled = on;
```
This module contains an EditorPlugin, so unlike the other modules it must be
installed at `res://addons/DebugLogKit/` exactly. Namespacing
`ModuleDebugConfig` invalidates `.tres` toggle files written by pre-rename
builds — toggles reset once, then persist normally. Writes
`user://debug_modules/`. Force-enables all modules when
`OS.HasFeature("dev")`.

