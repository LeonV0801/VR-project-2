using Godot;
using System;

[Tool]
[GlobalClass]
public partial class Player : CharacterBody3D
{
    [Export] public float Acceleration { get; set; }
    [Export] public float JumpForce { get; set; }
    [Export] public float Gravity { get; set; }
    [Export] public float MouseSensitivity { get; set; }
    [Export] public float RunSpeed { get; set; }
    [Export] public float WalkSpeed { get; set; }

    // Video 3: bovenlichaam-capsule + PID-controller voor trappen
    [Export] public XRCamera3D XRCamera { get; set; }
    [Export] public float UpperBodyHeight { get; set; } = 1.0f;
    [Export] public float UpperBodyRadius { get; set; } = 0.3f;
    [Export] public float UpperBodyHeadOffset { get; set; } = 0.2f;

    [ExportGroup("PID", "Pid")]
    [Export(PropertyHint.Range, "0.0,10.0,0.01")] public float PidProportionalGain { get; set; } = 0.8f;
    [Export(PropertyHint.Range, "0.0,10.0,0.01")] public float PidIntegralGain { get; set; } = 0.1f;
    [Export(PropertyHint.Range, "0.0,10.0,0.01")] public float PidIntegralSaturation { get; set; } = 1.0f;
    [Export(PropertyHint.Range, "0.0,10.0,0.01")] public float PidDerivativeGain { get; set; } = 0.02f;

    public AudioStreamPlayer3D ActionAudioStreamPlayer { get; private set; }
    public AnimationPlayer AnimationPlayer { get; private set; }
    public Camera3D Camera { get; private set; }
    public AudioStreamPlayer3D FootstepAudioStreamPlayer { get; private set; }
    public RayCast3D KickRaycast { get; private set; }
    public EquipmentComponent Equipment { get; private set; }
    public HealthComponent Health { get; private set; }
    public RayCast3D SelectRaycast { get; private set; }
    public AudioStreamPlayer3D VocalAudioStreamPlayer { get; private set; }
    public RayCast3D WeaponReachRaycast { get; private set; }

    public enum State { Moving, PickingUp, Throwing, Slashing, Kicking, Blocking, Hurt, Dying }
    public State CurrentState { get; private set; }
    public PlayerState StateNode { get; private set; }
    public PickableItem CurrentPickableFocusedItem { get; private set; }
    public Vector3 PushbackForce;

    private string _currentPossibleAction = "";
    private CollisionShape3D _bodyCollision;
    private CapsuleShape3D _bodyShape;
    private RayCast3D _floorRayCast;

    private float _valueLast = 0.0f;
    private bool _derivativeInitialised = false;
    private float _integralStored = 0.0f;
    private Node3D _characterNode;
    private Skeleton3D _skeleton;
    private int _headBoneIndex = -1;

    public override void _Ready()
    {
        _bodyCollision = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (_bodyCollision != null)
        {
            _bodyShape = _bodyCollision.Shape as CapsuleShape3D;
        }
        _floorRayCast = GetNodeOrNull<RayCast3D>("FloorRayCast");

        if (Engine.IsEditorHint()) return;

        _characterNode = GetNodeOrNull<Node3D>("character");
        _skeleton = GetNodeOrNull<Skeleton3D>("character/Armature/Skeleton3D");
        if (_skeleton != null)
        {
            _headBoneIndex = _skeleton.FindBone("Head");
            _skeleton.SkeletonUpdated += OnSkeletonUpdated;
        }

        ActionAudioStreamPlayer = GetNode<AudioStreamPlayer3D>("%ActionAudioStreamPlayer");
        AnimationPlayer = GetNode<AnimationPlayer>("character/AnimationPlayer");
        Camera = GetNode<Camera3D>("XROrigin3D/XRCamera3D");
        FootstepAudioStreamPlayer = GetNode<AudioStreamPlayer3D>("%FootstepAudioStreamPlayer");
        KickRaycast = GetNode<RayCast3D>("%KickRaycast");
        Equipment = GetNode<EquipmentComponent>("%EquipmentComponent");
        Health = GetNode<HealthComponent>("%HealthComponent");
        SelectRaycast = GetNode<RayCast3D>("%SelectRaycast");
        VocalAudioStreamPlayer = GetNode<AudioStreamPlayer3D>("%VocalAudioStreamPlayer");
        WeaponReachRaycast = GetNode<RayCast3D>("%WeaponReachRaycast");

        GameState.Instance.RegisterPlayer(this);
        GameEvents.Instance.EmitSignal(GameEvents.SignalName.PlayerSpawned, this);
        GameEvents.Instance.CurrentKeysChanged += OnCurrentKeysChanged;
        SwitchState(State.Moving);
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint()) return;
        GameEvents.Instance.CurrentKeysChanged -= OnCurrentKeysChanged;

