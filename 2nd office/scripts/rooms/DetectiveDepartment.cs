using Godot;
using System.Threading.Tasks;

// Root script for res://scenes/detective_department.tscn (1114 x 835).
public partial class DetectiveDepartment : Node2D
{
    private ArnavController player;
    private StaticBody2D solids;
    private Camera2D camera;
    private Label hint;
    private bool closeUp;
    private Vector2 door;
    private readonly Vector2 size = new Vector2(1114, 835);

    public override void _Ready()
    {
        player = GetNodeOrNull<ArnavController>("Furniture/Arnav");
        if (player == null)
        {
            GD.PushError("R-103 needs the Arnav player under Furniture/Arnav.");
            SetProcess(false);
            SetProcessUnhandledInput(false);
            return;
        }

        // Build obstacles before the controller's deferred navigation scan.
        solids = new StaticBody2D { Name = "R103Solids", CollisionLayer = 1 };
        AddChild(solids);
        player.SetCollisionMaskValue(1, true);
        Block(new Vector2(557, 208), new Vector2(1114, 32));
        Block(new Vector2(557, 736), new Vector2(1114, 32));
        Block(new Vector2(55, 418), new Vector2(32, 835));
        Block(new Vector2(1059, 418), new Vector2(32, 835));
        AddProps(this);
        player.room_size = size;
        player.nav_bounds = new Rect2(83, 238, 948, 472);
        player.ZIndex = 2;

        var entry = GetNodeOrNull<Node2D>("Entrance/DoorWood")
                 ?? GetNodeOrNull<Node2D>("Entrance/ExitDoor");
        door = new Vector2(entry?.GlobalPosition.X ?? 555f, 695);
        var marker = GetNodeOrNull<Marker2D>("SpawnFromCorridor");
        player.GlobalPosition = marker?.GlobalPosition ?? door + new Vector2(60, 0);
        var rt = GetNodeOrNull<RoomTransition>("/root/RoomTransition");
        if (rt != null)
        {
            string incomingSpawn = rt.ConsumeSpawnId();
            if (incomingSpawn == "from_corridor")
            {
              Callable.From(() =>
            {
               _ = PlayEntryAnimation();
            }).CallDeferred();
            }
            player.HoldingDossier = rt.ConsumeCarriedDossier(player.HoldingDossier);
        }
        player.FacingDir = "up";
        player.PlayCurrentIdle();

        camera = new Camera2D { Name = "SceneCamera" };
        AddChild(camera);
        camera.MakeCurrent();
        var hud = new CanvasLayer();
        AddChild(hud);
        hint = new Label { Text = "E  ·  Return to corridor", Position = new Vector2(16, 12) };
        hint.AddThemeColorOverride("font_outline_color", Colors.Black);
        hint.AddThemeConstantOverride("outline_size", 5);
        hud.AddChild(hint);
        Refresh();
    }

    private void Block(Vector2 center, Vector2 dimensions)
    {
        solids.AddChild(new CollisionShape2D {
            Position = solids.ToLocal(center),
            Shape = new RectangleShape2D { Size = dimensions }
        });
    }

