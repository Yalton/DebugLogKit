using Godot;
using System.Collections.Generic;
using System.Linq;

namespace DebugLogKit;

public partial class DebugLogger : Node
{
	private static bool _liveMarkerPrinted;
	[Signal]
	public delegate void DebugEnabledChangedEventHandler(bool enabled);

	private bool _debugEnabled;

	[Export]
	public bool DebugEnabled
	{
		get => _debugEnabled;
		set
		{
			if (_debugEnabled == value) return;
			_debugEnabled = value;
			EmitSignal(SignalName.DebugEnabledChanged, value);
		}
	}

	[Export] public bool DisableFileWriting { get; set; } = false;
	private static DebugLogger _instance;
	public static DebugLogger Instance => _instance;
	private const string MODULE_CONFIG_PATH = "user://debug_modules/";

	private Dictionary<string, bool> registeredModules = new Dictionary<string, bool>();
	private Dictionary<string, ModuleDebugConfig> moduleConfigs = new Dictionary<string, ModuleDebugConfig>();

	public enum LogLevel
	{
		Info,
		Warning,
		ErrorLevel,
		Debug
	}

	public override void _ExitTree()
	{
		// Clear the static on teardown so a scene reload cannot leave Instance
		// pointing at a freed object. Guarded so a second live instance does not
		// null out the one that is actually current.
		if (_instance == this) _instance = null;
	}

	public override void _Ready()
	{
		if (!_liveMarkerPrinted)
		{
			_liveMarkerPrinted = true;
			GD.Print("[DebugLogKit] live");
		}
		_instance = this;

		// Dev preset force-enables global debug + every module regardless of the
		// scene/inspector value or per-module user:// configs. The "dev" feature
		// is set on the Dev Build export preset's custom_features.
		if (OS.HasFeature("dev"))
		{
			DebugEnabled = true;
		}

		if (!DisableFileWriting)
		{
			using var dir = DirAccess.Open("user://");
			if (!dir.DirExists(MODULE_CONFIG_PATH))
			{
				dir.MakeDir(MODULE_CONFIG_PATH);
			}
		}

		// Poll .tres configs so toggles made in the editor plugin panel propagate to the running game.
		// Skipped in dev builds — RegisterModule already force-enables everything; reloading from disk
		// would just re-disable modules based on whatever was last persisted in a non-dev run.
		if (!DisableFileWriting && !OS.HasFeature("dev"))
		{
			var reloadTimer = new Timer
			{
				WaitTime = 1.0f,
				Autostart = true,
				OneShot = false
			};
			reloadTimer.Timeout += ReloadModuleConfigsFromDisk;
			AddChild(reloadTimer);
		}

		GD.Print("=== Debug Logger Started ===");
		GD.Print($"Global debug enabled: {DebugEnabled}");
		GD.Print($"File writing disabled: {DisableFileWriting}");
		GD.Print("==========================");
	}

	private void ReloadModuleConfigsFromDisk()
	{
		foreach (var moduleName in registeredModules.Keys.ToList())
		{
			string configPath = MODULE_CONFIG_PATH + moduleName + ".tres";
			if (!FileAccess.FileExists(configPath))
				continue;

			var resource = ResourceLoader.Load(configPath, "", ResourceLoader.CacheMode.Ignore);
			if (resource is ModuleDebugConfig config && registeredModules[moduleName] != config.Enabled)
			{
				registeredModules[moduleName] = config.Enabled;
				moduleConfigs[moduleName] = config;
				if (DebugEnabled)
				{
					GD.Print($"[DebugLogger] Hot-reloaded {moduleName}: {(config.Enabled ? "enabled" : "disabled")}");
				}
			}
		}
	}

	public void RegisterModule(string moduleName, bool defaultEnabled = true)
	{
		if (registeredModules.ContainsKey(moduleName))
			return;

		// Dev build force-enables every module regardless of saved per-module config.
		bool isEnabled = OS.HasFeature("dev")
			? true
			: LoadModuleConfig(moduleName, defaultEnabled);
		registeredModules[moduleName] = isEnabled;

		if (DebugEnabled && isEnabled)
		{
			LogMessage(moduleName, "Module registered for debugging", LogLevel.Info);
		}
	}

	private bool LoadModuleConfig(string moduleName, bool defaultEnabled)
	{
		if (DisableFileWriting)
			return defaultEnabled;

		string configPath = MODULE_CONFIG_PATH + moduleName + ".tres";

		if (FileAccess.FileExists(configPath))
		{
			try
			{
				// Try to load as ModuleDebugConfig
				var resource = GD.Load(configPath);
				if (resource is ModuleDebugConfig config)
				{
					moduleConfigs[moduleName] = config;
					return config.Enabled;
				}
				else
				{
					// File exists but wrong type - delete and recreate
					GD.PrintErr($"Config file for {moduleName} is corrupted, recreating...");
					using var dir = DirAccess.Open(MODULE_CONFIG_PATH);
					dir?.Remove(configPath);
				}
			}
			catch (System.Exception e)
			{
				GD.PrintErr($"Error loading config for {moduleName}: {e.Message}");
				// Delete corrupted file
				using var dir = DirAccess.Open(MODULE_CONFIG_PATH);
				dir?.Remove(configPath);
			}
		}

		var newConfig = new ModuleDebugConfig(moduleName, defaultEnabled);

		if (!DisableFileWriting)
		{
			var err = ResourceSaver.Save(newConfig, configPath);
			if (err != Godot.Error.Ok)
			{
				GD.PushError($"Failed to save module config for: {moduleName}");
			}
		}

		moduleConfigs[moduleName] = newConfig;
		return defaultEnabled;
	}

