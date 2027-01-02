extends SceneTree

# Rendered Vulkan showcase for UTILITY-RECALL-MIRROR-CONCH-PARITY.
# 01 Magic Mirror mid-use Dust 15 cloud (30 elapsed ticks).
# 02 Ice Mirror itemTime==45 burst: 70 Dust 15 at old position + teleport.
# 03 Shellphone (Spawn) mid-use Dust 267 green/green/yellow/white sparkles.
# 04 Magic Conch mid-use water dust ring (WorldEventManager water style -> Dust 33).
# 05 Demon Conch mid-use Dust 35 fire ring.
# Run: bash scripts/capture-game.sh recall-items tests/recall_items_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var platform_pos: Vector3

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.02) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(2):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func freeze_dust_shot(file_name: String) -> void:
	# Freeze dust ages so the captured frame shows the exact tick snapshot.
	var trail = player.get_node_or_null("RecallItemDustTrail")
	if trail != null:
		trail.set_process(false)
	for node in get_nodes_in_group("vanilla_dust"):
		if is_instance_valid(node) and str(node.name).begins_with("VanillaDustBurst"):
			node.set_process(false)
	await shot(file_name)
	for node in get_nodes_in_group("vanilla_dust"):
		if is_instance_valid(node) and str(node.name).begins_with("VanillaDustBurst"):
			node.queue_free()

func prepare_item(item_id: String) -> void:
	player.CancelPendingRecallItemUse()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()
	player.ResetRecallItemDustForTest()
	player.global_position = platform_pos
	player.velocity = Vector3.ZERO
	await process_frame

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(600):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.set_process(false)
	player.SpecialEquip.set_physics_process(false)
	player.Health = 1000
	player.HealthMax = 1000
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.SetThirdPersonView(true)
	player.RefreshAppearance()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	# Stage high above the forest so the player and dust particles read against the sky.
	player.global_position = Vector3(player.global_position.x, player.global_position.y + 35.0, player.global_position.z - 8.0)
	player.velocity = Vector3.ZERO
	await process_frame
	platform_pos = player.global_position

	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = platform_pos + Vector3(2.4, 1.0, 4.2)
	cam.look_at(platform_pos + Vector3(0.0, 0.35, 0.0), Vector3.UP)
	cam.current = true
	await process_frame
	await process_frame

	await prepare_item("MagicMirror")
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.5)
	await freeze_dust_shot("01_magic_mirror_mid_use")

	await prepare_item("IceMirror")
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.76)
	await freeze_dust_shot("02_ice_mirror_teleport_burst")

	await prepare_item("ShellphoneSpawn")
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.5)
	await freeze_dust_shot("03_shellphone_spawn_sparkles")

	await prepare_item("MagicConch")
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.5)
	await freeze_dust_shot("04_magic_conch_water_ring")

	await prepare_item("DemonConch")
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.5)
	await freeze_dust_shot("05_demon_conch_fire_ring")

	print("Recall items showcase complete: dust=%d bursts=%d" % [
		int(player.LastRecallItemDustId), int(player.RecallItemDustBurstsSpawned)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
