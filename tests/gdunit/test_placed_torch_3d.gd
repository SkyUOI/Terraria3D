class_name TestPlacedTorch3D
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const EXPECTED_IDS := [
	"Torch", "BlueTorch", "RedTorch", "GreenTorch", "PurpleTorch", "WhiteTorch",
	"YellowTorch", "DemonTorch", "CursedTorch", "IceTorch", "OrangeTorch", "IchorTorch",
	"UltrabrightTorch", "BoneTorch", "RainbowTorch", "PinkTorch", "DesertTorch", "CoralTorch",
	"CorruptTorch", "CrimsonTorch", "HallowedTorch", "JungleTorch", "MushroomTorch", "ShimmerTorch",
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1320.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	return [world, player]

func _make_torch(world: Node, cell: Vector3i, style: int, mount_normal: Vector3i = Vector3i.ZERO):
	var torch = load("res://src/PlacedTorch.cs").new()
	torch.TorchStyle = style
	torch.MountNormal = mount_normal
	torch.position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.0, 0.5))
	torch.add_to_group("placed_torch")
	world.add_child(torch)
	return torch

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

func test_all_24_torches_have_dual_state_3d_models_and_lit_unlit_swap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("placed_torch")

	var base := Vector3i((world.Terrain.to_local(player.global_position)).floor()) + Vector3i(3, 2, 0)
	var placed_torch_script = load("res://src/PlacedTorch.cs")

	for style in range(24):
		var item_id: String = EXPECTED_IDS[style]
		var res_path := "res://src/items/models/%s.res" % item_id
		assert_bool(ResourceLoader.exists(res_path)).override_failure_message(
			"Missing 3D torch model resource " + res_path).is_true()
		var mesh: ArrayMesh = load(res_path)
		assert_bool(mesh != null).is_true()
		assert_int(mesh.get_surface_count()).override_failure_message(
			"Lit torch %s must have 2 surfaces (shaft + Flame)" % item_id).is_equal(2)
		assert_bool(mesh.has_meta("off_mesh")).override_failure_message(
			"Torch %s missing off_mesh metadata" % item_id).is_true()
		var off_mesh: ArrayMesh = mesh.get_meta("off_mesh")
		assert_int(off_mesh.get_surface_count()).is_equal(1)
		assert_bool(mesh.has_meta("inventory_icon")).is_true()
		assert_bool(mesh.has_meta("light_anchor")).is_true()
		assert_bool(mesh.has_meta("voxel_scale")).override_failure_message(
			"Fine torch %s missing voxel_scale metadata" % item_id).is_true()
		assert_float(float(mesh.get_meta("voxel_scale"))).is_equal_approx(0.03125, 0.0005)
		assert_bool(mesh.has_meta("flame_base_y")).override_failure_message(
			"Fine torch %s missing flame_base_y metadata" % item_id).is_true()

		var torch = _make_torch(world, base + Vector3i(style % 6, 0, style / 6), style)
		assert_str(str(torch.IconItemId)).is_equal(item_id)
		assert_bool(bool(torch.Has3DModel)).is_true()
		assert_bool(bool(torch.HasOffMesh)).is_true()
		assert_int(int(torch.LitSurfaceCount)).is_equal(2)
		var model: MeshInstance3D = torch.get_node("TorchPivot/TorchModel")
		assert_bool(model.mesh is ArrayMesh).is_true()
		assert_str(str(model.mesh.resource_name)).is_equal(item_id)
		assert_bool(bool(torch.IsWaterSafe)).is_equal(style in [8, 11, 17])

		# Extinguish: swaps cleanly to 1-surface watertight unlit shaft (no flame).
		torch.SetLit(false)
		assert_bool(bool(torch.IsLit)).is_false()
		assert_str(str(model.mesh.resource_name)).is_equal(item_id + "Off")
		assert_int(int(model.mesh.get_surface_count())).is_equal(1)

		# Relight: restores 2-surface lit model.
		torch.SetLit(true)
		assert_bool(bool(torch.IsLit)).is_true()
		assert_str(str(model.mesh.resource_name)).is_equal(item_id)
		assert_int(int(model.mesh.get_surface_count())).is_equal(2)
		torch.queue_free()

	await get_tree().process_frame
	assert_bool(placed_torch_script != null).is_true()
	await Helper.dispose_world(self, world)

