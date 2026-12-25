# Red Thread — `2nd office` Room & Corridor Handoff

## 1. Setup & Branch
- **Clone:**
  ```bash
  git clone -b feature/team-a-office https://github.com/Astro-peek/red_thread.git
  ```
- **Requirements:** **Godot 4.7.2 .NET (C#)** + **.NET 8 SDK**
- **Open project:** `2nd office/project.godot` (C# only — no GDScript).
- **Workflow:** Work on `feature/team-a-office` (don't merge to `main` yet). Always `git pull` before editing shared files like `corridor.tscn` / `Corridor.cs`.

---

## 2. Folder Layout (`2nd office/`)
- `scenes/` — Room `.tscn` scenes (`lobby`, `corridor`, `director_office`, `interrogation_room`, `observation_room`)
- `scripts/core/` — Shared systems (reuse as-is):
  - `ArnavController.cs` — 8-dir WASD + click-to-walk A* pathfinding, `E` to interact, `C`/`Tab` camera zoom
  - `OfficeInteractable.cs` — Reusable `Area2D` for doors, props, keypads, seats
  - `RoomTransition.cs` — Autoload (`/root/RoomTransition`) handling fade transitions + spawn IDs
- `scripts/rooms/` — One C# script per room
- `assets/rooms/<room_name>/` — Put your room's PNGs here
- `resources/` — Shared `SpriteFrames` (`.tres`) for Aarav and doors

---

## 3. Corridor Doors Ready to Connect
The Corridor (`2000×667`) already has placeholder `OfficeInteractable` nodes for the 4 remaining rooms:

| Room | `object_id` in `corridor.tscn` | Wall | Corridor Entry Pos | Facing on Enter | Facing on Return to Corridor |
|---|---|---|---|---|---|
| **Evidence Room (R-101)** | `door_evidence_r101` | North | `(265, 290)` | `"up"` | `"down"` |
| **Forensics Lab (R-102)** | `door_forensics_r102` | North | `(693, 290)` | `"up"` | `"down"` |
| **Detectives Dept. (R-103)** | `door_detectives_r103` | North | `(1306, 290)` | `"up"` | `"down"` |
| **Briefing Room (R-201)** | `door_briefing_r201` | South | `(263, 396)` | `"down"` | `"up"` |

*(Already connected: `R-104` Director's Office, `R-301` Interrogation Room, `R-302` Observation Room, and Main Lobby.)*

---

## 4. Building a New Room (Recommended Template)
Copy **`scenes/observation_room.tscn`** + **`scripts/rooms/ObservationRoom.cs`** as a starting template (it's the cleanest single-door room).

Keep this scene structure & collision setup so `ArnavController` works automatically:
- **`Furniture`** (`y_sort_enabled = true`) containing `Arnav` (`ArnavController.cs`) and your furniture sprites
- **Aarav sprite:** Uses `resources/arnav_sprite_frames.tres` (`texture_filter = Nearest`, canvas `96×128`, feet offset `(-48, -120)` at scale `1.0`). *(Note: Aarav currently has pixelated walking + idle sprites only; other animations come later and `ArnavController` falls back safely.)*
- **Aarav exports:** Set `room_size` to your room's pixel size and `nav_bounds` to the walkable floor `Rect2` (used by click-to-walk A*).
- **Collision layers:**
  - Layer `1` — Walls & door blockers (`StaticBody2D`)
  - Layer `2` — Player (`Arnav`, `collision_mask = 5`)
  - Layer `4` — Furniture colliders (`StaticBody2D`)
  - Layer `8` — `OfficeInteractable` (`Area2D`, detected by `Arnav/InteractionSensor`)
- **Spawn marker:** Add a `Marker2D` named `SpawnFromCorridor` just inside your room's entrance (not on the door blocker).

---

## 5. Connecting Your Room ↔ Corridor

### A. Inside your new room script (`scripts/rooms/<YourRoom>.cs`)
1. **On `_Ready()`**, spawn Aarav and consume the transition state:
   ```csharp
   _arnav.GlobalPosition = _spawnFromCorridor.GlobalPosition;
   RoomTransition rt = GetNodeOrNull<RoomTransition>("/root/RoomTransition");
   if (rt != null)
   {
       rt.ConsumeSpawnId();
       _arnav.HoldingDossier = rt.ConsumeCarriedDossier(_arnav.HoldingDossier);
   }
   _arnav.FacingDir = "down"; // or "up" depending on where your door is
   _arnav.PlayCurrentIdle();
   ```
2. **On exiting back to Corridor**, pass a unique `spawnId` (e.g. `"from_evidence"`):
   ```csharp
   RoomTransition rt = GetNodeOrNull<RoomTransition>("/root/RoomTransition");
   rt?.TransitionTo("res://scenes/corridor.tscn", "from_evidence", _arnav.HoldingDossier);
   ```

### B. In `scenes/corridor.tscn` & `scripts/rooms/Corridor.cs`
1. **Add a spawn `Marker2D`** in `corridor.tscn` right in front of your door (e.g. `SpawnFromEvidence` at `(265, 294)` for north doors, or `(263, 392)` for `R-201`).
2. *(Optional door swing visual)* Add an `AnimatedSprite2D` under `WallFixtures` reusing `resources/corridor_r104_door_frames.tres` (north doors) or `resources/corridor_south_door_frames.tres` (south door `R-201`).
3. **In `Corridor.cs` `_Ready()`**, handle your spawn ID:
   ```csharp
   else if (incomingSpawn == "from_evidence" && _spawnFromEvidence != null)
   {
       _arnav.GlobalPosition = _spawnFromEvidence.GlobalPosition;
       _arnav.FacingDir = "down"; // use "up" for R-201 (south wall)
   }
   ```
4. **In `Corridor.cs` `ContextualVerb()`**, add your prompt text:
   ```csharp
   "door_evidence_r101" => "Enter Evidence Room (R-101)",
   ```
5. **In `Corridor.cs` `HandleInteraction()`**, replace your room's placeholder `case` (currently grouped under `locked_wing = true`) to call:
   ```csharp
   RoomTransition rt = GetNodeOrNull<RoomTransition>("/root/RoomTransition");
   rt?.TransitionTo("res://scenes/evidence_room.tscn", "from_corridor", _arnav != null && _arnav.HoldingDossier);
   ```
   *(Or call `EnterSouthRoomSequence(...)` for `R-201`, or copy `EnterDirectorOfficeSequence()` for north doors `R-101/R-102/R-103`.)*

---

## 6. Quick Rules to Avoid Breakage
- Keep your room self-contained in `scenes/<room>.tscn`, `scripts/rooms/<Room>.cs`, and `assets/rooms/<room>/` so teammates don't get merge conflicts.
- Coordinate before editing `corridor.tscn` / `Corridor.cs` (only 1 person at a time, or pull right before wiring your door).
- Do not edit `InterrogationRoom` or the sealed west/east walls of `Lobby` (no direct lobby doors to Briefing/Interrogation).
- Always run **Build** in Godot (or `dotnet build CibOffice.csproj` inside `2nd office/`) and test walking **Corridor → Your Room → Corridor** before pushing.
