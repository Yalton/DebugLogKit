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

## Shipping as a submodule

```bash
# from a copy of just the addons/DebugLogKit contents
git init && git add . && git commit -m "DebugLogKit addon"
git remote add origin <your-remote-url>
git push -u origin main

# in the consuming project
git rm -r addons/DebugLogKit        # if it was committed inline first
git submodule add <your-remote-url> addons/DebugLogKit
```
