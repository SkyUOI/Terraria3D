extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Guide books:
# - 4767 DontHurtCrittersBook <-> 5453 Inactive
# - 5309 DontHurtNatureBook <-> 5454 Inactive
# - 5323 DontHurtComboBook <-> 5455 Inactive
# Active books work from inventory (main/coins/ammo/open Void Vault), are swapped by
# right-click only when stack == 1 (Grab sound), are never equipped, and never use on left click.
# Critter book blocks Melee/Ranged/Magic damage to AmbientCritter/GraveyardCritter/StatueCritter;
# Summon (minions/sentries) and Contact damage remain allowed.
# Nature book blocks cutting/mining Cobweb, thorns, Larva, Antlion Eggs, Rolling Cactus,
# TNT Barrel, Bee Hive and Cracked dungeon bricks.

const PAIRS := [
	["DontHurtCrittersBook", "DontHurtCrittersBookInactive", 4767, 5453],
	["DontHurtNatureBook", "DontHurtNatureBookInactive", 5309, 5454],
	["DontHurtComboBook", "DontHurtComboBookInactive", 5323, 5455],
]

const NATURE_BLOCK_IDS := [
	"CobwebBlock", "Larva", "CorruptThorns", "CrimsonThorns", "JungleThorns",
	"PlanteraThorns", "CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
]

const NATURE_FURNITURE_IDS := ["TNTBarrel", "RollingCactus", "AntlionEggs", "BeeHive"]