        if (_skeleton != null)
        {
            _skeleton.SkeletonUpdated -= OnSkeletonUpdated;
        }
    }

    public override void _Process(double delta)
    {
        if (XRCamera == null || _bodyCollision == null || _bodyShape == null || _floorRayCast == null)
            return;

        Transform3D cameraTransform = GlobalTransform.AffineInverse() * XRCamera.GlobalTransform;
        if (!Engine.IsEditorHint() && _characterNode != null)
        {
            Vector3 forward = -cameraTransform.Basis.Z;
            forward.Y = 0.0f;
            if (forward.LengthSquared() > 0.001f)
            {
                forward = forward.Normalized();
                float yaw = Mathf.Atan2(-forward.X, -forward.Z);
                _characterNode.Rotation = new Vector3(0.0f, yaw, 0.0f);
                _characterNode.Position = new Vector3(cameraTransform.Origin.X, 0.0f, cameraTransform.Origin.Z) - (forward * 0.15f);
            }
        }
        float playerHeight = cameraTransform.Origin.Y + UpperBodyHeadOffset;

        Vector3 colPos = _bodyCollision.Position;
        colPos.Y = playerHeight - UpperBodyHeight * 0.5f;
        _bodyCollision.Position = colPos;

        if (!Mathf.IsEqualApprox(_bodyShape.Radius, UpperBodyRadius))
            _bodyShape.Radius = UpperBodyRadius;
        if (!Mathf.IsEqualApprox(_bodyShape.Height, UpperBodyHeight))
            _bodyShape.Height = UpperBodyHeight;

        Vector3 rayPos = _floorRayCast.Position;
        rayPos.Y = playerHeight - UpperBodyHeight;
        _floorRayCast.Position = rayPos;

        Vector3 rayTarget = _floorRayCast.TargetPosition;
        rayTarget.Y = -_floorRayCast.Position.Y;
        _floorRayCast.TargetPosition = rayTarget;
    }

    private float CalculatePid(float delta, float currentValue, float targetValue)
    {
        float error = currentValue - targetValue;
        float p = PidProportionalGain * error;

        _integralStored = Mathf.Clamp(_integralStored + (error * delta), -PidIntegralSaturation, PidIntegralSaturation);
        float i = PidIntegralGain * _integralStored;

        float rateOfChange = (currentValue - _valueLast) / delta;
        _valueLast = currentValue;

        float d = 0.0f;
        if (_derivativeInitialised)
            d = PidDerivativeGain * rateOfChange;
        else
            _derivativeInitialised = true;

        return p + i + d;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Engine.IsEditorHint()) return;

        float dt = (float)delta;

        Velocity += GetGravity() * dt;
        if (_floorRayCast != null && _floorRayCast.IsColliding())
        {
            Vector3 point = GlobalTransform.AffineInverse() * _floorRayCast.GetCollisionPoint();
            float pidFactor = CalculatePid(dt, point.Y, 0.0f);
            Velocity += GlobalBasis.Y * pidFactor;
        }

        PushbackForce = PushbackForce.MoveToward(Vector3.Zero, dt * 15.0f);
        Velocity += PushbackForce;

        MoveAndSlide();

        CheckForSelection();
        string action = SelectRaycast.IsColliding() ? "[E] Pick Up" : KickRaycast.IsColliding() && KickRaycast.GetCollider() is Door ? "[F] Open" : "";
        if (action != _currentPossibleAction) GameEvents.Instance.EmitSignal(GameEvents.SignalName.PossibleActionChanged, action);
        _currentPossibleAction = action;
    }

    public void ProcessMovement(double delta, float speedMultiplier = 1)
    {
        // Leeg gelaten zodat VR-joystick movement niet terug naar 0 wordt gezet
    }

    public void SwitchState(State state, PlayerStateData data = null)
    {
        if (StateNode != null)
        {
            StateNode.Deactivate();
            RemoveChild(StateNode);
            StateNode.QueueFree();
        }
        data ??= new PlayerStateData();
        StateNode = state switch
        {
            State.Moving => new PlayerStateMoving(), State.PickingUp => new PlayerStatePickingUp(),
            State.Throwing => new PlayerStateThrowing(), State.Slashing => new PlayerStateSlashing(),
            State.Kicking => new PlayerStateKicking(), State.Blocking => new PlayerStateBlocking(),
            State.Hurt => new PlayerStateHurt(), State.Dying => new PlayerStateDying(),
            _ => throw new ArgumentOutOfRangeException(nameof(state))
        };
        StateNode.Initialize(this, data);
        StateNode.Name = "State: " + state;
        CurrentState = state;
        AddChild(StateNode);
    }

    private void CheckForSelection()
    {
        var target = SelectRaycast.IsColliding() ? SelectRaycast.GetCollider() as PickableItem : null;
        if (target == CurrentPickableFocusedItem) return;
        if (IsInstanceValid(CurrentPickableFocusedItem) && !CurrentPickableFocusedItem.IsQueuedForDeletion()) CurrentPickableFocusedItem.Unhighlight();
        CurrentPickableFocusedItem = target;
        if (IsInstanceValid(target)) target.Highlight();
    }

    private void OnSkeletonUpdated()
    {
        if (_skeleton != null && _headBoneIndex != -1)
        {
            _skeleton.SetBonePoseScale(_headBoneIndex, Vector3.Zero);
        }
    }

    public void TryReceiveHit(Enemy source, int damage)
    {
        if (StateNode.CanGetHurt())
        {
            var data = new PlayerStateData().SetDamage(damage).SetImpactDirection(source.GlobalPosition.DirectionTo(GlobalPosition));
            AudioManager.Instance.Play("slash-hit", ActionAudioStreamPlayer);
            SwitchState(State.Hurt, data);
        }
        else if (CurrentState == State.Blocking)
        {
            AudioManager.Instance.Play("block", ActionAudioStreamPlayer);
            Equipment.ApplyShieldDamage(damage);
            source.TryStun();
        }
    }

    public bool CanPickupObject() => IsInstanceValid(CurrentPickableFocusedItem) && !CurrentPickableFocusedItem.IsQueuedForDeletion();
    public void TakeAcidDamage() { if (StateNode.CanDie()) SwitchState(State.Dying); }
    public void TakeSpikeDamage(SpikesTrap trap)
    {
        SwitchState(State.Hurt, new PlayerStateData().SetDamage(5).SetImpactDirection(trap.GlobalPosition.DirectionTo(GlobalPosition)));
    }
    private void OnCurrentKeysChanged(Door.KeyColor color) => AudioManager.Instance.Play(GameState.Instance.HasKey(color) ? "key-pickup" : "door-locked", VocalAudioStreamPlayer);
}