	private void SaveModuleConfig(string moduleName, bool enabled)
	{
		if (DisableFileWriting)
			return;

		string configPath = MODULE_CONFIG_PATH + moduleName + ".tres";

		if (!moduleConfigs.TryGetValue(moduleName, out var config))
		{
			config = new ModuleDebugConfig(moduleName, enabled);
			moduleConfigs[moduleName] = config;
		}

		config.Enabled = enabled;

		var err = ResourceSaver.Save(config, configPath);
		if (err != Godot.Error.Ok)
		{
			GD.PushError($"Failed to save module config for: {moduleName}");
		}
	}

	public int DeleteAllConfigFiles()
	{
		int filesDeleted = 0;

		using var dir = DirAccess.Open(MODULE_CONFIG_PATH);
		if (dir != null)
		{
			dir.ListDirBegin();
			string fileName = dir.GetNext();

			while (!string.IsNullOrEmpty(fileName))
			{
				if (!dir.CurrentIsDir() && fileName.EndsWith(".tres"))
				{
					string fullPath = MODULE_CONFIG_PATH + fileName;
					var err = dir.Remove(fullPath);
					if (err == Godot.Error.Ok)
					{
						filesDeleted++;
					}
				}
				fileName = dir.GetNext();
			}
		}

		return filesDeleted;
	}

	public void UnregisterModule(string moduleName)
	{
		registeredModules.Remove(moduleName);
	}

	public void SetModuleEnabled(string moduleName, bool enabled)
	{
		if (registeredModules.ContainsKey(moduleName))
		{
			registeredModules[moduleName] = enabled;
			SaveModuleConfig(moduleName, enabled);

			if (DebugEnabled)
			{
				LogMessage(moduleName, $"Debug {(enabled ? "enabled" : "disabled")}", LogLevel.Info);
			}
		}
	}

	public void SetAllModulesEnabled(bool enabled)
	{
		foreach (var module in registeredModules.Keys.ToList())
		{
			SetModuleEnabled(module, enabled);
		}
	}

	public bool IsModuleEnabled(string moduleName)
	{
		return DebugEnabled && registeredModules.ContainsKey(moduleName) && registeredModules[moduleName];
	}

	public void LogMessage(string moduleName, string message, LogLevel level = LogLevel.Debug)
	{
		if (!IsModuleEnabled(moduleName))
			return;

		string levelText = GetLevelText(level);
		string formattedMessage = $"[{moduleName}][{levelText}] {message}";
		GD.Print(formattedMessage);
	}

	public void Debug(string moduleName, string message)
	{
		LogMessage(moduleName, message, LogLevel.Debug);
	}

	public void Info(string moduleName, string message)
	{
		LogMessage(moduleName, message, LogLevel.Info);
	}

	public void Warning(string moduleName, string message)
	{
		LogMessage(moduleName, message, LogLevel.Warning);
	}

	public void Error(string moduleName, string message)
	{
		LogMessage(moduleName, message, LogLevel.ErrorLevel);
	}

	private string GetLevelText(LogLevel level)
	{
		return level switch
		{
			LogLevel.Info => "INFO",
			LogLevel.Warning => "WARN",
			LogLevel.ErrorLevel => "ERROR",
			LogLevel.Debug => "DEBUG",
			_ => "UNKNOWN"
		};
	}

	public void ListModules()
	{
		if (!DebugEnabled)
			return;

		GD.Print("\n=== Debug Modules ===");
		GD.Print($"Debug system: {(DebugEnabled ? "ENABLED" : "DISABLED")}");
		GD.Print($"File writing: {(DisableFileWriting ? "DISABLED" : "ENABLED")}");

		var sortedModules = registeredModules.Keys.OrderBy(x => x).ToList();

		foreach (var module in sortedModules)
		{
			string status = registeredModules[module] ? "ENABLED" : "DISABLED";
			GD.Print($"{module}: {status}");
		}
		GD.Print("====================\n");
	}

	public void SaveAllConfigurations()
	{
		if (DisableFileWriting)
		{
			GD.Print("File writing is disabled, not saving configurations.");
			return;
		}

		foreach (var kvp in registeredModules)
		{
			SaveModuleConfig(kvp.Key, kvp.Value);
		}
		GD.Print("All debug module configurations saved.");
	}

	public void ResetAllModules()
	{
		foreach (var module in registeredModules.Keys.ToList())
		{
			SetModuleEnabled(module, true);
		}
		GD.Print("All debug modules reset to enabled state.");
	}

	public void SetFileWritingEnabled(bool enabled)
	{
		DisableFileWriting = !enabled;
		GD.Print($"File writing {(DisableFileWriting ? "disabled" : "enabled")}");
	}

	// Property for external access to registered modules (read-only)
	public IReadOnlyDictionary<string, bool> RegisteredModules => registeredModules;
}
