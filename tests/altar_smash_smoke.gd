extends SceneTree

# Regression: hardmode Demon/Crimson Altar smashing with Pwnhammer follows vanilla's
# 3-altar ore cycle (Cobalt/Palladium -> Mythril/Orichalcum -> Adamantite/Titanium),
# spawns Wraiths, enforces vanilla pickaxe-power thresholds, and persists its state.

var scene: Node
var player: CharacterBody3D
var failed := false
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 30000:
		fail("Timed out waiting for player settle.")
	return false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("ALTAR_SMASH_FAIL: " + message)

func fail(reason: String) -> void:
	push_error("ALTAR_SMASH_FAIL: " + reason)
	quit(1)

func altars() -> Array:
	var result := []
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and node.StationId in ["DemonAltar", "CrimsonAltar"]:
			result.append(node)
	return result

func wraiths() -> Array:
	var result := []
	for node in get_nodes_in_group("wraith"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			result.append(node)
	return result

func verify_and_clear_wraiths(label: String) -> void:
	await process_frame
	var list := wraiths()
	check(list.size() >= 1 and list.size() <= 2,
		"%s: expected 1-2 Wraiths after altar smash, got %d" % [label, list.size()])
	if list.size() > 0:
		var w = list[0]
		check(w.TypeId == "Wraith", "Expected Wraith type, got " + str(w.TypeId))
		check(w.Health.MaxHealth == 160, "Wraith HP should be 160, got %d" % w.Health.MaxHealth)
		check(w.Health.Defense == 16, "Wraith defense should be 16, got %d" % w.Health.Defense)
		check(w.ContactDamage == 65, "Wraith contact damage should be 65, got %d" % w.ContactDamage)
	for w in list:
		w.queue_free()
	await process_frame
	await physics_frame

func check_ore_cells(block_id: String, label: String) -> void:
	var count: int = scene.GetLastAltarOreCellCount()
	check(count == scene.LastAltarOreBlocks, "%s: ore cell list size mismatch" % label)
	check(count >= 20, "%s: too few ore blocks: %d" % [label, count])
	var found := 0
	for i in range(count):
		var cell: Vector3i = scene.GetLastAltarOreCell(i)
		if scene.GetVoxelBlockId(cell) == block_id:
			found += 1
	check(found == count, "%s: %d/%d generated ore cells missing from terrain" % [label, found, count])

func smash_extra_altar(index: int) -> bool:
	var base := Vector3i((player.global_position / 0.5).floor())
	var pos := base + Vector3i(10 + index * 3, 1, 12)
	var station = scene.AddDemonAltarStation(pos)
	await process_frame
	check(station != null, "Could not add test Demon Altar")
	if station == null:
		return false
	var first_hit: bool = player.HammerVoxelAt(pos)
	await process_frame
	if not first_hit or not is_instance_valid(station) or not station.is_in_group("placed_station"):
		return false
	var ok: bool = player.HammerVoxelAt(pos)
	await process_frame
	return ok

func run_checks() -> void:
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.global_position = player.global_position + Vector3(180, 0, 0)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await process_frame

	var found_altars := altars()
	check(found_altars.size() >= 1, "Expected at least 1 DemonAltar station, found %d" % found_altars.size())
	if found_altars.is_empty():
		await finish()
		return
	var altar = found_altars[0]
	var altar_voxel: Vector3i = altar.VoxelPos
	var altar_pos: Vector3 = altar.global_position

	player.Health = 100000
	player.set_physics_process(false)
	player.global_position = altar_pos + Vector3(2.2, 1.0, 2.2)
	var wait_tool: VoxelTool = scene.Terrain.get_voxel_tool()
	for _i in range(150):
		await physics_frame
		var local := Vector3(altar_voxel.x + 0.5, altar_voxel.y + 0.5, altar_voxel.z + 0.5)
		if wait_tool != null and wait_tool.is_area_editable(AABB(local, Vector3.ONE)):
			break

	# All six hardmode ore block models must exist and be distinct.
	var ore_models := {}
	for ore_id in ["CobaltOre", "PalladiumOre", "MythrilOre", "OrichalcumOre", "AdamantiteOre", "TitaniumOre"]:
		var m: int = scene.GetBlockModel(ore_id)
		check(m > 0, ore_id + " block model missing")
		check(not ore_models.has(m), ore_id + " model collides with another ore")
		ore_models[m] = ore_id

	# 1. Before Hardmode, a Pwnhammer hit hurts the player and leaves the altar intact.
	player.GiveItem("Pwnhammer", 1)
	check(player.SelectItemById("Pwnhammer"), "Could not select Pwnhammer")
	check(not scene.IsHardmode, "Fresh test world should not be in Hardmode")
	player.Health = 200
	var hp_before: int = player.Health
	var pre_ok: bool = player.HammerVoxelAt(altar_voxel)
	await process_frame
	check(not pre_ok, "Altar broke before Hardmode")
	check(is_instance_valid(altar) and altar.is_in_group("placed_station"), "Altar removed before Hardmode")
	check(player.Health < hp_before, "Non-hardmode altar hammering should hurt the player")
	check(scene.AltarSmashCount == 0, "AltarSmashCount incremented before Hardmode")

	# 2. Hardmode: first altar -> Cobalt/Palladium (100 pick power).
	player.Health = 100000
	var progress = scene.get_node("WorldProgress")
	progress.ApplyHardmodeNow()
	await process_frame
	progress.ProcessPendingVStrip(1000000)
	check(scene.IsHardmode, "Hardmode did not activate")

	var first_hit_ok: bool = player.HammerVoxelAt(altar_voxel)
	await process_frame
	check(first_hit_ok, "First Pwnhammer hit on Demon Altar did not register")
	check(is_instance_valid(altar) and altar.is_in_group("placed_station"),
		"Demon Altar smashed on the first 80-damage Pwnhammer hit")
	check(scene.AltarSmashCount == 0, "AltarSmashCount incremented on partial hammer damage")
	var smash1_ok: bool = player.HammerVoxelAt(altar_voxel)
	await process_frame
	check(smash1_ok, "Second Pwnhammer hit did not smash the Demon Altar in Hardmode")
	check(not (is_instance_valid(altar) and altar.is_in_group("placed_station")), "Smashed altar remained in placed_station group")
	check(scene.IsDemonAltarBroken(altar_voxel), "Smashed altar position was not marked broken")
	check(scene.AltarSmashCount == 1, "AltarSmashCount should be 1, got %d" % scene.AltarSmashCount)

	var tier1: String = scene.LastAltarOreTier
	var block1: String = scene.LastAltarOreBlockId
	check(tier1 == "Cobalt" or tier1 == "Palladium", "First altar should pick Cobalt/Palladium, got " + tier1)
	check(block1 == tier1 + "Ore", "First altar ore block mismatch: %s vs %s" % [block1, tier1])
	check(scene.HardmodeCobaltOreTier == tier1, "Cobalt/Palladium tier was not persisted on Main")
	check(scene.LastAltarOreVeins > 0, "First altar generated no ore veins")
	check_ore_cells(block1, "Tier 1")
	var first_veins: int = scene.LastAltarOreVeins
	await verify_and_clear_wraiths("Tier 1")

	if scene.GetLastAltarOreCellCount() > 0:
		var target1: Vector3i = scene.GetLastAltarOreCell(0)
		check(not player.HitVoxelWithTool(target1, "GoldPickaxe"), "GoldPickaxe must not mine Cobalt/Palladium")
		check(scene.GetVoxelBlockId(target1) == block1, "Insufficient pick changed tier-1 ore")
		check(not player.HitVoxelWithTool(target1, "MoltenPickaxe"), "Tier-1 ore should take two Molten Pickaxe hits")
		check(scene.GetVoxelBlockId(target1) == block1, "Tier-1 ore broke too early")
		check(player.HitVoxelWithTool(target1, "MoltenPickaxe"), "Molten Pickaxe (100) did not mine tier-1 ore")
		check(scene.GetVoxelBlockId(target1) == "Air", "Mined tier-1 ore cell is not Air")
		player.CollectAllWorldDropsForTest()
		check(player.CountInventoryItem(block1) >= 1, "Mined tier-1 ore did not drop " + block1)

	# 3. Second altar -> Mythril/Orichalcum (110 pick power).
	var smash2_ok: bool = await smash_extra_altar(1)
	check(smash2_ok, "Second Demon Altar smash failed")
	check(scene.AltarSmashCount == 2, "AltarSmashCount should be 2, got %d" % scene.AltarSmashCount)
	var tier2: String = scene.LastAltarOreTier
	var block2: String = scene.LastAltarOreBlockId
	check(tier2 == "Mythril" or tier2 == "Orichalcum", "Second altar should pick Mythril/Orichalcum, got " + tier2)
	check(block2 == tier2 + "Ore", "Second altar ore block mismatch")
	check(scene.HardmodeMythrilOreTier == tier2, "Mythril/Orichalcum tier was not persisted on Main")
	check_ore_cells(block2, "Tier 2")
	await verify_and_clear_wraiths("Tier 2")
	if scene.GetLastAltarOreCellCount() > 0:
		var target2: Vector3i = scene.GetLastAltarOreCell(0)
		check(not player.HitVoxelWithTool(target2, "MoltenPickaxe"), "Molten Pickaxe (100) must not mine Mythril/Orichalcum (110)")
		check(scene.GetVoxelBlockId(target2) == block2, "Tier-2 ore changed with insufficient pickaxe")
		check(not player.HitVoxelWithTool(target2, "CobaltPickaxe"), "Tier-2 ore (pick/3=36) should take three Cobalt Pickaxe hits")
		check(not player.HitVoxelWithTool(target2, "CobaltPickaxe"), "Second Cobalt Pickaxe hit should still crack tier-2 ore (72/100)")
		check(player.HitVoxelWithTool(target2, "CobaltPickaxe"), "Cobalt Pickaxe (110) did not mine tier-2 ore")
		check(scene.GetVoxelBlockId(target2) == "Air", "Mined tier-2 ore cell is not Air")
		player.CollectAllWorldDropsForTest()
		check(player.CountInventoryItem(block2) >= 1, "Mined tier-2 ore did not drop " + block2)

	# 4. Third altar -> Adamantite/Titanium (150 pick power).
	var smash3_ok: bool = await smash_extra_altar(2)
	check(smash3_ok, "Third Demon Altar smash failed")
	check(scene.AltarSmashCount == 3, "AltarSmashCount should be 3, got %d" % scene.AltarSmashCount)
	var tier3: String = scene.LastAltarOreTier
	var block3: String = scene.LastAltarOreBlockId
	check(tier3 == "Adamantite" or tier3 == "Titanium", "Third altar should pick Adamantite/Titanium, got " + tier3)
	check(block3 == tier3 + "Ore", "Third altar ore block mismatch")
	check(scene.HardmodeAdamantiteOreTier == tier3, "Adamantite/Titanium tier was not persisted on Main")
	check_ore_cells(block3, "Tier 3")
	await verify_and_clear_wraiths("Tier 3")
	if scene.GetLastAltarOreCellCount() > 0:
		var target3: Vector3i = scene.GetLastAltarOreCell(0)
		check(not player.HitVoxelWithTool(target3, "CobaltPickaxe"), "Cobalt Pickaxe (110) must not mine Adamantite/Titanium (150)")
		check(scene.GetVoxelBlockId(target3) == block3, "Tier-3 ore changed with insufficient pickaxe")
		check(not player.HitVoxelWithTool(target3, "MythrilPickaxe"), "Tier-3 ore (pick/4=37) should take three Mythril Pickaxe hits")
		check(not player.HitVoxelWithTool(target3, "MythrilPickaxe"), "Second Mythril Pickaxe hit should still crack tier-3 ore (74/100)")
		check(player.HitVoxelWithTool(target3, "MythrilPickaxe"), "Mythril Pickaxe (150) did not mine tier-3 ore")
		check(scene.GetVoxelBlockId(target3) == "Air", "Mined tier-3 ore cell is not Air")
		player.CollectAllWorldDropsForTest()
		check(player.CountInventoryItem(block3) >= 1, "Mined tier-3 ore did not drop " + block3)

	# 5. Fourth altar cycles back to Cobalt/Palladium with the reduced second-wave vein count.
	var smash4_ok: bool = await smash_extra_altar(3)
	check(smash4_ok, "Fourth Demon Altar smash failed")
	check(scene.AltarSmashCount == 4, "AltarSmashCount should be 4, got %d" % scene.AltarSmashCount)
	check(scene.LastAltarOreTier == tier1, "Fourth altar should reuse world tier " + tier1)
	check(scene.LastAltarOreBlockId == block1, "Fourth altar should reuse ore block " + block1)
	check(scene.LastAltarOreVeins < first_veins,
		"Second-wave altar should generate fewer veins (%d vs %d)" % [scene.LastAltarOreVeins, first_veins])
	await verify_and_clear_wraiths("Tier 4")

	await finish()

func finish() -> void:
	if not failed:
		print("Altar smash hardmode ore chain, Wraith spawns and pickaxe gates passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(1 if failed else 0)