var world: Node
var player: CharacterBody3D
var ui: Control

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.ResetGuideBooksForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func _select(player: CharacterBody3D, item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _right_click_slot(slot_name: String) -> void:
	var slot := ui.find_child(slot_name, true, false) as Control
	assert_object(slot).is_not_null()
	if slot == null:
		return
	var pos := slot.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = MOUSE_BUTTON_RIGHT
		ev.pressed = pressed
		get_tree().root.push_input(ev, true)
	await get_tree().process_frame
	await get_tree().process_frame

func _clear_critters() -> void:
	for group in ["ambient_critters", "graveyard_critters"]:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame

func test_guide_book_toggle_pairs_stack_rule_and_inventory_right_click() -> void:
	await _spawn_world()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	for row in PAIRS:
		var active_id := str(row[0])
		var inactive_id := str(row[1])
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(row[2]))).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(row[3]))).is_true()

		# Selected world right-click toggles stack==1 and plays vanilla AfterItemSwap Grab.
		_select(player, active_id, 1)
		var toggles_before := int(player.GuideBookTogglesForTest)
		var played_before := int(sm.PlayedCount)
		assert_bool(player.UseAlternateItem()).override_failure_message(
			"UseAlternateItem should toggle " + active_id).is_true()
		assert_int(int(player.CountInventoryItem(active_id))).is_equal(0)
		assert_int(int(player.CountInventoryItem(inactive_id))).is_equal(1)
		assert_int(int(player.GuideBookTogglesForTest)).is_equal(toggles_before + 1)
		assert_int(int(sm.PlayedCount)).is_greater(played_before)
		assert_str(str(sm.LastSpatialSound)).is_equal("Grab")
		assert_bool(player.UseAlternateItem()).is_true()
		assert_int(int(player.CountInventoryItem(active_id))).is_equal(1)
		assert_int(int(player.CountInventoryItem(inactive_id))).is_equal(0)

		# Vanilla ItemSlot stack==1 gate: a stack of 2 does not swap (and never equips).
		player.ClearEquippedGear()
		_select(player, active_id, 2)
		toggles_before = int(player.GuideBookTogglesForTest)
		assert_bool(player.UseAlternateItem()).override_failure_message(
			active_id + " stack 2 must not toggle").is_false()
		assert_int(int(player.CountInventoryItem(active_id))).is_equal(2)
		assert_int(int(player.GuideBookTogglesForTest)).is_equal(toggles_before)

		# Left-click hotbar use is inert (not a tool/weapon/consumable/equip).
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(0.0, 0.0001)
		assert_int(int(player.CountInventoryItem(active_id))).is_equal(2)
		assert_bool(player.HasEquippedAccessoryForTest(active_id)).is_false()

	# Inventory right-click toggles the slot item without picking it up or equipping.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("DontHurtCrittersBook", 1)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	await _right_click_slot("InvSlot_0")
	assert_int(int(player.CountInventoryItem("DontHurtCrittersBook"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("DontHurtCrittersBookInactive"))).is_equal(1)
	assert_bool(player.HasEquippedAccessoryForTest("DontHurtCrittersBook")).is_false()
	assert_bool(player.HasEquippedAccessoryForTest("DontHurtCrittersBookInactive")).is_false()
	await _right_click_slot("InvSlot_0")
	assert_int(int(player.CountInventoryItem("DontHurtCrittersBook"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("DontHurtCrittersBookInactive"))).is_equal(0)

	# Inventory right-click on stack 2 leaves it untouched and not equipped.
	player.ClearMainInventory()
	player.GiveItem("DontHurtCrittersBook", 2)
	ui.RefreshAllHud()
	await get_tree().process_frame
	await _right_click_slot("InvSlot_0")
	assert_int(int(player.CountInventoryItem("DontHurtCrittersBook"))).is_equal(2)
	assert_bool(player.HasEquippedAccessoryForTest("DontHurtCrittersBook")).is_false()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_guide_book_effect_flags_inventory_ammo_and_open_void_bag() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	assert_bool(bool(player.DontHurtCrittersActive)).is_false()
	assert_bool(bool(player.DontHurtNatureActive)).is_false()

	player.ClearMainInventory()
	player.GiveItem("DontHurtCrittersBook", 1)
	assert_bool(bool(player.DontHurtCrittersActive)).is_true()
	assert_bool(bool(player.DontHurtNatureActive)).is_false()

	player.ClearMainInventory()
	player.GiveItem("DontHurtNatureBook", 1)
	assert_bool(bool(player.DontHurtCrittersActive)).is_false()
	assert_bool(bool(player.DontHurtNatureActive)).is_true()

	player.ClearMainInventory()
	player.GiveItem("DontHurtComboBook", 1)
	assert_bool(bool(player.DontHurtCrittersActive)).is_true()
	assert_bool(bool(player.DontHurtNatureActive)).is_true()

	for inactive_id in ["DontHurtCrittersBookInactive", "DontHurtNatureBookInactive", "DontHurtComboBookInactive"]:
		player.ClearMainInventory()
		player.GiveItem(str(inactive_id), 1)
		assert_bool(bool(player.DontHurtCrittersActive)).override_failure_message(
			inactive_id + " should not enable critter protection").is_false()
		assert_bool(bool(player.DontHurtNatureActive)).override_failure_message(
			inactive_id + " should not enable nature protection").is_false()

	# Vanilla UpdateEquips scans all 58 inventory slots including the four ammo slots.
	player.ClearMainInventory()
	player.SetAmmoSlotForTest(0, "DontHurtCrittersBook", 1, 0)
	assert_bool(bool(player.DontHurtCrittersActive)).override_failure_message(
		"Book in ammo slot should still be active").is_true()
	player.SetAmmoSlotForTest(0, "", 0, 0)

	# Open Void Bag (4131 present) scans bank4 items.
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.SetBankSlotForTest(-5, 0, "DontHurtCrittersBook", 1, 0)
	assert_bool(bool(player.DontHurtCrittersActive)).is_false()
	player.GiveItem("VoidLens", 1)
	assert_bool(bool(player.DontHurtCrittersActive)).override_failure_message(
		"Book inside an open Void Bag should be active").is_true()
	assert_bool(player.SelectItemById("VoidLens")).is_true()
	assert_bool(player.UseAlternateItem()).is_true() # closes the bag -> ClosedVoidBag
	assert_bool(bool(player.DontHurtCrittersActive)).override_failure_message(
		"Book inside a closed Void Bag should be inactive").is_false()
	player.ClearSharedBanksForTest()
	await Helper.dispose_world(self, world)

func test_critter_book_blocks_player_damage_but_allows_summon_and_contact() -> void:
	await _spawn_world()
	var pos: Vector3 = player.global_position + Vector3(1.5, 0.6, 0.0)
	var spawner = world.SpawnManager
	await _clear_critters()

	# With active Critter Companionship / Combo books, Melee(0)/Ranged(1)/Magic(2) do nothing.
	for book_id in ["DontHurtCrittersBook", "DontHurtComboBook"]:
		await _clear_critters()
		player.ClearMainInventory()
		player.GiveItem(str(book_id), 1)
		assert_bool(bool(player.DontHurtCrittersActive)).is_true()
		var bunny = spawner.SpawnAmbientCritterForTest("Bunny", pos)
		assert_object(bunny).is_not_null()
		bunny.set_physics_process(false)
		var hp_before := int(bunny.Health.CurrentHealth)
		for dmg_type in [0, 1, 2]:
			bunny.TakeDamage(10, Vector3.ZERO, 0.0, dmg_type)
			assert_int(int(bunny.Health.CurrentHealth)).override_failure_message(
				"%s blocked damage type %d on critter" % [book_id, dmg_type]).is_equal(hp_before)
			assert_bool(bool(bunny.IsDead)).is_false()
		assert_bool(bool(bunny.IsDead)).is_false()
		# Summon (minion/sentry, type 3) is allowed by vanilla CanNPCBeHitByPlayerOrPlayerProjectile.
		bunny.TakeDamage(10, Vector3.ZERO, 0.0, 3)
		assert_bool(bool(bunny.IsDead)).override_failure_message(
			"Summon damage must still hit critters").is_true()

		# Contact/trap-like damage (type 6) is allowed too.
		var bunny2 = spawner.SpawnAmbientCritterForTest("Bunny", pos + Vector3(0.5, 0.0, 0.0))
		assert_object(bunny2).is_not_null()
		bunny2.set_physics_process(false)
		bunny2.TakeDamage(10, Vector3.ZERO, 0.0, 6)
		assert_bool(bool(bunny2.IsDead)).is_true()

	# Nature book alone and inactive Critter book do not protect critters.
	for non_critter_book in ["DontHurtNatureBook", "DontHurtCrittersBookInactive"]:
		await _clear_critters()
		player.ClearMainInventory()
		player.GiveItem(str(non_critter_book), 1)
		var bunny = spawner.SpawnAmbientCritterForTest("Bunny", pos)
		assert_object(bunny).is_not_null()
		bunny.set_physics_process(false)
		bunny.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_bool(bool(bunny.IsDead)).override_failure_message(
			"%s should not block critter damage" % str(non_critter_book)).is_true()

	# GraveyardCritter (Maggot) is also protected by an active Critter book.
	await _clear_critters()
	player.ClearMainInventory()
	player.GiveItem("DontHurtCrittersBook", 1)
	var maggot = spawner.SpawnGraveyardCritter("Maggot", pos)
	assert_object(maggot).is_not_null()
	if maggot != null:
		maggot.set_physics_process(false)
		var maggot_hp := int(maggot.Health.CurrentHealth)
		maggot.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_int(int(maggot.Health.CurrentHealth)).is_equal(maggot_hp)
		player.ClearMainInventory()
		maggot.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_bool(bool(maggot.IsDead)).override_failure_message(
			"Maggot should die after removing the guide book").is_true()
	await _clear_critters()
	await Helper.dispose_world(self, world)

func test_nature_book_blocks_protected_blocks_and_furniture_and_allows_after_removal() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	for id in NATURE_BLOCK_IDS:
		assert_bool(player.BlocksNatureDestruction(str(id))).is_false()
	player.GiveItem("DontHurtNatureBook", 1)
	for id in NATURE_BLOCK_IDS + NATURE_FURNITURE_IDS:
		assert_bool(player.BlocksNatureDestruction(str(id))).override_failure_message(
			"DontHurtNature should protect " + str(id)).is_true()
	assert_bool(bool(player.DontHurtNatureActive)).is_true()
	assert_bool(bool(player.DontHurtCrittersActive)).is_false()
	assert_bool(player.BlocksNatureDestruction("StoneBlock")).is_false()
	assert_bool(player.BlocksNatureDestruction("HerbSprout")).is_false()

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 36, 0)
	for dx in range(-3, 4):
		for dz in range(-3, 4):
			for dy in range(-2, 8):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)
	var protected_cells: Array = []
	var idx := 0
	for block_id in NATURE_BLOCK_IDS:
		var cell := base + Vector3i(idx - 4, 2, 0)
		tool.set_voxel(cell, int(world.GetBlockModel(str(block_id))))
		protected_cells.append([cell, str(block_id)])
		idx += 1
	var mine_cell := base + Vector3i(0, 4, 2)
	tool.set_voxel(mine_cell, int(world.GetBlockModel("CobwebBlock")))
	await get_tree().process_frame

	# Active Nature book rejects both tool voxel mining and cut-plant paths; blocks remain.
	for entry in protected_cells:
		var cell: Vector3i = entry[0]
		var block_id: String = str(entry[1])
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Active Nature book must block HitVoxelWithTool(" + block_id + ")").is_false()
		assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
			"Protected block must remain: " + block_id).is_equal(block_id)

	# One protected block via MineVoxelAt is also blocked while active.
	assert_bool(player.MineVoxelAt(mine_cell, false)).is_false()
	assert_str(str(world.GetVoxelBlockId(mine_cell))).is_equal("CobwebBlock")

	# Toggle to inactive: now Cobweb, CorruptThorns and CrackedBlueBrick break normally.
	player.ClearMainInventory()
	player.GiveItem("DontHurtNatureBook", 1)
	assert_bool(player.SelectItemById("DontHurtNatureBook")).is_true()
	assert_bool(player.UseAlternateItem()).is_true()
	assert_bool(bool(player.DontHurtNatureActive)).is_false()
	assert_bool(player.BlocksNatureDestruction("CobwebBlock")).is_false()
	for entry in protected_cells:
		var block_id: String = str(entry[1])
		if block_id not in ["CobwebBlock", "CorruptThorns", "CrackedBlueBrick"]:
			continue
		var cell: Vector3i = entry[0]
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Inactive Nature book should allow mining " + block_id).is_true()
		assert_str(str(world.GetVoxelBlockId(cell))).is_equal("Air")
	# The same MineVoxelAt path now succeeds too.
	assert_bool(player.MineVoxelAt(mine_cell, false)).is_true()
	assert_str(str(world.GetVoxelBlockId(mine_cell))).is_equal("Air")

	# Critter protection and nature protection are independent flags on Combo book.
	player.ClearMainInventory()
	player.GiveItem("DontHurtComboBook", 1)
	assert_bool(bool(player.DontHurtNatureActive)).is_true()
	assert_bool(bool(player.DontHurtCrittersActive)).is_true()
	await Helper.dispose_world(self, world)
