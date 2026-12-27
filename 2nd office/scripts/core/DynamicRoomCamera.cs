using Godot;

public sealed class DynamicRoomCamera
{
    public Camera2D Camera { get; set; }
    public ArnavController Target { get; set; }
    public Rect2 RoomRect { get; set; }

    public float BaseZoom { get; set; } = 1.15f;
    public float SitZoom { get; set; } = 1.32f;
    public float CloseupZoom { get; set; } = 1.50f;

    public float LookAheadWalkDist { get; set; } = 52.0f;
    public float LookAheadIdleDist { get; set; } = 18.0f;
    public float LookAheadSitDist { get; set; } = 36.0f;
    public float VerticalBias { get; set; } = -20.0f;

    public float LookAheadSmoothWalk { get; set; } = 4.2f;
    public float LookAheadSmoothIdle { get; set; } = 2.6f;
    public float PositionSmooth { get; set; } = 5.4f;
    public float ZoomSmooth { get; set; } = 4.6f;

    public bool CloseupActive { get; set; } = false;
    public bool Paused { get; set; } = false;

    public Vector2 CurrentLookAhead => _currentLookAhead;
    private Vector2 _currentLookAhead = Vector2.Zero;

    public static Vector2 FacingToVector(string dir) => dir switch
    {
        "up" => Vector2.Up,
        "down" => Vector2.Down,
        "left" => Vector2.Left,
        "right" => Vector2.Right,
        "up_left" => new Vector2(-1, -1).Normalized(),
        "up_right" => new Vector2(1, -1).Normalized(),
        "down_left" => new Vector2(-1, 1).Normalized(),
        "down_right" => new Vector2(1, 1).Normalized(),
        _ => Vector2.Zero,
    };

    public bool IsSittingState()
    {
        if (Target == null)
            return false;
        return Target.CurrentState == ArnavController.State.SITTING_DOWN
            || Target.CurrentState == ArnavController.State.SEATED_IDLE;
    }

    public float GetDesiredZoom()
    {
        if (CloseupActive)
            return CloseupZoom;
        if (IsSittingState())
            return SitZoom;
        return BaseZoom;
    }

    public Vector2 GetDesiredLookAhead()
    {
        if (Target == null)
            return Vector2.Zero;
        if (IsSittingState())
            return FacingToVector(Target.FacingDir) * LookAheadSitDist;
        if (Target.Velocity.LengthSquared() > 144.0f)
            return Target.Velocity.Normalized() * LookAheadWalkDist;
        return FacingToVector(Target.FacingDir) * LookAheadIdleDist;
    }

    public Vector2 ClampToRoom(Vector2 pos, float zoom, Vector2 viewportSize)
    {
        if (zoom <= 0.001f || viewportSize.X <= 1.0f || viewportSize.Y <= 1.0f)
            return RoomRect.GetCenter();
        float halfW = (viewportSize.X * 0.5f) / zoom;
        float halfH = (viewportSize.Y * 0.5f) / zoom;
        float cx = RoomRect.Size.X > halfW * 2.0f
            ? Mathf.Clamp(pos.X, RoomRect.Position.X + halfW, RoomRect.End.X - halfW)
            : RoomRect.GetCenter().X;
        float cy = RoomRect.Size.Y > halfH * 2.0f
            ? Mathf.Clamp(pos.Y, RoomRect.Position.Y + halfH, RoomRect.End.Y - halfH)
            : RoomRect.GetCenter().Y;
        return new Vector2(cx, cy);
    }

    public void Snap(Vector2 viewportSize)
    {
        if (Camera == null || Target == null)
            return;
        _currentLookAhead = GetDesiredLookAhead();
        float z = GetDesiredZoom();
        Camera.Zoom = new Vector2(z, z);
        Vector2 rawTarget = Target.GlobalPosition + new Vector2(0.0f, VerticalBias) + _currentLookAhead;
        Camera.GlobalPosition = ClampToRoom(rawTarget, z, viewportSize);
    }

    public void Update(float delta, Vector2 viewportSize)
    {
        if (Paused || Camera == null || Target == null)
            return;
        float dt = Mathf.Clamp(delta, 0.0f, 0.1f);
        bool isWalking = !IsSittingState() && Target.Velocity.LengthSquared() > 144.0f;

        Vector2 desiredLead = GetDesiredLookAhead();
        float leadRate = isWalking ? LookAheadSmoothWalk : LookAheadSmoothIdle;
        float aLead = 1.0f - Mathf.Exp(-leadRate * dt);
        _currentLookAhead = _currentLookAhead.Lerp(desiredLead, aLead);

        float desiredZoom = GetDesiredZoom();
        float aZoom = 1.0f - Mathf.Exp(-ZoomSmooth * dt);
        float z = Mathf.Lerp(Camera.Zoom.X, desiredZoom, aZoom);
        Camera.Zoom = new Vector2(z, z);

        Vector2 rawTarget = Target.GlobalPosition + new Vector2(0.0f, VerticalBias) + _currentLookAhead;
        Vector2 clampedTarget = ClampToRoom(rawTarget, z, viewportSize);
        float aPos = 1.0f - Mathf.Exp(-PositionSmooth * dt);
        Vector2 nextPos = Camera.GlobalPosition.Lerp(clampedTarget, aPos);
        Camera.GlobalPosition = ClampToRoom(nextPos, z, viewportSize);
    }

    public void SetCloseup(bool active, bool instant, Vector2 viewportSize)
    {
        CloseupActive = active;
        if (instant)
            Snap(viewportSize);
    }
}
