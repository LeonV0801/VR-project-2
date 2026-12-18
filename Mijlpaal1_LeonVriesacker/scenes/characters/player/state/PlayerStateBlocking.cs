using Godot;
using System;

[GlobalClass]
public partial class PlayerStateBlocking : PlayerState
{
    private XRController3D _leftHand;
    public override void _EnterTree()
    {
        // Player.AnimationPlayer.Play("block");
        // OnAnimationFinished(() => Transition(Player.State.Moving));
        _leftHand = Player.GetNodeOrNull<XRController3D>("XROrigin3D/LeftHand");
    }

    public override void _Process(double delta)
    {
        bool holdingBlock = Input.IsActionPressed("block");

        if (_leftHand != null && _leftHand.GetIsActive())
        {
            if (_leftHand.IsButtonPressed("trigger_click") || _leftHand.IsButtonPressed("grip_click"))
            {
                holdingBlock = true;
            }
        }

        if (!holdingBlock || !Player.Equipment.HasShield())
        {
            Transition(Player.State.Moving);
        }
    }
    public override void _PhysicsProcess(double delta) => Player.ProcessMovement(delta);
    public override bool CanGetHurt() => false;
}