func test_mount_modes_support_reanchor_and_drop_on_support_loss() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("placed_torch")
	await _clear_group("dropped_item")

	var base := Vector3i((world.Terrain.to_local(player.global_position)).floor()) + Vector3i(4, 6, 4)
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	# Clear a clean 7x7x7 test chamber in air.
	for dx in range(-3, 4):
		for dy in range(-3, 4):
			for dz in range(-3, 4):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)

	# 1. Floor mount on solid stone below.
	tool.set_voxel(base + Vector3i(0, -1, 0), stone)
	var floor_torch = _make_torch(world, base, 0, Vector3i.UP)
	assert_int(int(floor_torch.MountMode)).is_equal(0) # Floor
	assert_vector(Vector3(floor_torch.MountNormal)).is_equal(Vector3(0, 1, 0))
	var floor_pivot: Node3D = floor_torch.get_node("TorchPivot")
	assert_float(floor_pivot.basis.y.dot(Vector3.UP)).is_greater(0.99)

	# 2. Side-wall mounts on all 4 cardinal walls lean outward away from the wall.
	var normals := [Vector3i(1, 0, 0), Vector3i(-1, 0, 0), Vector3i(0, 0, 1), Vector3i(0, 0, -1)]
	for idx in range(normals.size()):
		var n: Vector3i = normals[idx]
		var cell := base + Vector3i(2, 0, idx - 2)
		tool.set_voxel(cell, 0)
		tool.set_voxel(cell + Vector3i(0, -1, 0), 0)
		tool.set_voxel(cell - n, stone)
		var wall_torch = _make_torch(world, cell, 1 + idx, n)
		assert_int(int(wall_torch.MountMode)).override_failure_message("Expected SideWall for " + str(n)).is_equal(1)
		assert_vector(Vector3(wall_torch.MountNormal)).is_equal(Vector3(n))
		var pivot: Node3D = wall_torch.get_node("TorchPivot")
		assert_float(pivot.basis.y.dot(Vector3(n))).override_failure_message(
			"Wall torch must tilt outward toward " + str(n)).is_greater(0.35)
		wall_torch.queue_free()
		tool.set_voxel(cell - n, 0)

	# 3. Back-wall mount when only a WallSystem background wall supports the cell (no floor/side solid).
	var back_cell := base + Vector3i(-2, 0, 0)
	var back_solid := back_cell + Vector3i(0, 0, -1)
	tool.set_voxel(back_solid, 0)
	world.Walls.PlaceWall(back_solid, Vector3i(0, 0, 1), "WoodWall")
	var back_torch = _make_torch(world, back_cell, 5, Vector3i(0, 0, 1))
	assert_int(int(back_torch.MountMode)).override_failure_message(
		"Freestanding WallSystem panel should resolve BackWall mount").is_equal(2)
	assert_vector(Vector3(back_torch.MountNormal)).is_equal(Vector3(0, 0, 1))
	back_torch.queue_free()
	world.Walls.RemoveWall(back_solid, Vector3i(0, 0, 1))

	# 4. Support re-anchoring: floor torch next to a stone wall re-anchors onto the wall when floor breaks!
	tool.set_voxel(base + Vector3i(-1, 0, 0), stone)
	tool.set_voxel(base + Vector3i(0, -1, 0), 0)
	assert_bool(bool(floor_torch.CheckSupport(true))).override_failure_message(
		"Torch should re-anchor to adjacent side wall instead of breaking").is_true()
	assert_int(int(floor_torch.MountMode)).is_equal(1) # SideWall
	assert_vector(Vector3(floor_torch.MountNormal)).is_equal(Vector3(1, 0, 0))
	assert_bool(floor_torch.is_queued_for_deletion()).is_false()

	# 5. Remove the remaining side wall -> torch breaks and drops 1x Torch item.
	tool.set_voxel(base + Vector3i(-1, 0, 0), 0)
	assert_bool(bool(floor_torch.CheckSupport(true))).is_false()
	assert_bool(floor_torch.is_queued_for_deletion()).is_true()
	await get_tree().process_frame
	var dropped := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "Torch":
			dropped += int(node.Amount)
	assert_int(dropped).override_failure_message("Unsupported torch should drop its item").is_equal(1)

	await Helper.dispose_world(self, world)