    private void AddProps(Node root)
    {
        foreach (Node n in root.GetChildren())
        {
            if (n == player || n == solids) continue;
            if (n is Sprite2D sprite && sprite.Texture != null)
            {
                // Use the base of the sprite, leaving the rug and wall art walkable.
                Vector2 fraction = sprite.Texture.ResourcePath.GetFile() switch
                {
                    "desk_chief.png" or "desk_detective.png" => new Vector2(.90f, .57f),
                    "chair_desk.png" or "chair_guest.png" or "chair_boss.png" => new Vector2(.65f, .47f),
                    "bookcase_plant.png" or "coffee_station.png" => new Vector2(.94f, .75f),
                    "water_cooler.png" or "copier.png" or "bin_dark.png" => new Vector2(.85f, .68f),
                    _ => Vector2.Zero
                };
                if (fraction != Vector2.Zero)
                {
                    Rect2 r = sprite.GlobalTransform * sprite.GetRect();
                    Vector2 footprint = r.Size * fraction;
                    Block(new Vector2(r.GetCenter().X, r.End.Y - 6 - footprint.Y / 2), footprint);
                }
            }
            AddProps(n);
        }
    }
    private bool _leaving = false;
    private async Task PlayEntryAnimation()
{
    var anim = GetNodeOrNull<AnimatedSprite2D>(
        "Entrance/DoorExitHinge/DoorExitAnim");

    if (anim == null) return;

    _leaving = true;
    player.SetPhysicsProcess(false);
    player.SetProcessUnhandledInput(false);

    anim.Play("open");

    Vector2 destination = player.GlobalPosition;

    player.GlobalPosition = new Vector2(555, 725);
    player.FacingDir = "up";
    player.PlayWalk("up");

    Tween tw = CreateTween();

    tw.TweenProperty(player, "global_position",
        destination, 0.45);

    await ToSignal(tw, Tween.SignalName.Finished);

    player.PlayCurrentIdle();

    anim.Play("closing");

    await ToSignal(GetTree().CreateTimer(0.38),
        SceneTreeTimer.SignalName.Timeout);

    anim.Play("closed");

    player.SetPhysicsProcess(true);
    player.SetProcessUnhandledInput(true);

    _leaving = false;
}

private async Task ExitToCorridor()
{
    if (_leaving) return;

    var anim = GetNodeOrNull<AnimatedSprite2D>(
        "Entrance/DoorExitHinge/DoorExitAnim");

    var rt = GetNodeOrNull<RoomTransition>(
        "/root/RoomTransition");

    if (rt == null || rt.IsTransitioning) return;

    if (anim == null)
    {
        GD.PushError("DoorExitAnim not found!");
        return;
    }

    _leaving = true;
    player.SetPhysicsProcess(false);
    player.SetProcessUnhandledInput(false);
    player.Velocity = Vector2.Zero;

    anim.Play("opening");

    await ToSignal(GetTree().CreateTimer(0.38),
        SceneTreeTimer.SignalName.Timeout);

    anim.Play("open");

    player.FacingDir = "down";
    player.PlayWalk("down");

    Tween tw = CreateTween();

    tw.TweenProperty(player, "global_position",
        new Vector2(555, 725), 0.35);

    await ToSignal(tw, Tween.SignalName.Finished);

    rt.TransitionTo(
        "res://scenes/corridor.tscn",
        "from_detectives",
        player.HoldingDossier
    );
}

    private bool AtDoor() => player.GlobalPosition.DistanceTo(door) <= 75;
    public override void _Process(double delta) => Refresh();

    private void Refresh()
    {
        hint.Visible = AtDoor();
        Vector2 view = GetViewportRect().Size;
        float zoom = Mathf.Min(view.X / size.X, view.Y / size.Y) * (closeUp ? 1.52f : 1f);
        if (zoom <= 0) return;
        camera.Zoom = Vector2.One * zoom;
        Vector2 half = view / (2 * zoom);
        Vector2 pos = size / 2;
        Vector2 target = player.GlobalPosition - new Vector2(0, 28);
        if (closeUp && half.X < size.X / 2)
            pos.X = Mathf.Clamp(target.X, half.X, size.X - half.X);
        if (closeUp && half.Y < size.Y / 2)
            pos.Y = Mathf.Clamp(target.Y, half.Y, size.Y - half.Y);
        camera.GlobalPosition = pos;
    }

    public override void _UnhandledInput(InputEvent e)
{
    if (_leaving) return;

    if (e.IsActionPressed("toggle_camera"))
        closeUp = !closeUp;

    else if (e.IsActionPressed("interact")
        && AtDoor() && !player.IsBusyTransition())
    {
        _ = ExitToCorridor();
    }

    else if (e is InputEventMouseButton m
        && m.Pressed
        && m.ButtonIndex == MouseButton.Left)
    {
        player.WalkToPoint(GetGlobalMousePosition());
    }
    else return;

    GetViewport().SetInputAsHandled();
}
}
