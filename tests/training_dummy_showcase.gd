extends SceneTree

# Rendered Vulkan showcase for NPC-ITEM-TARGET-DUMMY-PARITY:
# 1. Item TargetDummy placed on a 2x3 floor footprint shows the live NPC 488 3D dummy.
# 2. A 137-damage hit keeps 1000 HP (immortal), spawns floating damage text and tilts the
#    dummy into its vanilla 20..120-tick recoil animation.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var terrain: VoxelTerrain
var free_cam: Camera3D
var lamp: OmniLight3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.18).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _write_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.Terrain
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	# Keep the player near the placed prop but materialize a clear platform in front.
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var cell := base + Vector3i(2, 0, -4)
	var tool = terrain.get_voxel_tool()
	tool.value = 0
	for x in range(-2, 5):
		for y in range(0, 5):
			for z in range(-2, 3):
				tool.set_voxel(cell + Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(-3, 5):
		for z in range(-3, 4):
			tool.set_voxel(cell + Vector3i(x, -1, z), stone)
	for x in range(0, 2):
		for y in range(0, 3):
			tool.set_voxel(cell + Vector3i(x, y, 0), 0)
	await process_frame
	await process_frame

	player.Health = 100000
	player.HealthMax = 100000
	player.ClearMainInventory()
	player.GiveItem("TargetDummy", 1)
	player.SelectItemById("TargetDummy")
	var placed_ok := bool(player.PlaceSelectedBlockAt(cell))
	await process_frame
	await process_frame
	var furn: Node = null
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "TargetDummy":
			furn = node
	var dummy: Node = null
	if furn != null:
		dummy = furn.get_node_or_null("TrainingDummyEnemy")
	if dummy == null:
		print("TrainingDummy showcase failed: placed=%s dummy missing" % str(placed_ok))
		world.queue_free()
		await create_timer(0.3).timeout
		quit(1)
		return

	# Move the player aside so the camera sees the dummy and its platform cleanly.
	var world_cell := terrain.to_global(Vector3(cell.x + 1.0, cell.y, cell.z))
	free_cam = Camera3D.new()
	free_cam.fov = 58.0
	free_cam.near = 0.05
	root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = world_cell + Vector3(2.7, 1.55, 2.7)
	free_cam.look_at(world_cell + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	lamp = OmniLight3D.new()
	lamp.light_energy = 3.0
	lamp.omni_range = 9.0
	lamp.light_color = Color(1.0, 0.96, 0.88)
	root.add_child(lamp)
	lamp.global_position = world_cell + Vector3(1.5, 2.4, 1.8)
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false
	for _i in range(40):
		await physics_frame
	await shot("01_target_dummy_placed")

	var hp_before := int(dummy.Health.CurrentHealth)
	dummy.TakeDamage(137, Vector3.RIGHT, 5.0, 0)
	await process_frame
	var assert_hit: bool = int(dummy.Health.CurrentHealth) == 1000 and not bool(dummy.IsDead) \
		and int(dummy.TargetDummyHitCount) >= 1 and int(dummy.TargetDummyLastDamage) >= 137 \
		and float(dummy.TargetDummyRecoilTicks) > 0.0
	await shot("02_target_dummy_hit_recoil_damage")
	var ok: bool = placed_ok and hp_before == 1000 and assert_hit
	print("TrainingDummy showcase complete: ok=%s placed=%s hp=%d->%d hits=%d dmg=%d recoil=%.1f frame=%d" % [
		str(ok), str(placed_ok), hp_before, int(dummy.Health.CurrentHealth),
		int(dummy.TargetDummyHitCount), int(dummy.TargetDummyLastDamage),
		float(dummy.TargetDummyRecoilTicks), int(dummy.TargetDummyAnimationFrame)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
