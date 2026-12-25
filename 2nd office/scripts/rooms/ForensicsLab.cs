using Godot;
using System.Threading.Tasks;

// Attach to the root Node2D of forensics_lab.tscn.
public partial class ForensicsLab : Node2D
{
	[Export] public string CorridorSpawnId { get; set; } = "from_forensics";
	private ArnavController player;
	private StaticBody2D solids;
	private Camera2D camera;
	private Rect2 room;
	private Vector2 exit;
	private Label hint;
	private bool zoomed;

	public override void _Ready()
	{
		player = GetNodeOrNull<ArnavController>("Furniture/Arnav");
		solids = GetNodeOrNull<StaticBody2D>("Collisions");
		var bg = GetNodeOrNull<Sprite2D>("Background");
		if (player == null || solids == null || bg?.Texture == null)
		{
			GD.PushError("ForensicsLab needs Furniture/Arnav, Collisions (StaticBody2D) and Background (Sprite2D).");
			SetProcess(false);
			SetProcessUnhandledInput(false);
			return;
		}
		room = bg.GlobalTransform * bg.GetRect();
		Vector2 p = room.Position;
		Vector2 s = room.Size;
		float left = p.X + 48, right = room.End.X - 48;
		float top = p.Y + 200, bottom = room.End.Y - 116;
		Block("North", new Vector2(room.GetCenter().X, top - 12), new Vector2(s.X, 24));
		Block("South", new Vector2(room.GetCenter().X, bottom + 12), new Vector2(s.X, 24));
		Block("West", new Vector2(left - 12, room.GetCenter().Y), new Vector2(24, s.Y));
		Block("East", new Vector2(right + 12, room.GetCenter().Y), new Vector2(24, s.Y));
		AddFurniture(GetNode("Furniture"));

		// ArnavController builds its navigation grid in a deferred call.
		player.room_size = new Vector2(Mathf.Max(s.X, room.End.X), Mathf.Max(s.Y, room.End.Y));
		player.nav_bounds = new Rect2(left + 10, top + 12, right - left - 20, bottom - top - 22);
		var marker = GetNodeOrNull<Marker2D>("SpawnFromCorridor");
		exit = marker?.GlobalPosition ?? new Vector2(room.GetCenter().X, bottom - 52);
		player.GlobalPosition = exit;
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
		camera = GetNodeOrNull<Camera2D>("SceneCamera");
		if (camera == null)
		{
			camera = new Camera2D { Name = "SceneCamera" };
			AddChild(camera);
		}
		camera.Enabled = true;
		camera.MakeCurrent();
		var hud = new CanvasLayer();
		AddChild(hud);
		hint = new Label { Text = "E  ·  Return to corridor", Position = new Vector2(18, 12) };
		hint.AddThemeColorOverride("font_outline_color", Colors.Black);
		hint.AddThemeConstantOverride("outline_size", 5);
		hud.AddChild(hint);
		UpdateView();
	}

	private void Block(string id, Vector2 center, Vector2 size)
	{
		var shape = new CollisionShape2D {
			Name = "Lab_" + id,
			Shape = new RectangleShape2D { Size = size },
			Position = solids.ToLocal(center)
		};
		solids.AddChild(shape);
	}

