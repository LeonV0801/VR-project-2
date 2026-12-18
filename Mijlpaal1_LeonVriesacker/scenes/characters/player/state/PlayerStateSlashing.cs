using Godot;
using System;

[GlobalClass]
public partial class PlayerStateSlashing : PlayerState
{
    private bool _hasEmittedDamage;
    private readonly ulong _slashStart = Time.GetTicksMsec();
    private XRController3D _rightHand;

    public override void _EnterTree()
    {
        // Player.AnimationPlayer.Play("slash");
        // OnAnimationFinished(() => Transition(Player.State.Moving));
        _rightHand = Player.GetNodeOrNull<XRController3D>("XROrigin3D/RightHand");
        After(0.3, OnSlashFinished);
    }

    private void OnSlashFinished()
    {
        Transition(Player.State.Moving);
    }

    public override void _Process(double delta)
    {
        if (_hasEmittedDamage || Time.GetTicksMsec() - _slashStart <= 100) return;
        _hasEmittedDamage = true;
        if (Player.WeaponReachRaycast.IsColliding() && Player.WeaponReachRaycast.GetCollider() is Enemy enemy)
        {
            int damage = Player.Equipment.WeaponData.GetDamageDealt();
            Player.Equipment.ApplyWeaponDamage(2);
            enemy.TryReceiveHit(Player, damage);

            if (_rightHand != null && _rightHand.GetIsActive())
            {
                _rightHand.TriggerHapticPulse("haptic", 120.0, 0.7, 0.15, 0.0);
            }
        }
        else AudioManager.Instance.Play("slash", Player.ActionAudioStreamPlayer);
    }
    public override void _PhysicsProcess(double delta) => Player.ProcessMovement(delta);
}
