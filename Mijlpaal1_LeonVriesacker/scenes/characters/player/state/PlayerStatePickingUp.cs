using Godot;
using System;

[GlobalClass]
public partial class PlayerStatePickingUp : PlayerState
{
    private bool _isCarrying;
    private XRController3D _rightHand;
    private bool _prevRightTrigger;
    private bool _prevRightBy;

    public override void _EnterTree()
    {
        _rightHand = Player.GetNodeOrNull<XRController3D>("XROrigin3D/RightHand");

        var item = Player.CurrentPickableFocusedItem;
        if (item == null || !IsInstanceValid(item))
        {
            Transition(Player.State.Moving);
            return;
        }

        if (item.WeaponData != null)
        {
            Player.Equipment.EquipWeapon(item.WeaponData, item.GlobalTransform);
            AudioManager.Instance.Play("sword-pickup", Player.ActionAudioStreamPlayer);
            After(0.2, OnPickupFinished);
        }
        else if (item.ShieldData != null)
        {
            Player.Equipment.EquipShield(item.ShieldData, item.GlobalTransform);
            AudioManager.Instance.Play("pick-up", Player.ActionAudioStreamPlayer);
            After(0.2, OnPickupFinished);
        }
        else if (item.FurnitureData != null)
        {
            _isCarrying = true;
            AudioManager.Instance.Play("lift", Player.VocalAudioStreamPlayer);
            Player.Equipment.EquipFurniture(item.FurnitureData, item.GlobalTransform);
        }

        item.QueueFree();
    }

    private void OnPickupFinished()
    {
        Transition(Player.State.Moving);
    }

    public override void _PhysicsProcess(double delta)
    {
        Player.ProcessMovement(delta, 0.2f);
    }

    public override void _Process(double delta)
    {
        if (!_isCarrying)
        {
            return;
        }

        bool rightTrigger = IsControllerButtonPressed(_rightHand, "trigger_click");
        bool rightBy = IsControllerButtonPressed(_rightHand, "by_button");

        bool throwPressed = Input.IsActionJustPressed("action")
            || Input.IsActionJustPressed("throw")
            || (rightTrigger && !_prevRightTrigger)
            || (rightBy && !_prevRightBy);

        _prevRightTrigger = rightTrigger;
        _prevRightBy = rightBy;

        if (throwPressed)
        {
            Transition(Player.State.Throwing);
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
