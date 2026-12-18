using Godot;
using System;

public partial class XrBase : Node3D
{
	[Signal]
    public delegate void FocusLostEventHandler();

    [Signal]
    public delegate void FocusGainedEventHandler();

    [Signal]
    public delegate void PoseRecenteredEventHandler();

    [Export]
    public int MaximumRefreshRate { get; set; } = 90;

    private OpenXRInterface _xrInterface;
    private bool _xrIsFocused;
    private  bool _xrActive;

    public override void _Ready()
    {
        _xrInterface = (OpenXRInterface)XRServer.FindInterface("OpenXR");
        _xrActive = _xrInterface != null && _xrInterface.IsInitialized();

        Viewport vp = GetViewport();
        vp.UseXR = _xrActive;

        Node world = GetParent();
        Control ui = world?.GetNodeOrNull<Control>("UI");
        //Node player = world?.GetNodeOrNull("Player");
        //Camera3D mainCam = player?.GetNodeOrNull<Camera3D>("%MainCamera");
        //XRCamera3D xrCam = player?.GetNodeOrNull<XRCamera3D>("XROrigin3D/XRCamera3D");

        if (ui != null) ui.Visible = !_xrActive;
        //if (mainCam != null) mainCam.Current = !xrActive;
        //if (xrCam != null) xrCam.Current = xrActive;

        if (_xrActive)
        {
            GD.Print("OpenXR instantiated successfully.");
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);

            if (RenderingServer.GetRenderingDevice() != null)
            {
                vp.VrsMode = Viewport.VrsModeEnum.XR;
            }

            _xrInterface.SessionBegun += OnOpenXRSessionBegun;
            _xrInterface.SessionVisible += OnOpenXRVisibleState;
            _xrInterface.SessionFocussed += OnOpenXRFocusedState;
            _xrInterface.SessionStopping += OnOpenXRStopping;
            _xrInterface.PoseRecentered += OnOpenXRPoseRecentered;
        }
        else
        {
            GD.Print("OpenXR niet actief - opgestart in desktop-modus.");
        }
    }

    public void SetupPlayerCamera()
    {
        Node world = GetParent();
        if (world == null)
        {
            return;
        }

        // Zoekt recursief naar 'Player' binnen het ingeladen level
        Node player = world.FindChild("Player", true, false);
        if (player == null)
        {
            GD.PrintErr("XRBase: Player node niet gevonden in de scene!");
            return;
        }

        Camera3D mainCam = player.GetNodeOrNull<Camera3D>("%MainCamera");
        XRCamera3D xrCam = player.GetNodeOrNull<XRCamera3D>("XROrigin3D/XRCamera3D");

        if (mainCam != null)
        {
            mainCam.Current = !_xrActive;
        }

        if (xrCam != null)
        {
            xrCam.Current = _xrActive;
        }

        GD.Print($"XRBase: Camera ingesteld voor VR = {_xrActive}");
    }

    private void OnOpenXRSessionBegun()
    {
        float currentRefreshRate = _xrInterface.DisplayRefreshRate;
        GD.Print(currentRefreshRate > 0.0F
            ? $"OpenXR: Refresh rate reported as {currentRefreshRate}"
            : "OpenXR: No refresh rate given by XR runtime");

        float newRate = currentRefreshRate;
        Godot.Collections.Array availableRates = _xrInterface.GetAvailableDisplayRefreshRates();
        if (availableRates.Count == 0)
        {
            GD.Print("OpenXR: Target does not support refresh rate extension");
        }
        else if (availableRates.Count == 1)
        {
            newRate = (float)availableRates[0];
        }
        else
        {
            GD.Print("OpenXR: Available refresh rates: ", availableRates);
            foreach (float rate in availableRates)
            {
                if (rate > newRate && rate <= MaximumRefreshRate)
                {
                    newRate = rate;
                }
            }
        }

        if (currentRefreshRate != newRate)
        {
            GD.Print($"OpenXR: Setting refresh rate to {newRate}");
            _xrInterface.DisplayRefreshRate = newRate;
            currentRefreshRate = newRate;
        }

        Engine.PhysicsTicksPerSecond = (int)currentRefreshRate;
    }

    private void OnOpenXRVisibleState()
    {
        if (_xrIsFocused)
        {
            GD.Print("OpenXR lost focus");
            _xrIsFocused = false;
            //GetTree().Paused = true;
            EmitSignal(SignalName.FocusLost);
        }
    }

    private void OnOpenXRFocusedState()
    {
        GD.Print("OpenXR gained focus");
        _xrIsFocused = true;
        //GetTree().Paused = false;
        EmitSignal(SignalName.FocusGained);
    }

    private void OnOpenXRStopping()
    {
        GD.Print("OpenXR is stopping");
    }

    private void OnOpenXRPoseRecentered()
    {
        EmitSignal(SignalName.PoseRecentered);
    }
}
