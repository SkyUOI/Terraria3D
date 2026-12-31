extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-DEFENSE-SHIELD-SHINY:
# 01: Worm Scarf 3224, Frozen Turtle Shell 1253, Frozen Shield 3997, Hero Shield 3998,
#     Shiny Stone 3337, Paladin's Shield 938 + Ice Barrier Buff_62 icon.
# 02: Frozen Shield + Worm Scarf below 50% life -> Ice Barrier Buff_62 HUD + 42% endurance.
# 03: Shiny Stone standing-still regen stage.
# Run: bash scripts/capture-game.sh accessory-defense-shield-shiny tests/defense_shield_shiny_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func add_billboard(texture: Texture2D, world_size: Vector2, pos: Vector3) -> void:
	if texture == null:
		return
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = texture
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	mat.alpha_scissor_threshold = 0.5
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	var quad := MeshInstance3D.new()
	var mesh := QuadMesh.new()
	mesh.size = world_size
	quad.mesh = mesh
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	showcase_root.add_child(quad)
	quad.global_position = pos

func add_image(image_name: String, max_size: float, pos: Vector3) -> void:
	var path := "res://resources/images/%s.png" % image_name
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var icon_size := Vector2(tex.get_width(), tex.get_height())
	var scale := minf(max_size / maxf(1.0, icon_size.x), max_size / maxf(1.0, icon_size.y))
	add_billboard(tex, icon_size * scale, pos)

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "DefenseShieldShinyShowcaseRoot"
	world.add_child(showcase_root)

func _equip_list(item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		if not player.EquipAccessory(str(item_id)):
			push_error("Equip accessory failed: " + str(item_id))
	player.RefreshIceBarrierStateForTest()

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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	player.RefreshIceBarrierStateForTest()
	player.RefreshAppearance()
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.35, -6.2)
	cam.look_at(stage + Vector3(0.0, 0.75, 0.0), Vector3.UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 8.0
	clear_stage()

	# 01: item icons + Ice Barrier buff icon.
	player.SetThirdPersonView(false)
	var items := ["Item_3224", "Item_1253", "Item_3997", "Item_3998", "Item_3337", "Item_938"]
	for i in range(items.size()):
		var col := i % 3
		var row := i / 3
		add_image(str(items[i]), 1.0,
			center + right * (-1.6 + col * 1.6) + up * (0.85 - row * 1.7))
	add_image("Buff_62", 0.7, center + up * -2.6)
	await physics_frame
	await physics_frame
	await shot("01_defense_shield_shiny_icons")

	# 02: Frozen Shield + Worm Scarf at 40% life -> Ice Barrier HUD + 42% endurance.
	clear_stage()
	player.SetThirdPersonView(true)
	_equip_list(["FrozenShield", "WormScarf"])
	player.HealthMax = 1000
	player.Health = 400
	player.RefreshIceBarrierStateForTest()
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.82, 0.92, 1.0)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	await process_frame
	await process_frame
	print("IceBarrier=%s endurance=%.2f defense=%d" % [
		str(player.HasBuff("IceBarrier")), float(player.TotalEndurance), int(player.EffectiveDefense)])
	await shot("02_ice_barrier_shield_hud")

	# 03: Shiny Stone standing still -> stationary regen stage.
	_equip_list(["ShinyStone"])
	player.HealthMax = 400
	player.Health = 200
	player.ResetShinyStoneStateForTest()
	player.velocity = Vector3.ZERO
	player.SetUseCooldownForTest(0.0)
	add_image("Item_3337", 1.2, stage + right * 1.6 + up * 1.0)
	stage_light.light_color = Color(1.0, 0.95, 0.75)
	stage_light.light_energy = 3.2
	await process_frame
	await process_frame
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	print("ShinyStone standing=%s rate=%.1f hp/s healed=%.0f" % [
		str(player.ShinyStoneStandingStillActive), float(player.ShinyStoneHealingPerSecond),
		float(player.ShinyStoneTotalHealed)])
	await shot("03_shiny_stone_regen_stage")

	print("Defense shield shiny showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
