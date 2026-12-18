using Godot;
using System;

[GlobalClass]
public partial class PlayerStateMoving : PlayerState
{
    private ulong _lastFootstep = Time.GetTicksMsec();

    private XRController3D _leftHand;
    private XRController3D _rightHand;

    private bool _prevRightGrip;
    private bool _prevRightTrigger;
    private bool _prevRightAx;
    private bool _prevRightBy;
    private bool _prevLeftTrigger;
    private bool _prevLeftAx;

    public override void _Ready()
    {
        base._Ready();
        _leftHand = Player.GetNodeOrNull<XRController3D>("XROrigin3D/LeftHand");
        _rightHand = Player.GetNodeOrNull<XRController3D>("XROrigin3D/RightHand");
    }

    public override void _Process(double delta)
    {
        bool rightGrip = IsControllerButtonPressed(_rightHand, "grip_click");
        bool rightTrigger = IsControllerButtonPressed(_rightHand, "trigger_click");
        bool rightAx = IsControllerButtonPressed(_rightHand, "ax_button");
        bool rightBy = IsControllerButtonPressed(_rightHand, "by_button");
        bool leftTrigger = IsControllerButtonPressed(_leftHand, "trigger_click") || IsControllerButtonPressed(_leftHand, "grip_click");
        bool leftAx = IsControllerButtonPressed(_leftHand, "ax_button");

        bool usePressed = Input.IsActionJustPressed("use") || (rightGrip && !_prevRightGrip);
        bool throwPressed = Input.IsActionJustPressed("throw") || (rightBy && !_prevRightBy);
        bool attackPressed = Input.IsActionJustPressed("action") || (rightTrigger && !_prevRightTrigger);
        bool kickPressed = Input.IsActionJustPressed("kick") || (leftAx && !_prevLeftAx);
        bool blockPressed = Input.IsActionJustPressed("block") || (leftTrigger && !_prevLeftTrigger);
        bool jumpPressed = Input.IsActionJustPressed("jump") || (rightAx && !_prevRightAx);

        _prevRightGrip = rightGrip;
        _prevRightTrigger = rightTrigger;
        _prevRightAx = rightAx;
        _prevRightBy = rightBy;
        _prevLeftTrigger = leftTrigger;
        _prevLeftAx = leftAx;

        if (usePressed && Player.CanPickupObject())
        {
            Transition(Player.State.PickingUp);
        }
        else if (throwPressed && (Player.Equipment.HasWeapon() || Player.Equipment.HasFurniture()))
        {
            Transition(Player.State.Throwing);
        }
        else if (attackPressed && Player.Equipment.HasWeapon())
        {
            Transition(Player.State.Slashing);
        }
        else if (kickPressed)
        {
            Transition(Player.State.Kicking);
        }
        else if (blockPressed && Player.Equipment.HasShield())
        {
            Transition(Player.State.Blocking);
        }
        else if (Player.IsOnFloor() && jumpPressed)
        {
            Player.Velocity = new Vector3(Player.Velocity.X, Player.JumpForce, Player.Velocity.Z);
            AudioManager.Instance.Play("jump", Player.VocalAudioStreamPlayer);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Player.ProcessMovement(delta);
        var horizontal = new Vector3(Player.Velocity.X, 0, Player.Velocity.Z);
        if (horizontal.LengthSquared() > 0.1f && Player.IsOnFloor())
        {
            Player.AnimationPlayer.Play("run");
            ulong duration = Input.IsActionPressed("run") ? 300UL : 500UL;
            if (Time.GetTicksMsec() - _lastFootstep > duration)
            {
                AudioManager.Instance.Play("footstep", Player.FootstepAudioStreamPlayer);
                _lastFootstep = Time.GetTicksMsec();
            }
        }
        else
        {
            Player.AnimationPlayer.Play("idle");
        }
    }

    private static bool IsControllerButtonPressed(XRController3D controller, string actionName)
    {
        if (controller == null || !controller.GetIsActive())
        {
            return false;
        }
        return controller.IsButtonPressed(actionName);
    }
}
