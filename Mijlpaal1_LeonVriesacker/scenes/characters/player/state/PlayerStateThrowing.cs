using Godot;
using System;

[GlobalClass]
public partial class PlayerStateThrowing : PlayerState
{
    public override void _EnterTree()
    {
        if (Player.Equipment.HasFurniture())
        {
            Player.Equipment.ThrowFurniture();
        }
        else if (Player.Equipment.HasWeapon())
        {
            Player.Equipment.ThrowWeapon();
        }

        After(0.15, OnThrowFinished);
    }

    private void OnThrowFinished()
    {
        Transition(Player.State.Moving);
    }

    public override void _PhysicsProcess(double delta)
    {
        Player.ProcessMovement(delta);
    }
}
