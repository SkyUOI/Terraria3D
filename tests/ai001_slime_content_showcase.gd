extends SceneTree

# Rendered Vulkan 3-resolution showcase for NPC-AI001-SLIME-CONTENT-PROJECTILES:
# 01: Blue Slimes with Cloud / Heart / red-painted-floor color blending plus
#     Spiked Ice / Spiked Jungle / Slime Spiked with Projectiles 174 / 176 / 605.
# 02: Close-up of the three spiked projectile sprites.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func find_new_enemy(before: Dictionary, type_id: String) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
			and str(node.TypeId) == type_id and not before.has(node.get_instance_id()):
			return node
	return null

func snapshot_enemies() -> Dictionary:
	var ids := {}
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			ids[node.get_instance_id()] = true
	return ids

func spawn_slime(type_id: String, x: float, z: float) -> Node:
	var before := snapshot_enemies()
	scene.SpawnManager.SpawnMinion(type_id, floor_top + Vector3(x, 0.5, z))
	var enemy = find_new_enemy(before, type_id)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = floor_top + Vector3(x, 0.42, z)
		enemy.velocity = Vector3.ZERO
	return enemy

func spawn_projectile_sprite(sprite: String, position: Vector3, color: Color) -> Node:
	var projectile = scene.SpawnManager.SpawnHostileProjectile(
		position, Vector3.ZERO, color, 9, 0.15, 99.0, player,
		sprite, 1, 0.045, 8.0, true, "", null)
	if projectile != null:
		projectile.set_physics_process(false)
		projectile.global_position = position
		projectile.scale = Vector3.ONE * 1.8
	return projectile

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	cam = Camera3D.new()
	cam.fov = 56.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var floor_block := int(scene.GetBlockModel("StoneBlock"))
	if floor_block == 0:
		floor_block = int(scene.GetBlockModel("Sand"))
	tool.value = floor_block
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28),
		Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28),
		Vector3i(floor_x + 42, floor_y + 18, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.96, 0.92)
	fill.light_energy = 4.8
	fill.omni_range = 38.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.4, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 3.3, -9.4)
	cam.look_at(floor_top + Vector3(0.0, 2.9, 2.0), Vector3.UP)
	await create_timer(2.0).timeout
	for _i in range(20):
		await process_frame

func run() -> void:
	await setup_world()
	# Top row: Blue Slime color blending from body items / painted floor.
	var cloud = spawn_slime("BlueSlime", -3.5, 1.5)
	if cloud != null:
		cloud.Ai001BodyItemForceForTest = 751
		cloud.AdvanceAi001ForTest(40)
	var heart = spawn_slime("BlueSlime", 0.0, 1.5)
	if heart != null:
		heart.Ai001BodyItemForceForTest = 29
		heart.AdvanceAi001ForTest(35)
	var painted = spawn_slime("BlueSlime", 3.5, 1.5)
	if painted != null:
		painted.Ai001BodyItemForceForTest = -1
		var foot_local: Vector3 = scene.Terrain.to_local(painted.global_position + Vector3.DOWN * 0.5)
		player.SetBlockPaintColorForTest(
			Vector3i(floori(foot_local.x), floori(foot_local.y), floori(foot_local.z)), 1, 0)
		painted.AdvanceAi001ForTest(30)
	# Bottom row: three spiked slimes and their Projectile 174 / 176 / 605 sprites.
	spawn_slime("SpikedIceSlime", -3.5, 3.2)
	spawn_slime("SpikedJungleSlime", 0.0, 3.2)
	spawn_slime("SlimeSpiked", 3.5, 3.2)
	spawn_projectile_sprite("Projectile_174", floor_top + Vector3(-3.5, 1.9, 2.8), Color(0.55, 0.85, 1.0))
	spawn_projectile_sprite("Projectile_176", floor_top + Vector3(0.0, 1.9, 2.8), Color(0.48, 0.86, 0.30))
	spawn_projectile_sprite("Projectile_605", floor_top + Vector3(3.5, 1.9, 2.8), Color(0.62, 0.66, 0.78))
	await create_timer(0.4).timeout
	await shot("01_slime_body_colors_and_spike_projectiles")

	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.visible = false
	cam.fov = 42.0
	cam.global_position = floor_top + Vector3(0.0, 1.7, -7.0)
	cam.look_at(floor_top + Vector3(0.0, 1.9, 2.8), Vector3.UP)
	await create_timer(0.3).timeout
	await shot("02_spike_projectile_sprites_closeup")
	quit(0)
