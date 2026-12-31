extends SceneTree

# Rendered Vulkan showcase for CONSUMABLE-PERMANENT-BOOSTERS:
# 01: all 8 permanent booster icons: LifeFruit 1291, ArtisanLoaf 5326,
#     AegisCrystal 5337, AegisFruit 5338, ArcaneCrystal 5339, GalaxyPearl 5340,
#     GummyWorm 5341, Ambrosia 5342.
# 02: consuming 20 Life Fruits (400 -> 500 HP) shows vanilla golden hearts HUD,
#     then consuming all shimmer boosters + Artisan Loaf and printing live stats.
# Run: bash scripts/capture-game.sh consumable-permanent-boosters tests/permanent_boosters_showcase.gd 1280x720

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
	showcase_root.name = "PermanentBoostersShowcaseRoot"
	world.add_child(showcase_root)

func use_item(item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	if not player.SelectItemById(item_id):
		push_error("SelectItemById failed: " + item_id)
		return
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()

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
	player.Godmode = false
	player.set_physics_process(false)
	player.set_process(false)
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ResetPermanentBoostersForTest()
	player.ResetUseCooldownForTest()
	player.HealthMax = 400
	player.Health = 400
	player.ManaMax = 200
	player.Mana = 200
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

	# 01: all 8 permanent booster item icons.
	player.SetThirdPersonView(false)
	var items := ["Item_1291", "Item_5326", "Item_5337", "Item_5338",
		"Item_5339", "Item_5340", "Item_5341", "Item_5342"]
	for i in range(items.size()):
		var col := i % 4
		var row := i / 4
		add_image(str(items[i]), 0.82,
			center + right * (-1.9 + col * 1.28) + up * (0.72 - row * 1.35))
	await physics_frame
	await physics_frame
	await shot("01_permanent_boosters_icons")

	# 02: consume 20 Life Fruits (400 -> 500 max life) and all permanent boosters.
	clear_stage()
	player.SetThirdPersonView(true)
	player.RefreshAppearance()
	for i in range(20):
		use_item("LifeFruit", 1)
	for item_id in ["AegisCrystal", "AegisFruit", "ArcaneCrystal",
			"GalaxyPearl", "GummyWorm", "Ambrosia", "ArtisanLoaf"]:
		use_item(str(item_id), 1)
	player.ClearMainInventory()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.95, 0.82)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	# Show the booster icons as a small gallery beside the player on the golden-heart HUD stage.
	for i in range(items.size()):
		add_image(str(items[i]), 0.36,
			stage + right * (-1.5 + (i % 4) * 0.55) + up * (1.55 - (i / 4) * 0.55) + Vector3(0, 0, -0.2))
	await process_frame
	await process_frame
	print("LifeMax=%d Defense=%d LuckBonus=%.2f FishingBonus=%d PickSpeed=%.2f TileSpeed=%.2f StationRange=%.1f" % [
		int(player.HealthMax), int(player.EffectiveDefense), float(player.PermanentLuckBonus),
		int(player.PermanentFishingPowerBonus), float(player.PickSpeedMultiplier),
		float(player.TilePlacementSpeedMultiplier), float(player.PermanentCraftingStationRangeBonus)])
	await shot("02_golden_hearts_and_booster_stats")

	print("Permanent boosters showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
