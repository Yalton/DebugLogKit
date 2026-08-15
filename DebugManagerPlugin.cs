#if TOOLS
using Godot;

namespace DebugLogKit;

[Tool]
public partial class DebugManagerPlugin : EditorPlugin
{
	private Control debugManagerInstance;
	private EditorDock debugManagerDock;

	public override void _EnterTree()
	{
		var scene = GD.Load<PackedScene>("res://addons/DebugLogKit/debug_manager_ui.tscn");
		debugManagerInstance = scene.Instantiate<Control>();

		debugManagerDock = new EditorDock();
		debugManagerDock.DefaultSlot = EditorDock.DockSlot.LeftUr;
		debugManagerDock.AddChild(debugManagerInstance);
		AddDock(debugManagerDock);
	}

	public override void _ExitTree()
	{
		if (debugManagerDock != null)
		{
			RemoveDock(debugManagerDock);
			debugManagerInstance?.QueueFree();
		}
	}
}
#endif
