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

The repository is private, so whoever installs it needs access to
`repo.billbert.co`.

As a submodule, if you want `git pull` to bring updates:

```bash
git submodule add git@repo.billbert.co:yalt/DebugLogKit.git addons/DebugLogKit
```

Or copy the folder into `res://addons/DebugLogKit/`. There is no build step and no
dependencies, so a plain copy works exactly as well and is easier to edit in
place — which the porting caveats below assume you may want to.

If you already committed the folder inline, `git rm -r --cached addons/DebugLogKit`
first; `git submodule add` refuses a path that is already in the index.

## Setup in a new project

1. Drop this folder at `res://addons/DebugLogKit/` (clone or copy).
2. **Register the autoload** (Project Settings → Autoload), pointing directly
   at the script — there is no manager scene:
   ```
   DebugLogger = "*res://addons/DebugLogKit/DebugLogger.cs"
   ```
3. **Enable the plugin** (Project Settings → Plugins) — it will be listed as
   **DebugLogKit**. This module's editor dock is not optional plumbing, it's
   how `res://addons/DebugLogKit/plugin.cfg` gets loaded:
   ```ini
   [editor_plugins]
   enabled=PackedStringArray("res://addons/DebugLogKit/plugin.cfg")
   ```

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

