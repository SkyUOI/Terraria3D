extends SceneTree

# Rendered Vulkan showcase for MINING-VANILLA-TOOL-STATS-AND-DAMAGE:
# 01: Stone block cracked by 2 CopperPickaxe hits (70/100 vanilla damage), inventory HUD visible.
# 02: Stone block broken by the 3rd hit (105 >= 100) with StoneBlock drop in inventory.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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
	ui = world.get_node("MainGameUI")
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
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := Vector3i(base.x - 1, base.y + 2, base.z - 4)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(cell.x - 3, cell.y - 3, cell.z - 3), Vector3(10, 8, 6))):
			break
		await physics_frame
	for x in range(cell.x - 3, cell.x + 4):
		for y in range(cell.y - 3, cell.y + 4):
			for z in range(cell.z - 3, cell.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	tool.set_voxel(cell, int(world.GetBlockModel("Stone")))
	tool = null

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	world.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))
	cam.global_position = center + Vector3(0.0, 0.35, 3.1)
	cam.look_at(center, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 9.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 0.8, 2.0)
	player.visible = false
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectItemById("CopperPickaxe")

	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	print("MINING_PHASE1_CAM current_is_cam=%s cell=%s" % [
		str(root.get_camera_3d() == cam), str(cell)])

	var first: bool = bool(player.HitVoxelWithTool(cell, "CopperPickaxe"))
	var second: bool = bool(player.HitVoxelWithTool(cell, "CopperPickaxe"))
	var damage_after_two: int = int(world.MiningSystem.GetBlockDamage(cell))
	var model_after_two: int = int(world.GetVoxelModel(cell))
	await create_timer(0.6).timeout
	ui.RefreshAllHud()
	await shot("01_mining_crack_stage")

	var third: bool = bool(player.HitVoxelWithTool(cell, "CopperPickaxe"))
	var model_after_three: int = int(world.GetVoxelModel(cell))
	var stone_count: int = int(player.CountInventoryItem("StoneBlock"))
	await create_timer(0.5).timeout
	ui.RefreshAllHud()
	await shot("02_mining_break")

	var ok: bool = not first and not second and damage_after_two == 70 \
		and model_after_two != 0 and third and model_after_three == 0 and stone_count == 1
	print("MINING_PHASE1_SHOWCASE=%s damage2=%d model2=%d broke=%s stone=%d" % [
		str(ok), damage_after_two, model_after_two, str(third), stone_count])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
