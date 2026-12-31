extends SceneTree

# Verifies voxel RGB lighting propagation against vanilla LightingEngine decay (0.91 air / 0.56 solid):
# sunlight exposure, sealed underground darkness, torch falloff/occlusion, hand torch emitter,
# static/simulated lava color, removal refresh, and no per-torch OmniLight3D.

var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func cell_to_world(cell: Vector3i) -> Vector3:
	return current_scene.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func build_room(center: Vector3i) -> void:
	var tool: VoxelTool = current_scene.Terrain.get_voxel_tool()
	var stone: int = current_scene.GetBlockModel("Stone")
	for dx in range(-5, 6):
		for dy in range(-2, 5):
			for dz in range(-5, 6):
				var c := center + Vector3i(dx, dy, dz)
				var interior: bool = abs(dx) <= 4 and dy >= 0 and dy <= 2 and abs(dz) <= 4
				if interior:
					tool.set_voxel(c, 0)
				elif abs(dx) == 5 or dy == -2 or dy == 4 or abs(dz) == 5:
					tool.set_voxel(c, stone)

func find_torch_at(cell: Vector3i):
	var target: Vector3 = current_scene.Terrain.to_global(Vector3(cell.x + 0.5, cell.y, cell.z + 0.5))
	for node in get_nodes_in_group("placed_torch"):
		if node is Node3D and node.global_position.distance_to(target) < 0.2:
			return node
	return null

