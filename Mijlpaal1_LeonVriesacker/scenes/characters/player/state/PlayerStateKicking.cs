using Godot;
using System;

[GlobalClass]
public partial class PlayerStateKicking : PlayerState
{
    public override void _EnterTree()
    {
        After(0.25, OnKickFinished);

        if (Player.KickRaycast.IsColliding())
        {
            if (Player.KickRaycast.GetCollider() is Door door)
            {
                if (door.DoorColor == Door.KeyColor.None || GameState.Instance.HasKey(door.DoorColor))
                {
                    AudioManager.Instance.Play("door-kick", Player.ActionAudioStreamPlayer);
                    door.Open(Player.GlobalTransform);
                    GameState.Instance.UseKey(door.DoorColor);
                }
                else
                {
                    AudioManager.Instance.Play("door-locked", Player.ActionAudioStreamPlayer);
                }
            }
            else if (Player.KickRaycast.GetCollider() is Enemy enemy)
            {
                AudioManager.Instance.Play("kick", Player.ActionAudioStreamPlayer);
                enemy.TryReceiveKick(Player);
            }
        }
        else
        {
            AudioManager.Instance.Play("kick-swoosh", Player.ActionAudioStreamPlayer);
        }
    }

    private void OnKickFinished()
    {
        Transition(Player.State.Moving);
    }

    public override void _PhysicsProcess(double delta)
    {
        Player.ProcessMovement(delta);
    }
}
