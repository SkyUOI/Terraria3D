extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-MANACLOAK-BARBS-FOLLOWUP:
# - Icons: ManaCloak 4001, PoisonBarb 6165, SweetBarb 6184, StingerNecklace 4007,
#   SharkToothNecklace 3212, ManaCloakStar 4143 + Projectile 723/181/566.
# - Live stage: ManaCloak 723 proc star + SweetBarb bees/Honey buff around Target Dummy.
# Run: bash scripts/capture-game.sh accessory-manacloak-barbs-followup tests/manacloak_barbs_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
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

func add_item_icon(item_id: int, max_size: float, pos: Vector3) -> void:
	add_image("Item_%d" % item_id, max_size, pos)

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "ManaCloakBarbsShowcaseRoot"
	world.add_child(showcase_root)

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
	player.set_physics_process(false)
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
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	player.ResetManaCloakCooldownForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await physics_frame
	await physics_frame
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = player.global_position + Vector3(0.0, 90.0, 2.5)
	cam.look_at(cam.global_position + Vector3(0.0, 0.0, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 12.0
	clear_stage()

	# 01: accessory / material / projectile icons.
	var items := [4001, 6165, 6184, 4007, 3212, 4143]
	for i in range(items.size()):
		add_item_icon(int(items[i]), 2.6, center + right * (-6.2 + i * 2.5) + up * 1.3)
	add_image("Projectile_723", 1.8, center + right * -4.2 - up * 1.5)
	add_image("Projectile_181", 1.8, center + right * -1.4 - up * 1.5)
	add_image("Projectile_566", 1.8, center + right * 1.4 - up * 1.5)
	add_image("Buff_20", 1.6, center + right * 4.2 - up * 1.5)
	add_image("Buff_48", 1.6, center + right * 6.2 - up * 1.5)
	await physics_frame
	await physics_frame
	await shot("01_manacloak_barbs_icons")

	# 02: live stage: 723 stars + SweetBarb bees + Honey buff around Target Dummy.
	clear_stage()
	player.GiveItem("ManaCloak", 1)
	player.EquipAccessory("ManaCloak")
	player.GiveItem("SweetBarb", 1)
	player.EquipAccessory("SweetBarb")
	player.RetaliationBeeCountOverrideForTest = 3
	var target_center := center + right * 4.2 + up * 0.1
	add_item_icon(3202, 2.8, target_center)
	add_item_icon(4143, 1.5, target_center + right * 2.0 - up * 1.7)
	var light := OmniLight3D.new()
	light.light_color = Color(0.55, 0.72, 1.0)
	light.light_energy = 2.3
	light.omni_range = 7.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = target_center
	# Spawn 3 real ManaCloak proc 723 stars by resetting the vanilla 300-tick cooldown.
	var stars: Array = []
	for i in range(3):
		player.ResetManaCloakCooldownForTest()
		if player.TrySpawnManaCloakStarProc(target_center):
			pass
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "ManaCloakProc":
			stars.append(node)
	var star_starts := [
		Vector3(-8.0, 3.4, 0.8), Vector3(-5.8, 5.0, 0.2), Vector3(-3.6, 2.2, 1.0),
	]
	for i in range(stars.size()):
		var star = stars[i]
		if is_instance_valid(star):
			star.set_physics_process(false)
			var start: Vector3 = center + star_starts[i % star_starts.size()]
			star.global_position = start
			star.Velocity = (target_center - start).normalized() * 43.0
	# Trigger SweetBarb honeyComb bee+Honey response on damage.
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000000
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	var bees: Array = []
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "HoneyComb":
			bees.append(node)
	var bee_starts := [
		Vector3(-1.0, -2.2, 0.7), Vector3(-2.3, -0.9, 0.1), Vector3(-0.8, 1.6, 0.6),
	]
	for i in range(bees.size()):
		var bee = bees[i]
		if is_instance_valid(bee):
			bee.set_physics_process(false)
			bee.global_position = center + bee_starts[i % bee_starts.size()]
	add_item_icon(4001, 1.8, center + right * -9.0 + up * 2.2)
	add_item_icon(6184, 1.8, center + right * -9.0 + up * 0.2)
	add_item_icon(4007, 1.8, center + right * -9.0 + up * -1.8)
	await physics_frame
	await physics_frame
	for i in range(stars.size()):
		var star = stars[i]
		if is_instance_valid(star):
			star.set_physics_process(false)
			var start: Vector3 = center + star_starts[i % star_starts.size()]
			star.global_position = start
			star.Velocity = (target_center - start).normalized() * 43.0
	for i in range(bees.size()):
		var bee = bees[i]
		if is_instance_valid(bee):
			bee.set_physics_process(false)
			bee.global_position = center + bee_starts[i % bee_starts.size()]
	await shot("02_manacloak_star_bees_stage")
	print("ManaCloak barbs showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