func run_checks():
	var lighting = current_scene.Lighting
	var base := Vector3i((player.global_position / 0.5).floor())
	if lighting == null:
		return fail("LightingSystem node missing.")
	if not lighting.HasLightVolume:
		lighting.RebuildNow()
	if not lighting.HasLightVolume:
		return fail("LightingSystem did not create its 3D light texture.")

	# 1. Surface open sky gets full sunlight exposure; no local light at spawn before selecting a torch.
	var surface_sun: float = lighting.GetSunlightAtCell(base)
	if surface_sun < 0.95:
		return fail("Surface air cell should have full sunlight exposure, got %.3f." % surface_sun)
	if lighting.GetLocalLightAtCell(base).r > 0.01:
		# Existing world torches are far from spawn, so the player cell should be dark locally.
		return fail("Unexpected local light at spawn cell.")

	# 2. Carve an enclosed stone room underground; it must be dark without light sources.
	var room := base + Vector3i(10, -14, 10)
	build_room(room)
	lighting.RebuildNow()
	var dark: Color = lighting.GetLocalLightAtCell(room)
	var room_sun: float = lighting.GetSunlightAtCell(room)
	if dark.r > 0.01 or dark.g > 0.01 or dark.b > 0.01:
		return fail("Sealed underground room should start dark, got %s." % str(dark))
	if room_sun > 0.08:
		return fail("Sealed underground room received too much sunlight: %.3f." % room_sun)

	# 3. Place a Torch: source cell gets vanilla torch RGB (1, 0.95, 0.8), air decay 0.91 per step.
	var torch_cell := room + Vector3i(-3, 0, -2)
	player.GiveItem("Torch", 2)
	if not player.SelectItemById("Torch"):
		return fail("Could not select Torch.")
	if not player.PlaceSelectedBlockAt(torch_cell):
		return fail("Could not place torch inside underground room.")
	var torch_node = find_torch_at(torch_cell)
	if torch_node == null:
		return fail("Placed torch node was not found in placed_torch group.")
	if torch_node.find_children("*", "OmniLight3D", true, false).size() > 0:
		return fail("PlacedTorch still owns a per-torch OmniLight3D.")
	lighting.RebuildNow()
	var src: Color = lighting.GetLocalLightAtCell(torch_cell)
	if abs(src.r - 1.0) > 0.03 or abs(src.g - 0.95) > 0.03 or abs(src.b - 0.8) > 0.03:
		return fail("Torch source color does not match vanilla TorchColor(Torch): %s." % str(src))
	var step1: Color = lighting.GetLocalLightAtCell(torch_cell + Vector3i(1, 0, 0))
	var step3: Color = lighting.GetLocalLightAtCell(torch_cell + Vector3i(3, 0, 0))
	if step1.r < 0.85 or step1.r > 0.95:
		return fail("Torch 1-cell air falloff expected ~0.91, got %.3f." % step1.r)
	if not (step3.r < step1.r and step3.r > 0.65):
		return fail("Torch 3-cell air falloff is wrong: %.3f -> %.3f." % [step1.r, step3.r])
	if abs(step1.r - src.r * 0.91) > 0.03:
		return fail("Torch air decay is not 0.91 (src=%.3f step1=%.3f)." % [src.r, step1.r])

	# 4. Solid wall blocks/attenuates torch light (solid decay 0.56).
	var tool: VoxelTool = current_scene.Terrain.get_voxel_tool()
	var stone_model: int = current_scene.GetBlockModel("Stone")
	for dz in range(-4, 5):
		for dy in range(0, 3):
			tool.set_voxel(torch_cell + Vector3i(2, dy, dz), stone_model)
	lighting.RebuildNow()
	var behind_wall: Color = lighting.GetLocalLightAtCell(torch_cell + Vector3i(3, 0, 0))
	if behind_wall.r >= 0.6 or behind_wall.r <= 0.25:
		return fail("Solid wall should attenuate torch light to ~0.46, got %.3f." % behind_wall.r)

	# 5. Removing the torch rebuilds the grid back to darkness.
	torch_node.queue_free()
	await process_frame
	await process_frame
	lighting.RebuildNow()
	if lighting.GetLocalLightAtCell(torch_cell).r > 0.01:
		return fail("Removed torch still leaves local light behind.")

	# 6. Held Torch emits local light near the player; selecting a non-torch item clears it.
	if not player.SelectItemById("Torch"):
		return fail("Could not reselect Torch for hand light test.")
	lighting.RebuildNow()
	var hand_cell := base + Vector3i(0, 1, 0)
	var hand_light: Color = lighting.GetLocalLightAtCell(hand_cell)
	if hand_light.r < 0.9 or hand_light.g < 0.85:
		return fail("Held torch did not seed local light near the player: %s." % str(hand_light))
	player.GiveItem("StoneBlock", 1)
	if not player.SelectItemById("StoneBlock"):
		return fail("Could not select StoneBlock to clear hand torch.")
	lighting.RebuildNow()
	if lighting.GetLocalLightAtCell(hand_cell).r > 0.01:
		return fail("Hand torch light remained after switching away from Torch.")

	# 7. Static lava volume emits vanilla lava RGB (0.55, 0.33, 0.11), attenuated 0.91 in air.
	var lava_start := room + Vector3i(1, 0, -3)
	var local_center := Vector3(lava_start.x + 1.5, lava_start.y + 0.5, lava_start.z + 1.5)
	var lava_center: Vector3 = current_scene.Terrain.to_global(local_center)
	var lava_size := Vector3(3.0, 1.0, 3.0) * 0.5
	current_scene.FluidSystem.AddFluidBox("LightingTestLava", 2, lava_center, lava_size)
	lighting.RebuildNow()
	var lava_src: Color = lighting.GetLocalLightAtCell(lava_start)
	if lava_src.r < 0.5 or lava_src.g < 0.28 or lava_src.b < 0.08:
		return fail("Static lava did not emit expected RGB light: %s." % str(lava_src))
	if not (lava_src.r > lava_src.g and lava_src.g > lava_src.b):
		return fail("Lava light should be warm orange (R>G>B): %s." % str(lava_src))
	var lava_near: Color = lighting.GetLocalLightAtCell(lava_start + Vector3i(-1, 0, 0))
	var lava_far: Color = lighting.GetLocalLightAtCell(lava_start + Vector3i(-4, 0, 0))
	if lava_near.r < 0.42 or lava_near.r > 0.6 or lava_near.r <= lava_near.g * 1.3:
		return fail("Lava neighbor light is not orange/attenuated correctly: %s." % str(lava_near))
	if not (lava_far.r < lava_near.r and lava_far.r > 0.2):
		return fail("Lava light did not decay over air cells: near=%.3f far=%.3f." % [lava_near.r, lava_far.r])

	# 8. Simulated lava cells also seed the grid (same orange emission).
	var sim_cell := room + Vector3i(-3, 0, 3)
	current_scene.FluidSystem.AddSimulationSource(cell_to_world(sim_cell), 2, 8)
	lighting.RebuildNow()
	var sim_light: Color = lighting.GetLocalLightAtCell(sim_cell)
	if sim_light.r < 0.5 or sim_light.g < 0.28 or sim_light.b > 0.2:
		return fail("Simulated lava cell did not emit orange light: %s." % str(sim_light))

	print("Voxel RGB sunlight, torch falloff/occlusion, hand torch, and lava light passed! last_rebuild=%.1fms" % lighting.LastRebuildMs)
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(1.0).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(0)

func fail(reason: String):
	push_error("LIGHTING_FAIL: " + reason)
	quit(1)
