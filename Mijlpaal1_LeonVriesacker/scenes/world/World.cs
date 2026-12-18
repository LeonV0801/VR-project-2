using Godot;
using System;

[GlobalClass]
public partial class World : Node3D
{
    private BaseLevel _currentLevel;
    public override void _Ready()
    {
        GameEvents.Instance.LevelRestarted += OnLevelRestarted;
        LoadLevel(0);
    }
    public override void _ExitTree()
    {
        GameEvents.Instance.LevelRestarted -= OnLevelRestarted;
        ReleaseAudio(this);
    }
    private static void ReleaseAudio(Node node)
    {
        foreach (var child in node.GetChildren()) ReleaseAudio(child);
        if (node is AudioStreamPlayer3D player)
        {
            player.Stop();
            player.Stream = null;
        }
    }
    private void OnLevelRestarted() => LoadLevel(0);
    public void LoadLevel(int index)
    {
        if (index != 0) return;
        if (GodotObject.IsInstanceValid(_currentLevel))
        {
            RemoveChild(_currentLevel);
            _currentLevel.QueueFree();
        }
        _currentLevel = GD.Load<PackedScene>("res://scenes/levels/level_01_welcome.tscn").Instantiate<BaseLevel>();
        GameState.Instance.RegisterLevel(_currentLevel);
        AddChild(_currentLevel);

        XrBase xrBase = GetNodeOrNull<XrBase>("XRBase");
        if (xrBase != null)
        {
            xrBase.CallDeferred(nameof(XrBase.SetupPlayerCamera));
        }
    }
}