func test_water_rules_wiring_toggle_lighting_and_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("placed_torch")
	await _clear_group("dropped_item")

	var base := Vector3i((world.Terrain.to_local(player.global_position)).floor()) + Vector3i(3, 5, 3)
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for dx in range(-2, 5):
		for dy in range(-1, 4):
			for dz in range(-2, 3):
				tool.set_voxel(base + Vector3i(dx, dy, dz), stone if dy == -1 else 0)

	# 1. Wiring toggles PlacedTorch lit <-> unlit (vanilla Wiring.ToggleTorch) and updates LightingSystem.
	var wired_cell := base + Vector3i(0, 0, 0)
	var switch_cell := base + Vector3i(1, 0, 0)
	var wired_torch = _make_torch(world, wired_cell, 1, Vector3i.UP) # BlueTorch
	world.Wiring.AddDevice(switch_cell, "Switch")
	world.Wiring.PlaceWireColor(switch_cell, 0)
	world.Wiring.PlaceWireColor(wired_cell, 0)
	world.Lighting.RebuildNow()
	var lit_rgb: Color = world.Lighting.GetLocalLightAtCell(wired_cell)
	assert_float(lit_rgb.b).override_failure_message("Lit BlueTorch should emit blue light").is_greater(0.5)
	assert_float(lit_rgb.b).is_greater(lit_rgb.r)

	world.Wiring.TriggerAt(switch_cell)
	assert_bool(bool(wired_torch.IsLit)).override_failure_message("Wire pulse should extinguish torch").is_false()
	assert_str(str(wired_torch.ActiveMeshResourceName)).is_equal("BlueTorchOff")
	world.Lighting.RebuildNow()
	var off_rgb: Color = world.Lighting.GetLocalLightAtCell(wired_cell)
	assert_float(off_rgb.b).override_failure_message("Extinguished torch must emit no light").is_less(0.05)

	world.Wiring.TriggerAt(switch_cell)
	assert_bool(bool(wired_torch.IsLit)).override_failure_message("Second wire pulse should relight torch").is_true()
	assert_str(str(wired_torch.ActiveMeshResourceName)).is_equal("BlueTorch")

	# 1b. Dynamic-color torches (Demon 7, Rainbow 14, Shimmer 23) track DynamicLitCount cleanly.
	var dyn_before: int = int(wired_torch.DynamicLitCountForTest)
	var rainbow_torch = _make_torch(world, base + Vector3i(-1, 0, 0), 14, Vector3i.UP)
	assert_int(int(wired_torch.DynamicLitCountForTest)).is_equal(dyn_before + 1)
	rainbow_torch.SetLit(false)
	assert_int(int(wired_torch.DynamicLitCountForTest)).is_equal(dyn_before)
	rainbow_torch.SetLit(true)
	assert_int(int(wired_torch.DynamicLitCountForTest)).is_equal(dyn_before + 1)
	rainbow_torch.queue_free()
	await get_tree().process_frame
	assert_int(int(wired_torch.DynamicLitCountForTest)).is_equal(dyn_before)

	# 2. Water interaction: normal torches wash away & drop, while Cursed(8)/Ichor(11)/Coral(17) survive underwater.
	var dry_cell := base + Vector3i(2, 0, 0)
	var cursed_cell := base + Vector3i(3, 0, 0)
	var coral_cell := base + Vector3i(4, 0, 0)
	var normal_torch = _make_torch(world, dry_cell, 0, Vector3i.UP)
	var cursed_torch = _make_torch(world, cursed_cell, 8, Vector3i.UP)
	var coral_torch = _make_torch(world, coral_cell, 17, Vector3i.UP)
	world.FluidSystem.SetSimulationCell(dry_cell, 1, 8)    # Water
	world.FluidSystem.SetSimulationCell(cursed_cell, 1, 8) # Water
	world.FluidSystem.SetSimulationCell(coral_cell, 1, 8)  # Water

	assert_bool(bool(normal_torch.CheckLiquid(true))).is_false()
	assert_bool(normal_torch.is_queued_for_deletion()).override_failure_message(
		"Normal torch in water should pop off").is_true()
	assert_bool(bool(cursed_torch.CheckLiquid(true))).is_true()
	assert_bool(cursed_torch.is_queued_for_deletion()).is_false()
	assert_bool(bool(cursed_torch.IsSubmerged)).is_true()
	assert_bool(bool(cursed_torch.IsLit)).is_true()
	assert_bool(bool(coral_torch.CheckLiquid(true))).is_true()
	assert_bool(coral_torch.is_queued_for_deletion()).is_false()
	assert_bool(bool(coral_torch.IsSubmerged)).is_true()

	# 3. Held torch lighting in LightingSystem (isolated from placed torches):
	#    colored torches + underwater suppression vs water torches + Torch God suppression.
	wired_torch.SetLit(false)
	cursed_torch.SetLit(false)
	coral_torch.SetLit(false)
	player.ClearMainInventory()
	player.GiveItem("RedTorch", 1)
	player.SelectItemById("RedTorch")
	world.Lighting.RebuildNow()
	var p_cell := Vector3i((world.Terrain.to_local(player.global_position) + Vector3(0.0, 1.0, 0.0)).floor())
	var held_red: Color = world.Lighting.GetLocalLightAtCell(p_cell)
	assert_float(held_red.r).override_failure_message("Held RedTorch should emit red light").is_greater(0.5)
	assert_float(held_red.r).is_greater(held_red.b)

	# Submerge player in water: RedTorch goes out, IchorTorch stays lit!
	world.FluidSystem.SetSimulationCell(p_cell, 1, 8)
	world.Lighting.RebuildNow()
	var wet_red: Color = world.Lighting.GetLocalLightAtCell(p_cell)
	assert_float(wet_red.r).override_failure_message("Held normal/red torch must extinguish underwater").is_less(0.05)

	player.GiveItem("IchorTorch", 1)
	player.SelectItemById("IchorTorch")
	world.Lighting.RebuildNow()
	var wet_ichor: Color = world.Lighting.GetLocalLightAtCell(p_cell)
	assert_float(wet_ichor.r).override_failure_message("Held IchorTorch must stay lit underwater").is_greater(0.5)
	assert_float(wet_ichor.g).is_greater(0.5)

	# Active Torch God (happyFunTorchTime) suppresses even water-safe held torch light.
	world.TorchGod.StartEventForTest()
	world.Lighting.RebuildNow()
	var god_ichor: Color = world.Lighting.GetLocalLightAtCell(p_cell)
	assert_float(god_ichor.r).override_failure_message("Active Torch God must suppress held torch light").is_less(0.05)
	world.TorchGod.ResetForTest()
	world.FluidSystem.SetSimulationCell(p_cell, 0, 0)
	cursed_torch.SetLit(true)
	coral_torch.SetLit(true)

	# 4. Persistence round-trip via world.SaveAllState() -> fresh world reload preserves
	#    TorchStyle, IsLit=false and MountNormal.
	wired_torch.SetLit(false)
	# The carved floor/water test fixtures are not persisted voxel edits; clear the
	# remaining simulation water so reload does not wash away the normal BlueTorch.
	world.FluidSystem.ClearSimulation()
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var saved_json = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	assert_object(saved_json).is_not_null()
	var found_unlit_blue_json := false
	if saved_json is Dictionary:
		for entry in saved_json.get("Torches", []):
			if int(entry.get("Style", -1)) == 1 and entry.get("Lit", true) == false:
				found_unlit_blue_json = true
	assert_bool(found_unlit_blue_json).override_failure_message(
		"Saved world_state.json should record BlueTorch with Lit=false").is_true()

	await Helper.dispose_world(self, world)
	var reloaded := Helper.spawn_world(self)
	get_tree().current_scene = reloaded
	var reloaded_player: CharacterBody3D = reloaded.get_node("Player")
	assert_bool(await Helper.wait_for_player_floor(self, reloaded_player)).is_true()
	var restored_wired = null
	var restored_cursed = null
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if int(node.TorchStyle) == 1:
				restored_wired = node
			elif int(node.TorchStyle) == 8:
				restored_cursed = node
	assert_bool(restored_wired != null).override_failure_message("Saved BlueTorch should restore").is_true()
	if restored_wired != null:
		assert_bool(bool(restored_wired.IsLit)).override_failure_message("Saved unlit state should restore").is_false()
		assert_str(str(restored_wired.ActiveMeshResourceName)).is_equal("BlueTorchOff")
	assert_bool(restored_cursed != null).override_failure_message("Saved CursedTorch should restore").is_true()

	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	await Helper.dispose_world(self, reloaded)

