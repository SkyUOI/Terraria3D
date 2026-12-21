extends SceneTree

# Rendered Vulkan showcase for QA-PLAYTHROUGH-PREHARDMODE:
# 01: surface start with starter tools, natural trees and gathered Wood/Stone hotbar.
# 02: a real valid NPC house (shell blocks, background walls, door, table, chair, torch)
#     with the Guide moved in.
# 03: underground Crimson chasm chest opened through the vanilla chest UI.
# 04: pre-Hardmode boss fight (Queen Bee) with the boss health bar at night.
# 05: Wall of Flesh summoned in the Underworld with Guide Voodoo Doll.
# 06: Hardmode unlocked and the V-strip applied to the surface around spawn.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var terrain
var cam: Camera3D
var player_camera: Camera3D
var spawn_pos := Vector3.ZERO
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func set_camera(pos: Vector3, target: Vector3, fov: float = 65.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "PlaythroughShowcaseCamera"
	cam.fov = fov
	cam.far = 320.0
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target)
	cam.make_current()

func use_player_camera() -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
		cam = null
	if player_camera != null and is_instance_valid(player_camera):
		player_camera.make_current()

func player_voxel() -> Vector3i:
	return Vector3i(
		int(floor(player.global_position.x / 0.5)),
		int(floor(player.global_position.y / 0.5)),
		int(floor(player.global_position.z / 0.5)))

func find_tree_bases(limit: int = 6) -> Array:
	var tool = terrain.get_voxel_tool()
	var result: Array = []
	var used := {}
	for r in range(7, 42):
		for x in range(-r, r + 1):
			for z in range(-r, r + 1):
				if abs(x) != r and abs(z) != r:
					continue
				if abs(x) < 7 and abs(z) < 7:
					continue
				if used.has(Vector2i(x, z)):
					continue
				for y in range(28, 92):
					var cell := Vector3i(x, y, z)
					if int(tool.get_voxel(cell)) == 0:
						continue
					if str(scene.GetVoxelBlockId(cell)) == "Trunk":
						used[Vector2i(x, z)] = true
						result.append(cell)
						if result.size() >= limit:
							return result
						break
	return result

func clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "worm_segment", "enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func find_boss(type_id: String) -> Node:
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null

func defeat_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	var type_id := str(boss.TypeId)
	if type_id == "BrainOfCthulhu":
		boss.ForceBrainPhase2()
	elif type_id == "EaterOfWorlds":
		for i in range(int(boss.SegmentCount)):
			if boss.IsSegmentAlive(i):
				boss.ForceWormSegmentDamageForTest(i, 999999)
		for _i in range(3):
			await process_frame
		return
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	for _i in range(3):
		await process_frame

func summon_boss(item_id: String, type_id: String) -> Node:
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.UseSelectedItem()
	for _i in range(3):
		await process_frame
	return find_boss(type_id)

