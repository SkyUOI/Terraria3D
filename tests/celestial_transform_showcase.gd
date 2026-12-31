extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-CELESTIAL-TRANSFORM-EFFECTS:
# 01: Sun Stone 899, Moon Stone 900, Celestial Stone 1865, Celestial Shell 3110,
#     Moon Shell 861, Moon Charm 485, Neptune's Shell 497 + Werewolf/Merfolk buff icons.
# 02: Night Moon Charm werewolf transformation + HUD Werewolf buff icon.
# 03: Wet Moon Shell merfolk transformation + HUD Merfolk buff icon.
# Run: bash scripts/capture-game.sh accessory-celestial-transform-effects tests/celestial_transform_showcase.gd 1280x720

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
	showcase_root.name = "CelestialTransformShowcaseRoot"
	world.add_child(showcase_root)

func _equip(player_node: CharacterBody3D, item_id: String) -> void:
	player_node.ClearMainInventory()
	player_node.GiveItem(item_id, 1)
	if not player_node.EquipAccessory(item_id):
		push_error("Equip accessory failed: " + item_id)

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
	player.Mana = 500
	player.ManaMax = 500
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

	# Stage the player in open sky for a clean front-facing billboard shot.
	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	player.RefreshCelestialAccessoryStateForTest()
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

	# 01: item icons + transformation buff icons.
	player.SetThirdPersonView(false)
	var items := ["Item_899", "Item_900", "Item_1865", "Item_3110", "Item_861",
		"Item_485", "Item_497"]
	for i in range(items.size()):
		var col := i % 4
		var row := i / 4
		add_image(str(items[i]), 0.95,
			center + right * (-2.1 + col * 1.4) + up * (0.9 - row * 1.5))
	add_image("Buff_28", 0.65, center + right * -0.75 + up * -2.35)
	add_image("Buff_34", 0.65, center + right * 0.75 + up * -2.35)
	await physics_frame
	await physics_frame
	await shot("01_celestial_transform_icons")

	# 02: Night Moon Charm -> Werewolf transform + HUD buff.
	clear_stage()
	player.SetThirdPersonView(true)
	world.DayCycleNode.SetMinutes(1200.0)
	_equip(player, "MoonCharm")
	player.RefreshCelestialAccessoryStateForTest()
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.85, 0.9, 1.0)
	stage_light.light_energy = 4.5
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	await process_frame
	await process_frame
	print("Werewolf active=%s visual=%s def=%d melee=%.3f speed=%.2f" % [
		str(player.WerewolfActive), str(player.WerewolfVisualActive),
		int(player.EffectiveDefense), float(player.MeleeDamageMultiplier),
		float(player.EffectiveSpeed)])
	await shot("02_werewolf_night_transform")

	# 03: Wet Moon Shell -> Merfolk transform + HUD buff.
	world.DayCycleNode.SetMinutes(600.0)
	_equip(player, "MoonShell")
	player.SetBodyFluidForTest(1)
	player.RefreshAppearance()
	stage_light.light_color = Color(0.65, 0.95, 1.0)
	stage_light.light_energy = 3.5
	await process_frame
	await process_frame
	print("Merman active=%s visual=%s breath=%s" % [
		str(player.MermanActive), str(player.MermanVisualActive), str(player.HasBuff("Merfolk"))])
	await shot("03_merfolk_water_transform")

	print("Celestial transform showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