func test_player_held_3d_torch_all24_placement_and_pickaxe_break() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("placed_torch")
	await _clear_group("dropped_item")

	# 1. First-person 3D held torch viewmodel across styles + underwater & Torch God transitions.
	player.SetThirdPersonView(false)
	var held_samples := ["Torch", "BlueTorch", "RedTorch", "UltrabrightTorch", "DemonTorch", "RainbowTorch", "CursedTorch"]
	for item_id in held_samples:
		player.ClearMainInventory()
		player.GiveItem(item_id, 2)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(item_id).is_true()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(bool(player.HeldItemUsesVoxelModel)).override_failure_message(
			"Held %s should use 3D voxel model" % item_id).is_true()
		assert_bool(bool(player.HeldItemViewModelVisible)).override_failure_message(item_id).is_true()
		assert_str(str(player.HeldItemViewModelMeshName)).override_failure_message(item_id).is_equal(item_id)
		assert_bool(bool(player.HeldTorchIsLit)).override_failure_message(item_id).is_true()
		assert_bool(bool(player.HandTorchLightVisible)).override_failure_message(item_id).is_true()

	# Check colored hand OmniLight3D tint for BlueTorch vs RedTorch.
	player.ClearMainInventory()
	player.GiveItem("BlueTorch", 1)
	player.SelectItemById("BlueTorch")
	await get_tree().process_frame
	var blue_hand: Color = player.HandTorchLightColor
	assert_float(blue_hand.b).override_failure_message("BlueTorch hand light should be blue").is_greater(blue_hand.r)

	# Submerge player: normal Torch switches to TorchOff & extinguishes hand light;
	# CursedTorch stays CursedTorch & keeps hand light on!
	var p_cell := Vector3i((world.Terrain.to_local(player.global_position) + Vector3(0.0, 1.0, 0.0)).floor())
	world.FluidSystem.SetSimulationCell(p_cell, 1, 8)
	player.ClearMainInventory()
	player.GiveItem("Torch", 2)
	player.SelectItemById("Torch")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.HeldTorchIsLit)).override_failure_message("Held Torch should extinguish underwater").is_false()
	assert_bool(bool(player.HandTorchLightVisible)).is_false()
	assert_str(str(player.HeldItemViewModelMeshName)).is_equal("TorchOff")

	player.ClearMainInventory()
	player.GiveItem("CursedTorch", 2)
	player.SelectItemById("CursedTorch")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.HeldTorchIsLit)).override_failure_message("Held CursedTorch should stay lit underwater").is_true()
	assert_bool(bool(player.HandTorchLightVisible)).is_true()
	assert_str(str(player.HeldItemViewModelMeshName)).is_equal("CursedTorch")

	# Active Torch God suppresses even held CursedTorch flame & hand light.
	world.TorchGod.set_physics_process(false)
	world.TorchGod.StartEventForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.HeldTorchIsLit)).override_failure_message("Torch God must extinguish held CursedTorch").is_false()
	assert_bool(bool(player.HandTorchLightVisible)).is_false()
	assert_str(str(player.HeldItemViewModelMeshName)).is_equal("CursedTorchOff")
	world.TorchGod.ResetForTest()
	world.FluidSystem.SetSimulationCell(p_cell, 0, 0)

	# Switching back to DirtBlock cleanly restores QuadMesh and hides hand light.
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 1)
	player.SelectItemById("DirtBlock")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.HeldItemUsesVoxelModel)).is_false()
	assert_bool(bool(player.HandTorchLightVisible)).is_false()

	# 2. All-24 placement via Player.PlaceSelectedBlockAt: floor, side wall, liquid rules, duplicate guard, ceiling reject.
	var base := Vector3i((world.Terrain.to_local(player.global_position)).floor()) + Vector3i(3, 4, 3)
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for dx in range(-2, 6):
		for dy in range(-2, 4):
			for dz in range(-2, 3):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)
	# Floor row at dy = -1 and side wall pillar at dx = -1, dy = 1.
	for dx in range(0, 5):
		tool.set_voxel(base + Vector3i(dx, -1, 0), stone)
	tool.set_voxel(base + Vector3i(-1, 1, 0), stone)

	# Place UltrabrightTorch (Material category in ItemRegistry) on floor.
	player.ClearMainInventory()
	player.GiveItem("UltrabrightTorch", 2)
	player.SelectItemById("UltrabrightTorch")
	assert_bool(player.PlaceSelectedBlockAt(base + Vector3i(0, 0, 0), Vector3i.UP)).override_failure_message(
		"UltrabrightTorch should place on floor").is_true()
	assert_int(int(player.CountInventoryItem("UltrabrightTorch"))).is_equal(1)
	# Duplicate cell rejected.
	assert_bool(player.PlaceSelectedBlockAt(base + Vector3i(0, 0, 0), Vector3i.UP)).override_failure_message(
		"Duplicate torch in occupied cell must fail").is_false()

	# Place DemonTorch on side wall face (+X normal from wall at x=-1).
	player.ClearMainInventory()
	player.GiveItem("DemonTorch", 1)
	player.SelectItemById("DemonTorch")
	assert_bool(player.PlaceSelectedBlockAt(base + Vector3i(0, 1, 0), Vector3i(1, 0, 0))).override_failure_message(
		"DemonTorch should mount on side wall").is_true()

	# Reject ceiling underside placement when no floor/side/back support exists.
	player.ClearMainInventory()
	player.GiveItem("BlueTorch", 2)
	player.SelectItemById("BlueTorch")
	assert_bool(player.PlaceSelectedBlockAt(base + Vector3i(2, 2, 0), Vector3i.DOWN)).override_failure_message(
		"Unsupported ceiling torch placement must be rejected").is_false()

	# Liquid placement: normal Torch rejected in water, CursedTorch allowed in water.
	var water_cell := base + Vector3i(3, 0, 0)
	world.FluidSystem.SetSimulationCell(water_cell, 1, 8)
	player.ClearMainInventory()
	player.GiveItem("Torch", 1)
	player.SelectItemById("Torch")
	assert_bool(player.PlaceSelectedBlockAt(water_cell, Vector3i.UP)).override_failure_message(
		"Normal Torch must not place underwater").is_false()
	player.ClearMainInventory()
	player.GiveItem("CursedTorch", 1)
	player.SelectItemById("CursedTorch")
	assert_bool(player.PlaceSelectedBlockAt(water_cell, Vector3i.UP)).override_failure_message(
		"CursedTorch must place underwater").is_true()
	world.FluidSystem.SetSimulationCell(water_cell, 0, 0)

	# Verify DemonTorch resolved SideWall and UltrabrightTorch resolved style 12.
	var placed_ultra = null
	var placed_demon = null
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if int(node.TorchStyle) == 12:
				placed_ultra = node
			elif int(node.TorchStyle) == 7:
				placed_demon = node
	assert_object(placed_ultra).is_not_null()
	assert_object(placed_demon).is_not_null()
	if placed_demon != null:
		assert_int(int(placed_demon.MountMode)).is_equal(1)
		assert_vector(Vector3(placed_demon.MountNormal)).is_equal(Vector3(1, 0, 0))

	# 3. Pickaxe mining breaks a placed torch under the crosshair and drops its matching item.
	var player_cell := Vector3i((world.Terrain.to_local(player.global_position)).floor())
	for dx in range(1, 5):
		for dy in range(0, 4):
			for dz in range(-1, 2):
				tool.set_voxel(player_cell + Vector3i(dx, dy, dz), 0)
	var mine_cell := player_cell + Vector3i(3, 1, 0)
	tool.set_voxel(mine_cell + Vector3i(0, -1, 0), stone)
	player.ClearMainInventory()
	player.GiveItem("BlueTorch", 1)
	player.SelectItemById("BlueTorch")
	assert_bool(player.PlaceSelectedBlockAt(mine_cell, Vector3i.UP)).is_true()
	var target_torch = null
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and int(node.TorchStyle) == 1:
			target_torch = node
	assert_object(target_torch).is_not_null()
	var cam: Camera3D = player.get_node("FollowPlayer")
	cam.look_at(target_torch.global_position + Vector3(0.0, 0.25, 0.0), Vector3.UP)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectItemById("CopperPickaxe")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(target_torch.is_queued_for_deletion()).override_failure_message(
		"CopperPickaxe strike should break aimed BlueTorch").is_true()
	await get_tree().process_frame
	var blue_dropped := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "BlueTorch":
			blue_dropped += int(node.Amount)
	assert_int(blue_dropped).override_failure_message("Breaking BlueTorch should drop 1x BlueTorch").is_equal(1)

	await Helper.dispose_world(self, world)
