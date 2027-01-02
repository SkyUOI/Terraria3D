extends SceneTree

# Rendered Vulkan showcase for PET-MISSING-VANITY-PETS.
# 01 Nectar (Baby Hornet 198) + ParrotCracker (Pet Parrot 208) + BedazzledNectar
#    (Glittery Butterfly 817) hovering pets.
# 02 AmberMosquito (Baby Dinosaur 236) + EyeSpring (Eyeball Spring 268) +
#    ToySled (Baby Snowman 269) + MagicalPumpkinSeed (Squashling 314) ground pets.
# 03 UnluckyYarn (Black Cat 319) + DogWhistle (Puppy 334) + TartarSauce/Beguiling
#    Lyre (Faun 398) + CompanionCube (653) followers.
# 04 WispinaBottle (Wisp 211 / Buff 57) at midnight showing the light pet glow.
# Run: bash scripts/capture-game.sh vanity-pets tests/vanity_pets_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var spec

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.35) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func show_pets(item_ids: Array, ticks: int = 60) -> void:
	player.ClearMainInventory()
	spec.AdvanceVanillaPetsForTest(2)
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
	spec.AdvanceVanillaPetsForTest(ticks)

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	spec = player.SpecialEquip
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
	spec.set_physics_process(false)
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

	# Build a clean sky platform so the pet silhouettes read clearly.
	var terrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 55, 0)
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base.x - 16, base.x + 17):
		for z in range(base.z - 12, base.z + 13):
			for y in range(base.y, base.y + 11):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, base.y - 1, z), stone)
	await process_frame
	player.global_position = terrain.to_global(Vector3(
		base.x + 0.5, float(base.y) + float(player.FeetOffsetY) / 0.5 + 0.05, base.z + 0.5))
	player.velocity = Vector3.ZERO
	await process_frame

	var cam := Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = player.global_position + Vector3(2.4, 1.0, 6.0)
	cam.look_at(player.global_position + Vector3(0.0, 0.25, 0.0), Vector3.UP)
	cam.current = true
	await process_frame
	await process_frame

	show_pets(["Nectar", "ParrotCracker", "BedazzledNectar"], 70)
	await shot("01_hornet_parrot_butterfly", 0.45)

	show_pets(["AmberMosquito", "EyeSpring", "ToySled", "MagicalPumpkinSeed"], 80)
	await shot("02_dino_eyespring_snowman_squashling", 0.45)

	show_pets(["UnluckyYarn", "DogWhistle", "TartarSauce", "CompanionCube"], 80)
	await shot("03_cat_puppy_faun_cube", 0.45)

	world.DayCycleNode.SetMinutes(0.0)
	await process_frame
	show_pets(["WispinaBottle"], 70)
	await shot("04_wisp_light_at_midnight", 0.45)

	print("Vanity pets showcase complete: count=%d wisp_light=%s" % [
		int(spec.VanillaPetCountForTest), str(bool(spec.VanillaPetLightVisibleForTest("WispinaBottle")))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
