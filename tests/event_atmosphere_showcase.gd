extends SceneTree

# Rendered Vulkan showcase for EVENT-BLOODMOON-ECLIPSE-POLISH:
# 01: Blood Moon red fog post process with Dreadnautilus + Blood Eel + Blood Squid.
# 02: Solar Eclipse dark sky/fog/overlay with Mothron, Mothron Egg and Baby Mothron.
# 03: Torch God Blackout vignette + Buff_80 HUD icon with lit torches.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func freeze_group(types: Array) -> void:
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) in types:
			enemy.set_physics_process(false)

func make_torch(world: Node, pos: Vector3) -> void:
	var torch = load("res://src/PlacedTorch.cs").new()
	torch.TorchStyle = 0
	torch.position = pos
	torch.add_to_group("placed_torch")
	world.add_child(torch)

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(100.0)
	var events = world.WorldEvents
	events.AutoWeatherEnabled = false
	events.SetRain(false)
	events.HardmodeOverrideForTest = 1
	await process_frame
	await process_frame

	var forward := -player.global_basis.z
	var right := player.global_basis.x
	var base: Vector3 = player.global_position

	# 01: Blood Moon red fog night with fishing mini-boss and Blood Eel chain.
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.62, 0.66)
	fill.light_energy = 2.4
	fill.omni_range = 22.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = base + forward * 6.0 + Vector3.UP * 3.0
	events.StartBloodMoon()
	world.DayCycleNode.AdvancePostProcessForTest(1.5)
	var dread = events.SpawnBloodMoonFishingEnemyForTest(618, base + forward * 9.4 - right * 1.6 + Vector3.UP * 1.4)
	var eel = events.SpawnBloodMoonFishingEnemyForTest(621, base + forward * 6.4 + right * 2.8 + Vector3.UP * 1.2)
	var squid = events.SpawnBloodMoonFishingEnemyForTest(619, base + forward * 7.0 - right * 3.2 + Vector3.UP * 1.6)
	if dread != null:
		dread.set_physics_process(false)
		dread.ForceDreadnautilusAttackForTest("Barrage")
	if eel != null:
		eel.set_physics_process(false)
	if squid != null:
		squid.set_physics_process(false)
	await create_timer(0.45).timeout
	world.DayCycleNode.AdvancePostProcessForTest(0.3)
	await shot("01_blood_moon_red_fog")

	# 02: Solar Eclipse dark sky/fog with Mothron family.
	events.EndBloodMoon()
	world.DayCycleNode.SetMinutes(600.0)
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_nodes_in_group("blood_moon_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	events.StartEclipse()
	events.AdvanceEclipseForTest(1.0)
	world.DayCycleNode.AdvancePostProcessForTest(1.0)
	fill.light_color = Color(0.72, 0.78, 1.0)
	fill.light_energy = 2.0
	var mothron = events.SpawnMothronEnemyForTest(477, base + forward * 7.0 - right * 0.6 + Vector3.UP * 2.1)
	var egg = events.SpawnMothronEnemyForTest(478, base + forward * 5.2 + right * 2.2 + Vector3.UP * 0.1)
	var baby = events.SpawnMothronEnemyForTest(479, base + forward * 5.8 - right * 2.2 + Vector3.UP * 1.0)
	if mothron != null:
		mothron.set_physics_process(false)
		mothron.ForceMothronAttackForTest("Hover")
		mothron.IgnoreEclipseDespawnForTest = true
	if egg != null:
		egg.set_physics_process(false)
	if baby != null:
		baby.set_physics_process(false)
	world.DayCycleNode.AdvancePostProcessForTest(0.2)
	await shot("02_solar_eclipse_mothron_dark")

	# 03: Torch God Blackout vignette with nearby lit torches and Buff_80 icon.
	events.StopEclipse()
	events.AdvanceEclipseForTest(3.0)
	world.DayCycleNode.AdvancePostProcessForTest(1.0)
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	for offset in [Vector3(2.8, 0.0, 0.0), Vector3(-2.8, 0.0, 0.0), Vector3(0.0, 0.0, 2.5), Vector3(4.4, 0.0, 1.8), Vector3(-4.4, 0.0, 1.8)]:
		make_torch(world, base + forward * 4.5 + offset + Vector3.UP * 0.2)
	fill.light_color = Color(1.0, 0.72, 0.4)
	fill.light_energy = 0.8
	player.ApplyBuff("Blackout", 30.0)
	world.DayCycleNode.AdvancePostProcessForTest(1.0)
	await process_frame
	world.Lighting.RebuildNow()
	await create_timer(0.5).timeout
	world.DayCycleNode.AdvancePostProcessForTest(0.2)
	await shot("03_torch_god_blackout")

	print("Event atmosphere showcase complete: blood_fog=%.2f eclipse=%.2f blackout=%.2f lighting_scale=%.2f" % [
		float(world.DayCycleNode.BloodMoonFogBlend), float(world.DayCycleNode.EclipseDarknessBlend),
		float(world.DayCycleNode.BlackoutBlend), float(world.Lighting.LightDecayScale)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
