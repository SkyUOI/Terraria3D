extends SceneTree

# Rendered showcase for MINING-ALTAR-HAMMER-ACCUMULATION:
# Tile 26 DemonAltar and CrimsonAltar placed through the unified PlacedStation path.
# CrimsonAltar uses the baked authentic pixel-art mesh (8 px/tile station scale).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	for _i in range(900):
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.5).timeout

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var demon_cell := Vector3i(base.x - 4, base.y + 34, base.z + 4)
	var crimson_cell := demon_cell + Vector3i(6, 0, 0)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(demon_cell.x - 6, demon_cell.y - 3, demon_cell.z - 4), Vector3(22, 10, 10))):
			break
		await physics_frame
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(demon_cell.x - 5, crimson_cell.x + 5):
		for y in range(demon_cell.y - 3, demon_cell.y + 5):
			for z in range(demon_cell.z - 2, demon_cell.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	for cell in [demon_cell, crimson_cell]:
		for dx in range(-1, 2):
			tool.set_voxel(cell + Vector3i(dx, -1, 0), stone)
	tool = null

	for spec in [[demon_cell, "DemonAltar"], [crimson_cell, "CrimsonAltar"]]:
		player.ClearMainInventory()
		player.GiveItem(spec[1], 1)
		if not player.SelectItemById(spec[1]) or not player.PlaceSelectedBlockAt(spec[0]):
			print("Altar station showcase failed placing ", spec[1])
			quit(1)
			return
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and str(node.StationId) == "CrimsonAltar":
			var model = node.get_node_or_null("StationModel")
			if not (model is MeshInstance3D) or model.mesh == null or str(model.mesh.resource_name) != "CrimsonAltar":
				print("CrimsonAltar station missing baked mesh")
				quit(1)
				return
	player.ClearMainInventory()
	var center: Vector3 = world.Terrain.to_global(Vector3(demon_cell) + Vector3(3.0, 0.55, 0.5))
	var cam := Camera3D.new()
	cam.fov = 38.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(-0.4, 2.4, 8.0)
	cam.look_at(center, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.0
	fill.omni_range = 9.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.8, 2.5)
	await shot("01_demon_and_crimson_altars")
	print("Altar station showcase complete")
	quit(0)
