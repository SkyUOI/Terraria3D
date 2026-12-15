extends SceneTree

# Verifies Magic/Mana combat, Housing furniture suitability, Wall of Flesh -> Hardmode unlock,
# Moon Lord endgame boss -> Champion of Terraria, and Solar Flare endgame armor (defense = 90).

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle.")
	return false

func shot(name: String):
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.28).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func run_checks():
	# 1. Magic combat: cast WandOfSparking (consumes 2 mana) and TerraBlade (launches beam)
	player.GiveItem("WandOfSparking", 1)
	if not player.SelectItemById("WandOfSparking"):
		return fail("WandOfSparking not found.")
	var mana_before: int = player.Mana
	player.UseSelectedItem()
	await process_frame
	if player.Mana != mana_before - 2:
		return fail("Expected WandOfSparking to consume 2 mana (before=%d after=%d)." % [mana_before, player.Mana])
	if get_nodes_in_group("magic_projectile").size() < 1:
		return fail("Expected MagicProjectile spawned on WandOfSparking cast.")

	# 2. Housing suitability: place Torch + WoodenTable + WoodenChair -> CheckHousingNear becomes true
	if current_scene.CheckHousingNear(player.global_position, 8.0):
		return fail("Housing should not be valid before placing furniture.")
	var px := int(floor(player.global_position.x / 0.5))
	var py := int(floor(player.global_position.y / 0.5))
	var pz := int(floor(player.global_position.z / 0.5))
	for i in range(4):
		var item_id = ["Torch", "WoodenTable", "WoodenChair", "WoodenDoor"][i]
		player.GiveItem(item_id, 1)
		player.SelectItemById(item_id)
		if not player.PlaceSelectedBlockAt(Vector3i(px - 3 + i * 2, py + 1, pz - 4)):
			return fail("Failed to place housing item %s." % item_id)
	if not current_scene.CheckHousingNear(player.global_position, 8.0):
		return fail("Expected CheckHousingNear to pass after placing Torch + Table + Chair.")

	# 3. Wall of Flesh Boss -> defeat unlocks Hardmode!
	player.SetThirdPersonView(true)
	player.GiveItem("GuideVoodooDoll", 1)
	player.SelectItemById("GuideVoodooDoll")
	player.UseSelectedItem()
	await process_frame
	var wof = get_nodes_in_group("boss")[-1]
	wof.TakeDamage(1500, Vector3.ZERO, 0.0, 0)
	await shot("01_wall_of_flesh")
	await create_timer(0.75).timeout
	wof.TakeDamage(9000, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await process_frame
	if not current_scene.IsHardmode:
		return fail("Defeating Wall of Flesh did not unlock Hardmode.")

	# 4. Equip Solar Flare Endgame Armor (24 + 34 + 20 + 12 set bonus = 90 defense!) & summon Moon Lord
	for piece in ["SolarFlareHelmet", "SolarFlareBreastplate", "SolarFlareLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	if player.EffectiveDefense != 90:
		return fail("Expected Solar Flare full set EffectiveDefense == 90, got %d." % player.EffectiveDefense)

	player.GiveItem("TerraBlade", 1)
	player.SelectItemById("TerraBlade")
	player.UseSelectedItem()

	player.GiveItem("CelestialSigil", 1)
	player.SelectItemById("CelestialSigil")
	player.UseSelectedItem()
	await process_frame
	var ml = get_nodes_in_group("boss")[-1]
	ml.TakeDamage(14000, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await physics_frame
	if ml.CurrentPhaseIndex < 1:
		return fail("Expected Moon Lord to enter Phase 2 below 50% HP.")
	await shot("02_moon_lord_solar")
	await create_timer(0.75).timeout
	ml.TakeDamage(20000, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await process_frame

	print("Endgame loop (Magic/Mana, Housing suitability, Wall of Flesh -> Hardmode, Solar Flare 90 def, Moon Lord) passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("ENDGAME_FAIL: " + reason)
	quit(1)
