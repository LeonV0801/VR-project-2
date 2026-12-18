using Godot;
using System;

public partial class XR_CharacterController : XROrigin3D
{
    [Export(PropertyHint.Range, "0.01f, 1.0f, 0.01f")] float maxDistance = 0.2f;
    [Export(PropertyHint.Range, "0.01f, 1.0f, 0.01f")] float fadeDistance = 0.1f;
    [Export] Fade fade_effect;
    [Export] float playerHeight = 1.7f;

    [ExportGroup("Controller Beweging")]
	[Export] float moveSpeed = 3.0f;
	[Export] float turnSpeed = 2.0f;
	[Export] float deadzone = 0.15f;
	[Export] bool useSnapTurn = false;
	[Export] float snapTurnAngle = 45.0f;
	[Export] string stickActionName = "primary";

    CharacterBody3D characterBody;
    XRCamera3D camera;
    XRController3D leftHand;
	XRController3D rightHand;
    bool _calibrated = false;
    bool _canSnapTurn = true;

    public override void _Ready()
    {
        characterBody = GetParent<CharacterBody3D>();
        camera = GetNode<XRCamera3D>("XRCamera3D");

        OpenXRInterface xrInterface = XRServer.FindInterface("OpenXR") as OpenXRInterface;
        if (xrInterface != null)
        {
            xrInterface.PoseRecentered += CalibrateHeight;
        }

        leftHand = GetNodeOrNull<XRController3D>("LeftHand");
		rightHand = GetNodeOrNull<XRController3D>("RightHand");
    }

    public void CalibrateHeight()
    {
        if (camera != null && camera.Transform.Origin.Y > 0.8f)
        {
            float currentHeight = Mathf.Clamp(camera.Transform.Origin.Y, 1.0f, 2.5f);
            WorldScale = playerHeight / currentHeight;
            _calibrated = true;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Engine.IsEditorHint() || characterBody == null || camera == null)
            return;

        if (!_calibrated)
            CalibrateHeight();

        // 1. Fysieke kamerbeweging (X/Z) omzetten naar CharacterBody3D-beweging
        Transform3D cameraTransform = Transform * camera.Transform;
        ProcessJoystickMovement(cameraTransform);
        Vector3 newPosition = cameraTransform.Origin * new Vector3(1.0f, 0.0f, 1.0f);
        newPosition = characterBody.GlobalTransform * newPosition;

        Vector3 originalPosition = characterBody.GlobalPosition;
        Vector3 physicalMovement = newPosition - originalPosition;

        if (physicalMovement.Length() > 0.0001f)
        {
            Vector3 savedVel = characterBody.Velocity;
            characterBody.Velocity = new Vector3(
                physicalMovement.X / (float)delta,
                0.0f,
                physicalMovement.Z / (float)delta
            );

            characterBody.MoveAndSlide();
            characterBody.Velocity = savedVel;

            Vector3 deltaMovement = characterBody.GlobalPosition - originalPosition;
            deltaMovement = characterBody.GlobalBasis.Inverse() * deltaMovement;
            this.Position -= deltaMovement;
        }

        // 2. Rotatie van het lichaam meedraaien met je kijkrichting (met beveiliging tegen NaN!)
        Vector3 forward = cameraTransform.Basis.Z * new Vector3(1.0f, 0.0f, 1.0f);
        if (forward.LengthSquared() > 0.0001f)
        {
            cameraTransform.Origin = Vector3.Zero;
            Transform3D rotationTransform = cameraTransform.LookingAt(forward.Normalized(), Vector3.Up, true);

            var transform = characterBody.Transform;
            transform.Basis = rotationTransform.Basis * transform.Basis;
            characterBody.Transform = transform;

            this.Transform = rotationTransform.Inverse() * this.Transform;
        }

        ProcessJoystickTurning((float)delta);

        // 3. Fade naar zwart als je hoofd te ver uit de capsule steekt
        var distance = (characterBody.GlobalPosition - newPosition).Length();
        var fade = Mathf.Clamp((distance - maxDistance) / fadeDistance, 0.0f, 1.0f);

        if (fade_effect != null)
        {
            fade_effect.FadeValue = fade;
        }
    }

    private void ProcessJoystickMovement(Transform3D cameraTransform)
    {
        Vector3 velocity = characterBody.Velocity;

        if (leftHand == null || !leftHand.GetIsActive())
        {
            velocity.X = 0.0f;
            velocity.Z = 0.0f;
            characterBody.Velocity = velocity;
            return;
        }

        Vector2 leftInput = leftHand.GetVector2(stickActionName);

        if (leftInput.Length() < deadzone)
        {
            velocity.X = 0.0f;
            velocity.Z = 0.0f;
            characterBody.Velocity = velocity;
            return;
        }

        Vector3 forwardDir = -cameraTransform.Basis.Z;
        forwardDir.Y = 0.0f;
        if (forwardDir.LengthSquared() > 0.0001f)
        {
            forwardDir = forwardDir.Normalized();
        }

        Vector3 rightDir = cameraTransform.Basis.X;
        rightDir.Y = 0.0f;
        if (rightDir.LengthSquared() > 0.0001f)
        {
            rightDir = rightDir.Normalized();
        }

        Vector3 localDirection = (forwardDir * leftInput.Y) + (rightDir * leftInput.X);
        if (localDirection.Length() > 1.0f)
        {
            localDirection = localDirection.Normalized();
        }

        Vector3 worldDirection = characterBody.GlobalBasis * localDirection;
        velocity.X = worldDirection.X * moveSpeed;
        velocity.Z = worldDirection.Z * moveSpeed;

        characterBody.Velocity = velocity;
    }

    private void ProcessJoystickTurning(float dt)
    {
        if (rightHand == null || !rightHand.GetIsActive())
            return;

        Vector2 rightInput = rightHand.GetVector2(stickActionName);

        if (useSnapTurn)
        {
            if (Mathf.Abs(rightInput.X) > 0.6f)
            {
                if (_canSnapTurn)
                {
                    float direction = Mathf.Sign(rightInput.X);
                    characterBody.RotateY(-direction * Mathf.DegToRad(snapTurnAngle));
                    _canSnapTurn = false;
                }
            }
            else
            {
                _canSnapTurn = true;
            }
        }
        else
        {
            if (Mathf.Abs(rightInput.X) > deadzone)
            {
                characterBody.RotateY(-rightInput.X * turnSpeed * dt);
            }
        }
    }

    public override void _ExitTree()
    {
        OpenXRInterface xrInterface = XRServer.FindInterface("OpenXR") as OpenXRInterface;
        if (xrInterface != null)
        {
            xrInterface.PoseRecentered -= CalibrateHeight;
        }
    }
}