	private void AddFurniture(Node parent)
	{
		foreach (Node child in parent.GetChildren())
		{
			if (child == player) continue;
			if (child is Sprite2D sprite && sprite.Texture != null)
			{
				string file = sprite.Texture.ResourcePath.GetFile();
				Rect2 r = sprite.GlobalTransform * sprite.GetRect();
				Vector2 c = r.GetCenter();
				if (file == "lab_table_1.png" &&
					(solids.GetNodeOrNull<CollisionShape2D>("Table1Collisions")?.Shape != null ||
					 solids.GetNodeOrNull<CollisionShape2D>("Table1Collision")?.Shape != null))
					continue;
				// Only the lower part of tall sprites blocks the player's feet.
				Vector2 size = file switch {
					"lab_table_1.png" or "lab_table_2.png" or "lab_table_3.png" or "lab_table_4.png"
						=> new Vector2(120, 150),
					"chair_side.png" or "chair_side_r.png" or "chair_desk.png"
						=> new Vector2(32, 32),
					"desk_prints.png" or "desk_scanner.png" or "sink_counter.png"
						=> new Vector2(r.Size.X * .90f, r.Size.Y * .61f),
					"counter_lab.png" or "shelf_samples.png" or "fridge_a.png" or "fridge_b.png" or "fridge_c.png"
						=> new Vector2(r.Size.X * .96f, r.Size.Y * .43f),
					"scale_unit.png" or "freezer_unit.png" or "bins_cart.png" or "trolley.png"
						=> new Vector2(r.Size.X * .84f, r.Size.Y * .68f),
					_ => Vector2.Zero
				};
				if (size != Vector2.Zero)
				{
					c.Y = file.StartsWith("lab_table_") ? c.Y + 22 : r.End.Y - size.Y / 2 - 8;
					Block(sprite.Name.ToString(), c, size);
				}
			}
			AddFurniture(child);
		}
	}
	private bool _leaving = false;
	private async Task PlayEntryAnimation()
{
    var doorAnim = GetNodeOrNull<AnimatedSprite2D>(
        "Entrance/DoorExitHinge/DoorExitAnim"
    );

    if (doorAnim == null) return;

    _leaving = true;

    player.SetPhysicsProcess(false);
    player.SetProcessUnhandledInput(false);

    doorAnim.Play("open");

    player.GlobalPosition = new Vector2(546, 735);
    player.FacingDir = "up";
    player.PlayWalk("up");

    Tween tw = CreateTween();

    tw.SetTrans(Tween.TransitionType.Sine);
    tw.SetEase(Tween.EaseType.InOut);

    tw.TweenProperty(
        player,
        "global_position",
        exit,
        0.45
    );

    await ToSignal(tw, Tween.SignalName.Finished);

    player.PlayCurrentIdle();

    doorAnim.Play("closing");

    await ToSignal(
        GetTree().CreateTimer(0.38),
        SceneTreeTimer.SignalName.Timeout
    );

    doorAnim.Play("closed");

    player.SetPhysicsProcess(true);
    player.SetProcessUnhandledInput(true);

    _leaving = false;
}
private async Task ExitToCorridor()
{
    if (_leaving) return;

    var rt = GetNodeOrNull<RoomTransition>(
        "/root/RoomTransition"
    );

    var doorAnim = GetNodeOrNull<AnimatedSprite2D>(
        "Entrance/DoorExitHinge/DoorExitAnim"
    );

    if (rt == null || rt.IsTransitioning)
        return;

    if (doorAnim == null)
    {
        GD.PushError("DoorExitAnim node not found!");
        return;
    }

    _leaving = true;

    player.SetPhysicsProcess(false);
    player.SetProcessUnhandledInput(false);
    player.Velocity = Vector2.Zero;

    // Open the door
    doorAnim.Play("opening");

    await ToSignal(
        GetTree().CreateTimer(0.38),
        SceneTreeTimer.SignalName.Timeout
    );

    if (doorAnim.SpriteFrames.HasAnimation("open"))
        doorAnim.Play("open");

    // Walk towards the exit
    player.FacingDir = "down";
    player.PlayWalk("down");

    Tween tween = CreateTween();

    tween.SetTrans(Tween.TransitionType.Sine);
    tween.SetEase(Tween.EaseType.InOut);

    tween.TweenProperty(
        player,
        "global_position",
        new Vector2(546, 735),
        0.35
    );

    await ToSignal(tween, Tween.SignalName.Finished);

    // Return to corridor
    rt.TransitionTo(
        "res://scenes/corridor.tscn",
        CorridorSpawnId,
        player.HoldingDossier
    );
}

	private bool NearDoor() => player.GlobalPosition.DistanceTo(exit) <= 58;

	public override void _Process(double delta) => UpdateView();

	private void UpdateView()
	{
		hint.Visible = NearDoor() && !_leaving;
		Vector2 view = GetViewportRect().Size;
		float z = Mathf.Min(view.X / room.Size.X, view.Y / room.Size.Y) * (zoomed ? 1.52f : 1f);
		if (z <= 0) return;
		camera.Zoom = Vector2.One * z;
		Vector2 half = view / (2 * z);
		Vector2 center = room.GetCenter();
		Vector2 target = player.GlobalPosition - new Vector2(0, 30);
		if (zoomed && half.X * 2 < room.Size.X)
			center.X = Mathf.Clamp(target.X, room.Position.X + half.X, room.End.X - half.X);
		if (zoomed && half.Y * 2 < room.Size.Y)
			center.Y = Mathf.Clamp(target.Y, room.Position.Y + half.Y, room.End.Y - half.Y);
		camera.GlobalPosition = center;
	}
	public override void _UnhandledInput(InputEvent e)
{
    if (_leaving) return;

    if (e.IsActionPressed("toggle_camera"))
    {
        zoomed = !zoomed;
    }
    else if (e.IsActionPressed("interact")
        && NearDoor()
        && !player.IsBusyTransition())
    {
        _ = ExitToCorridor();
    }
    else if (e is InputEventMouseButton mouse
        && mouse.Pressed
        && mouse.ButtonIndex == MouseButton.Left)
    {
        player.WalkToPoint(GetGlobalMousePosition());
    }
    else return;

    GetViewport().SetInputAsHandled();
}
}