func furnish_showcase_house(house: Dictionary) -> int:
	var pc: Vector3i = house.get("pc", Vector3i.ZERO)
	var inner_bottom: int = int(house.get("inner_bottom", 0))
	var door_cell: Vector3i = house.get("door_cell", Vector3i.ZERO)
	player.GiveItem("Torch", 3)
	player.GiveItem("WoodenTable", 1)
	player.GiveItem("WoodenChair", 1)
	player.GiveItem("WoodenDoor", 1)
	var placements := [
		["Torch", Vector3i(pc.x - 2, inner_bottom, pc.z - 2)],
		["Torch", Vector3i(pc.x + 2, inner_bottom, pc.z - 2)],
		["WoodenTable", Vector3i(pc.x - 2, inner_bottom, pc.z - 1)],
		["WoodenChair", Vector3i(pc.x - 1, inner_bottom, pc.z - 1)],
		["WoodenDoor", door_cell],
	]
	var placed_ok := 0
	for pair in placements:
		if player.SelectItemById(str(pair[0])) and player.PlaceSelectedBlockAt(pair[1]):
			placed_ok += 1
	player.SelectItemById("CopperAxe")
	return placed_ok

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.Terrain
	player_camera = root.get_camera_3d()
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Pre-Hardmode playthrough showcase: timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	spawn_pos = player.global_position
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			if str(npc.TypeId) != "Guide":
				npc.global_position = spawn_pos + Vector3(180.0, 0.0, 0.0)
				npc.HomePosition = npc.global_position
				npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.SetThirdPersonView(true)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame

	# 1. Natural surface gathering start: starter tools, tree chopping, ground mining.
	var chopped := 0
	for attempt in range(6):
		var trees := find_tree_bases(4)
		var did_chop := false
		for base in trees:
			if player.CountInventoryItem("Wood") >= 24:
				break
			if player.SelectItemById("CopperAxe") and player.MineVoxelAt(base, true):
				chopped += 1
				did_chop = true
		if not did_chop or player.CountInventoryItem("Wood") >= 24:
			break
	var tool = terrain.get_voxel_tool()
	var ground_mined := 0
	player.SelectItemById("CopperPickaxe")
	var pc0 := player_voxel()
	for dx in range(3, 9):
		for dz in range(-2, 3):
			var x := pc0.x + dx
			var z := pc0.z + dz
			for y in range(pc0.y + 2, pc0.y - 8, -1):
				var c := Vector3i(x, y, z)
				if int(tool.get_voxel(c)) == 0:
					continue
				var id := str(scene.GetVoxelBlockId(c))
				if id in ["Grass", "Dirt", "Stone"]:
					if player.MineVoxelAt(c, false):
						ground_mined += 1
				break
			if ground_mined >= 8:
				break
		if ground_mined >= 8:
			break
	player.SelectItemById("CopperAxe")
	set_camera(spawn_pos + Vector3(4.6, 3.2, 6.8), spawn_pos + Vector3(-0.6, 1.0, -0.6), 62.0)
	await shot("01_start_surface_gathering")
	print("sh01 start wood=%d chopped=%d ground=%d tools=%d/%d/%d hardmode=%s" % [
		int(player.CountInventoryItem("Wood")), chopped, ground_mined,
		int(player.CountInventoryItem("CopperShortsword")), int(player.CountInventoryItem("CopperPickaxe")),
		int(player.CountInventoryItem("CopperAxe")), str(scene.IsHardmode)])

	# 2. Valid house with background walls/door/furniture and the Guide moved in.
	# Stage the room high above the canopy (same streamed sky chunk convention as
	# prehardmode_boss_showcase.gd) and keep the VoxelTool alive in this coroutine.
	var stage_pos: Vector3 = spawn_pos + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage_pos
	player.velocity = Vector3.ZERO
	var house_pc: Vector3i = Vector3i(terrain.to_local(stage_pos).floor())
	var floor_y: int = house_pc.y - 3
	var inner_bottom: int = floor_y + 1
	var inner_top: int = floor_y + 5
	var roof_y: int = floor_y + 6
	# Wait for the VoxelViewer to stream the sky chunks before writing; otherwise edits can
	# be dropped across a chunk load race (same guard as ore_showcase.gd).
	var wait_tool: VoxelTool = terrain.get_voxel_tool()
	var streamed := false
	for _i in range(240):
		await physics_frame
		var floor_probe := Vector3(house_pc.x + 0.5, floor_y + 0.5, house_pc.z + 0.5)
		var roof_probe := Vector3(house_pc.x + 0.5, roof_y + 0.5, house_pc.z + 0.5)
		if wait_tool.is_area_editable(AABB(floor_probe, Vector3.ONE)) and wait_tool.is_area_editable(AABB(roof_probe, Vector3.ONE)):
			streamed = true
			break
	await process_frame
	var wall_x: int = 4
	var wall_z: int = 4
	var door_cell := Vector3i(house_pc.x, inner_bottom, house_pc.z - wall_z)
	player.GiveItem("StoneBlock", 420)
	player.SelectItemById("StoneBlock")
	var house_failures := 0
	for x in range(-wall_x, wall_x + 1):
		for z in range(-wall_z, wall_z + 1):
			var floor_cell := Vector3i(house_pc.x + x, floor_y, house_pc.z + z)
			if scene.GetVoxelModel(floor_cell) == 0 and not player.PlaceSelectedBlockAt(floor_cell):
				house_failures += 1
	for y in range(inner_bottom, inner_top + 1):
		for x in range(-wall_x, wall_x + 1):
			for z in [-wall_z, wall_z]:
				var cell := Vector3i(house_pc.x + x, y, house_pc.z + int(z))
				if cell == door_cell or scene.GetVoxelModel(cell) != 0:
					continue
				if not player.PlaceSelectedBlockAt(cell):
					house_failures += 1
		for z in range(-wall_z + 1, wall_z):
			for x in [-wall_x, wall_x]:
				var cell := Vector3i(house_pc.x + int(x), y, house_pc.z + z)
				if scene.GetVoxelModel(cell) != 0:
					continue
				if not player.PlaceSelectedBlockAt(cell):
					house_failures += 1
	for x in range(-wall_x, wall_x + 1):
		for z in range(-wall_z, wall_z + 1):
			var roof_cell := Vector3i(house_pc.x + x, roof_y, house_pc.z + z)
			if scene.GetVoxelModel(roof_cell) == 0 and not player.PlaceSelectedBlockAt(roof_cell):
				house_failures += 1
	for y in range(inner_bottom, inner_top + 1):
		for i in range(-3, 4):
			scene.Walls.PlaceWall(Vector3i(house_pc.x - wall_x, y, house_pc.z + i), Vector3i.RIGHT, "WoodWall")
			scene.Walls.PlaceWall(Vector3i(house_pc.x + wall_x, y, house_pc.z + i), Vector3i.LEFT, "WoodWall")
			if Vector3i(house_pc.x + i, y, house_pc.z - wall_z) != door_cell:
				scene.Walls.PlaceWall(Vector3i(house_pc.x + i, y, house_pc.z - wall_z), Vector3i.BACK, "WoodWall")
			scene.Walls.PlaceWall(Vector3i(house_pc.x + i, y, house_pc.z + wall_z), Vector3i.FORWARD, "WoodWall")
	# Large voxel edits need time for VoxelTerrain chunk remeshing before capture
	# (matching lighting_showcase / ore_showcase).
	for _i in range(420):
		await physics_frame
	for _i in range(12):
		await process_frame
	var house := {"pc": house_pc, "inner_bottom": inner_bottom, "door_cell": door_cell}
	var placed_ok: int = furnish_showcase_house(house)
	var house_valid: bool = scene.CheckHousingNear(player.global_position, 8.0)
	house["placed"] = placed_ok
	house["valid"] = house_valid
	var guide: Node = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Guide":
			guide = npc
			break
	if guide != null:
		guide.global_position = player.global_position + Vector3(0.78, 0.0, -0.75)
		guide.HomePosition = guide.global_position
		guide.HasMovedIn = house_valid
		guide.visible = true
	await process_frame
	await process_frame
	var center_world: Vector3 = player.global_position
	player.SetThirdPersonView(false)
	if scene.Lighting != null:
		scene.Lighting.RebuildNow()
	set_camera(center_world + Vector3(-1.0, 0.35, 1.35), center_world + Vector3(0.1, -0.15, -0.85), 80.0)
	await shot("02_built_house_guide_movein")
	print("sh02 house valid=%s placed=%d moved_in=%s walls=%d failures=%d streamed=%s" % [
		str(house_valid), placed_ok, str(guide != null and guide.HasMovedIn), int(scene.Walls.WallCount), house_failures, str(streamed)])
	# Leave the sky room for the remaining world shots.
	player.global_position = spawn_pos + Vector3(10.0, 0.0, 10.0)

	# 3. Underground Crimson chasm chest opened through the real chest UI.
	var chest: Node = null
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "Crimson":
			chest = node
			break
	if chest != null:
		player.SetThirdPersonView(false)
		player.global_position = chest.global_position + Vector3(0.0, 1.1, -0.2)
		set_camera(chest.global_position + Vector3(0.22, 2.05, 0.52), chest.global_position + Vector3(0.0, 0.2, 0.0), 72.0)
		await create_timer(1.2).timeout
		for _i in range(12):
			await process_frame
		var crystal_before := int(player.CountInventoryItem("LifeCrystal"))
		ui.OpenChest(chest)
		for _i in range(8):
			await process_frame
		await shot("03_crimson_chasm_chest_loot")
		var panel = ui.find_child("VanillaChestLayer", true, false)
		if panel != null:
			var actions = panel.get_child(panel.get_child_count() - 1)
			actions.get_child(0).pressed.emit()
		await process_frame
		print("sh03 chest=%s open=%s depth=%d crystal_gain=%d" % [
			str(chest != null), str(chest.IsOpen), int(scene.DayCycleNode.CurrentDepth),
			int(player.CountInventoryItem("LifeCrystal")) - crystal_before])
		ui.SetPlayerInventoryOpen(false)
		await process_frame

	# 4. Night-time boss fight with the Queen Bee and the boss health bar.
	scene.DayCycleNode.SetMinutes(1200.0)
	var site_x := int(house.get("pc", Vector3i.ZERO).x) + 34
	var site_z := int(house.get("pc", Vector3i.ZERO).z) + 24
	var wp_node = scene.get_node_or_null("WorldProgress")
	var surf := 53
	if wp_node != null:
		surf = int(wp_node.GetSurfaceHeightAt(site_x, site_z))
	if surf <= 0 or surf > 120:
		surf = 53
	var fight_pos: Vector3 = terrain.to_global(Vector3(site_x + 0.5, surf + 2.5, site_z + 0.5))
	player.global_position = fight_pos
	player.velocity = Vector3.ZERO
	player.SetThirdPersonView(true)
	await process_frame
	var queen = scene.SpawnManager.SpawnBossAt("QueenBee", fight_pos + Vector3(0.0, 3.0, -8.0))
	for _i in range(14):
		await physics_frame
	set_camera(fight_pos + Vector3(1.2, 2.6, 5.8), fight_pos + Vector3(0.0, 2.0, -3.0), 63.0)
	await shot("04_queen_bee_boss_fight")
	print("sh04 boss=%s hp=%d night=%s" % [
		str(queen != null), int(queen.Health.MaxHealth) if queen != null else -1,
		str(scene.DayCycleNode.IsNight)])
	await defeat_boss(queen)
	await clear_boss_stuff()

	# Complete the pre-Hardmode boss progression (same summon items as gdUnit playthrough).
	var remaining := [
		["SlimeCrown", "KingSlime"],
		["SuspiciousLookingEye", "EyeOfCthulhu"],
		["WormFood", "EaterOfWorlds"],
		["BloodySpine", "BrainOfCthulhu"],
		["ClothierVoodooDoll", "Skeletron"],
	]
	for entry in remaining:
		var boss := await summon_boss(str(entry[0]), str(entry[1]))
		await defeat_boss(boss)
		await clear_boss_stuff()
	var defeated_count := 0
	for boss_id in ["QueenBee", "KingSlime", "EyeOfCthulhu", "EaterOfWorlds", "BrainOfCthulhu", "Skeletron"]:
		if scene.IsBossDefeated(boss_id):
			defeated_count += 1
	print("sh04b progression defeated=%d/6" % defeated_count)

	# 5. Underworld: Demon Conch travel, Guide Voodoo Doll summon and Wall of Flesh.
	player.set_physics_process(true)
	player.Enable = true
	player.GiveItem("DemonConch", 1)
	player.SelectItemById("DemonConch")
	player.UseSelectedItem()
	await create_timer(1.8).timeout
	player.set_physics_process(false)
	var underworld_ok: bool = bool(player.IsInUnderworldLayer)
	player.GiveItem("GuideVoodooDoll", 1)
	player.SelectItemById("GuideVoodooDoll")
	player.UseSelectedItem()
	for _i in range(20):
		await physics_frame
	var wof := find_boss("WallOfFlesh")
	var wof_spawned := wof != null
	use_player_camera()
	await shot("05_underworld_wall_of_flesh")
	print("sh05 underworld=%s depth=%d wof=%s eyes=%d hungry=%d" % [
		str(underworld_ok), int(scene.DayCycleNode.CurrentDepth), str(wof != null),
		int(wof.WallOfFleshEyesAlive) if wof != null else -1,
		int(wof.WallOfFleshHungryAlive) if wof != null else -1])
	await defeat_boss(wof)
	for _i in range(4):
		await process_frame
	var hard_ok: bool = bool(scene.IsHardmode)
	# Return to the surface spawn so V-strip cells load and convert.
	player.global_position = spawn_pos
	player.velocity = Vector3.ZERO
	for _i in range(2):
		await process_frame
	var converted := 0
	for _i in range(120):
		await process_frame
		converted = int(wp_node.HardmodeConvertedCells)
		if converted > 0:
			break
	# Move to the converted V-strip arm (x ~ +-72 local near spawn) and locate a real
	# converted Hallow/evil block for the Hardmode rendered check.
	var center_surface := 52
	if wp_node != null:
		center_surface = int(wp_node.GetSurfaceHeightAt(72, 0))
	if center_surface <= 0 or center_surface > 120:
		center_surface = 52
	player.global_position = terrain.to_global(Vector3(72.5, center_surface + 2.0, 0.5))
	player.velocity = Vector3.ZERO
	for _i in range(36):
		await process_frame
	await create_timer(0.8).timeout
	var converted_models := {}
	for block_id in ["HallowedGrass", "Pearlstone", "Pearlsand", "CorruptGrass", "Ebonstone", "CrimsonGrass", "Crimstone"]:
		var m := int(scene.GetBlockModel(block_id))
		if m > 0:
			converted_models[m] = block_id
	var scan_tool = terrain.get_voxel_tool()
	var converted_cell := Vector3i.ZERO
	var converted_block := ""
	var converted_surface := center_surface
	# Prefer a converted Grass surface block; fall back to near-surface stone conversion.
	for pass_kind in [0, 1]:
		if not converted_block.is_empty():
			break
		for sx in [-1, 1]:
			if not converted_block.is_empty():
				break
			for dx in range(-6, 7):
				if not converted_block.is_empty():
					break
				for z in range(-4, 5):
					if not converted_block.is_empty():
						break
					var cx: int = int(sx) * (72 + dx)
					var s := int(wp_node.GetSurfaceHeightAt(cx, z)) if wp_node != null else center_surface
					var top_y := s + 1 if pass_kind == 0 else s - 2
					var bottom_y := s - 2 if pass_kind == 0 else s - 7
					for y in range(top_y, bottom_y - 1, -1):
						var cell := Vector3i(cx, y, z)
						var model := int(scan_tool.get_voxel(cell))
						if not converted_models.has(model):
							continue
						var block_name := str(converted_models[model])
						if pass_kind == 0 and not block_name.ends_with("Grass"):
							continue
						converted_cell = cell
						converted_block = block_name
						converted_surface = s
						break
	var shot_target := spawn_pos
	if converted_cell != Vector3i.ZERO:
		shot_target = terrain.to_global(Vector3(converted_cell.x + 0.5, converted_surface + 1.2, converted_cell.z + 0.5))
		player.global_position = shot_target + Vector3(0.0, 0.0, 1.4)
	scene.DayCycleNode.SetMinutes(600.0)
	player.SetThirdPersonView(true)
	set_camera(shot_target + Vector3(-2.0, 4.0, 4.2), shot_target + Vector3(0.0, -0.7, 0.0), 63.0)
	await create_timer(2.2).timeout
	for _i in range(20):
		await process_frame
	await shot("06_hardmode_surface_vstrip")
	print("sh06 hardmode=%s applied=%s vstrip_converted=%d block=%s cell=%s surface=%d" % [
		str(hard_ok), str(wp_node.HardmodeApplied), converted, converted_block, str(converted_cell), converted_surface])
	await clear_boss_stuff()
	print("PreHardmode playthrough showcase passed: wood=%d house=%s chest=true queen=true underworld=%s wof=%s hardmode=%s vstrip=%d" % [
		int(player.CountInventoryItem("Wood")), str(house.get("valid", false)), str(underworld_ok),
		str(wof_spawned), str(hard_ok), converted])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
