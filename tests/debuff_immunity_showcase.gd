extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-DEBUFF-IMMUNITY-ANKH:
# 01: AdhesiveBandage 885, ArmorPolish 886, Bezoar 887, Blindfold 888, FastClock 889,
#     Megaphone 890, Nazar 891, Vitamins 892, TrifoldMap 893, PocketMirror 3781,
#     ArmorBracing 901, MedicatedBandage 902, ThePlan 903, CountercurseMantra 904,
#     ReflectiveShades 5354, AnkhCharm 1612, AnkhShield 1613.
# 02: Ankh Shield + Reflective Shades stage (all Ankh Charm debuffs + Chilled immune).
# Run: bash scripts/capture-game.sh accessory-debuff-immunity-ankh tests/debuff_immunity_showcase.gd 1280x720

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
	showcase_root.name = "DebuffImmunityShowcaseRoot"
	world.add_child(showcase_root)

func _equip_list(item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		if not player.EquipAccessory(str(item_id)):
			push_error("Equip accessory failed: " + str(item_id))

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
	player.Godmode = false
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

	# 01: all 17 immunity accessory icons.
	player.SetThirdPersonView(false)
	var items := ["Item_885", "Item_886", "Item_887", "Item_888", "Item_889",
		"Item_890", "Item_891", "Item_892", "Item_893", "Item_3781",
		"Item_901", "Item_902", "Item_903", "Item_904", "Item_5354",
		"Item_1612", "Item_1613"]
	for i in range(items.size()):
		var col := i % 5
		var row := i / 5
		add_image(str(items[i]), 0.78,
			center + right * (-2.3 + col * 1.15) + up * (1.55 - row * 1.25))
	await physics_frame
	await physics_frame
	await shot("01_debuff_immunity_icons")

	# 02: Ankh Shield + Reflective Shades stage.
	clear_stage()
	player.SetThirdPersonView(true)
	_equip_list(["AnkhShield", "ReflectiveShades"])
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.92, 0.95, 1.0)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	await process_frame
	await process_frame
	var blocked := 0
	for debuff in ["Bleeding", "BrokenArmor", "Poisoned", "Darkness", "Slow",
			"Silenced", "Cursed", "Weak", "Confused", "Stoned", "Chilled"]:
		player.ApplyBuff(str(debuff), 10.0)
		if not player.HasBuff(str(debuff)):
			blocked += 1
	print("AnkhShieldImmune=%d/11" % blocked)
	await shot("02_ankh_shield_immunity_stage")

	print("Debuff immunity showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
