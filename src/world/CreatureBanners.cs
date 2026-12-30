using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

internal sealed class BannerProgress
{
    internal Dictionary<string, int> BannerKills { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, int> BannerClaims { get; } = new(StringComparer.Ordinal);
    internal HashSet<string> NewBanners { get; } = new();
    internal bool BannerNotice;
    internal int BannerRevision;

    internal void Clear()
    {
        BannerKills.Clear();
        BannerClaims.Clear();
        NewBanners.Clear();
        BannerNotice = false;
        BannerRevision++;
    }
}

public partial class Player
{
    private sealed class BannerWindCell
    {
        public int Tick;
        public int DirectionX;
    }

    private const int BannerWindLifetimeTicks = 60;
    private readonly HashSet<string> _nearbyBanners = new();
    private readonly Dictionary<Vector3I, BannerWindCell> _bannerWindCells = new();
    private int _bannerWindTick;
    private float _bannerWindTickAccumulator;

    public int BannerWindTick => _bannerWindTick;

    /// <summary>
    /// 3D mapping of TileDrawing.WindGrid.ScanPlayer: while a living player moves, stamp every
    /// voxel cell touched by the player capsule with the current tick and horizontal velocity sign.
    /// Banners sample these cells for a decaying cloth push.
    /// </summary>
    private void ScanBannerWindGrid()
    {
        _bannerWindTick++;
        if (_main?.Terrain == null) return;
        if ((_bannerWindTick & 63) == 0)
        {
            List<Vector3I>? expired = null;
            foreach (var pair in _bannerWindCells)
                if (_bannerWindTick - pair.Value.Tick > BannerWindLifetimeTicks)
                    (expired ??= []).Add(pair.Key);
            if (expired != null)
                foreach (var cell in expired) _bannerWindCells.Remove(cell);
        }
        if (IsDead || Velocity.LengthSquared() < 0.0001f) return;
        float vx = Velocity.X;
        float vz = Velocity.Z;
        int directionX = Mathf.Abs(vx) >= Mathf.Abs(vz) ? System.Math.Sign(vx) : System.Math.Sign(vz);
        if (directionX == 0) return;
        float halfHeight = 0.725f;
        float radius = 0.45f;
        if (BodyShape?.Shape is CapsuleShape3D capsule)
        {
            halfHeight = capsule.Height * 0.5f;
            radius = capsule.Radius;
        }
        Vector3 origin = GlobalPosition;
        Vector3I min = (Vector3I)_main.Terrain.ToLocal(origin - new Vector3(radius, halfHeight, radius)).Floor();
        Vector3I max = (Vector3I)_main.Terrain.ToLocal(origin + new Vector3(radius, halfHeight, radius)).Floor();
        for (int x = min.X; x <= max.X; x++)
        {
            for (int y = min.Y; y <= max.Y; y++)
            {
                for (int z = min.Z; z <= max.Z; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (!_bannerWindCells.TryGetValue(cell, out var wind))
                    {
                        wind = new BannerWindCell();
                        _bannerWindCells[cell] = wind;
                    }
                    wind.Tick = _bannerWindTick;
                    wind.DirectionX = directionX;
                }
            }
        }
    }

    /// <summary>
    /// TileDrawing.GetHighestWindGridPushComplex for the banner's three-cell column
    /// (pushAnimationTimeTotal 60, totalPushForce 1.26, 3 loops, alternating direction).
    /// </summary>
    internal float BannerWindPush(Vector3I top)
    {
        if (_bannerWindTick <= 0) return 0f;
        int youngest = int.MaxValue;
        float result = 0f;
        for (int i = 0; i < 3; i++)
        {
            if (!_bannerWindCells.TryGetValue(top + Vector3I.Down * i, out var wind)) continue;
            int age = _bannerWindTick - wind.Tick;
            if (age <= 0 || age > BannerWindLifetimeTicks || age >= youngest) continue;
            youngest = age;
            float normalized = age / (float)BannerWindLifetimeTicks;
            int loopIndex = (int)(normalized * 3f);
            float fraction = normalized * 3f % 1f;
            int direction = loopIndex % 2 == 1 ? -wind.DirectionX : wind.DirectionX;
            float amplitude = 1.26f * direction * (3 - loopIndex);
            result = fraction > 0.5f ? (1f - fraction) * amplitude : fraction * amplitude;
        }
        return result;
    }

    // A visiting client must never write the host's rewards into its local world.
    internal BannerProgress Banners => _main.Network?.IsClient == true
        ? _main.Network.RemoteBanners : _main.Persistence.Banners;

    public int BannerThreshold(string item) => BannerCatalog.Thresholds.GetValueOrDefault(item);
    public int BannerKills(string item) => Banners.BannerKills.GetValueOrDefault(item);

    public int BannerClaims(string item) => Banners.BannerClaims.GetValueOrDefault(item);

    internal void CreditBannerKill(string npc)
    {
        if (_main.Network?.IsClient == true ||
            !BannerCatalog.ByNpc.TryGetValue(npc, out var entry) || !entry.Counts) return;

        string item = entry.Item;
        int previous = BannerKills(item);
        if (previous == int.MaxValue) return;
        int count = previous + 1;
        bool milestone = count % BannerThreshold(item) == 0;
        int pending = BannerClaims(item);
        if (milestone && pending < 9999) pending++;
        string killer = milestone ? _main.Network?.BannerAttacker ?? PlayerName : "";
        SetBannerState(item, count, pending, killer, milestone);
        _main.Network?.SyncBanner(item, count, pending, killer, milestone);
    }

    internal void SetBannerState(string item, int count, int pending, string killer, bool milestone)
    {
        var state = Banners;
        state.BannerKills[item] = count;
        if (BannerClaims(item) != pending)
        {
            if (pending == 0)
            {
                state.BannerClaims.Remove(item);
                state.NewBanners.Remove(item);
                state.BannerNotice &= state.NewBanners.Count > 0;
            }
            else
            {
                if (milestone && BannerClaims(item) == 0) state.NewBanners.Add(item);
                state.BannerClaims[item] = pending;
                if (milestone) state.BannerNotice |= state.NewBanners.Contains(item);
            }
            state.BannerRevision++;
        }
        if (!milestone) return;
        string npc = BannerName(item);
        string message = string.IsNullOrEmpty(killer)
            ? string.Format(Tr("Main.Game.EnemiesDefeatedAnnouncement"), count, npc)
            : string.Format(Tr("Main.Game.EnemiesDefeatedByAnnouncement"), killer, count, npc);
        _main.MainGameUi?.PushStatusMessage(message, Color.Color8(250, 250, 0));
    }

    internal int TakeBanners(string item, int requested)
    {
        if (_main.Network?.IsClient == true || requested <= 0) return 0;
        int pending = BannerClaims(item);
        int granted = System.Math.Min(pending, requested);
        if (granted == 0) return 0;
        SetBannerState(item, BannerKills(item), pending - granted, "", false);
        _main.Network?.SyncBanner(item, BannerKills(item), pending - granted, "", false);
        return granted;
    }

    internal int ReceiveBanners(string item, int amount)
    {
        if (amount <= 0) return 0;
        var held = Inventory.Held;
        if (!IsDead && _main.MainGameUi?.PlayerInventoryOpen == true &&
            (held.IsEmpty || held.ItemId == item && held.PrefixId == 0))
        {
            int moved = System.Math.Min(amount, ItemRegistry.Get(item).MaxStack - held.Amount);
            Inventory.Held = new ItemStack(item, held.Amount + moved);
            amount -= moved;
        }
        if (amount > 0) amount = Inventory.AddItem(item, amount);
        if (amount > 0 && _main.Network?.IsClient != true &&
            _main.SpawnManager.SpawnDroppedItem(item, amount, GlobalPosition) != null) return 0;
        return amount;
    }

    private string BannerName(string item) => Tr("NPCs.NPCName." + BannerCatalog.Representative[item]);

    private void ScanBanners(Vector3? position = null)
    {
        _nearbyBanners.Clear();
        if (_main?.Terrain == null || (IsDead && !position.HasValue)) return;
        var center = (Vector3I)_main.Terrain.ToLocal(position ?? GlobalPosition).Floor();
        // SceneMetrics.ZoneScanSize = 169 x 124. Mirror X on Z, invert Y,
        // and count a banner when any of its three cells intersects the box.
        _main.SpatialIndex.PruneCreatureBanners();
        var banners = _main.SpatialIndex.CreatureBanners;
        for (int i = 0; i < banners.Count; i++)
        {
            var flag = banners[i];
            if (flag.GetParent() != _main || flag.IsQueuedForDeletion()) continue;
            var d = flag.VoxelPos - center;
            if (Mathf.Abs(d.X) <= 84 && Mathf.Abs(d.Z) <= 84 && d.Y >= -61 && d.Y - 2 <= 62)
                _nearbyBanners.Add(flag.FurnitureId);
        }
    }

    private float _bannerBuffTime;

    private void UpdateBannerBuff(float delta)
    {
        _bannerWindTickAccumulator += Mathf.Min(delta, 0.1f) * 60f;
        int steps = 0;
        while (_bannerWindTickAccumulator >= 1f && steps < 4)
        {
            _bannerWindTickAccumulator -= 1f;
            steps++;
        }
        if (steps == 0 && _bannerWindTick == 0) steps = 1;
        for (int i = 0; i < steps; i++) ScanBannerWindGrid();
        ScanBanners();
        // Vanilla refreshes buff 147 for two ticks while in range.
        // Manage the short timeout here because BuffManager treats exactly zero as permanent.
        if (_nearbyBanners.Count > 0)
        {
            _bannerBuffTime = 2f / 60;
            if (!HasBuff("MonsterBanner")) Buffs.ApplyBuff("MonsterBanner", 0f, log: false);
        }
        else if (_bannerBuffTime > 0 && (_bannerBuffTime -= delta) <= 0)
            RemoveBuff("MonsterBanner");
    }

    public bool HasBannerFor(string npc)
    {
        if (!BannerCatalog.ByNpc.TryGetValue(npc, out var entry)) return false;
        ScanBanners();
        return _nearbyBanners.Contains(entry.Item);
    }

    internal string BannerDetails()
    {
        var text = new System.Text.StringBuilder();
        foreach (string item in BannerCatalog.Representative.Keys)
            if (_nearbyBanners.Contains(item)) text.Append('\n').Append(BannerName(item));
        return text.ToString();
    }

    // ItemID.BannerEffect(strength), evaluated before defense. Master clamps at Expert.
    internal int BannerDamage(string npc, int damage, bool incoming)
    {
        if (damage <= 0 || !BannerCatalog.ByNpc.TryGetValue(npc, out var entry)) return damage;
        Vector3? remote = incoming ? null : _main.Network?.BannerAttackPosition;
        ScanBanners(remote);
        bool active = _nearbyBanners.Contains(entry.Item);
        if (remote.HasValue) ScanBanners();
        if (!active) return damage;
        float strength = BannerCatalog.Strength(entry.Item);
        float expertReceived = 1f / (1f + strength);
        float multiplier = incoming
            ? (_main.IsExpertOrMaster ? expertReceived : (1f + expertReceived) / 2f)
            : 1f + strength * (_main.IsExpertOrMaster ? 1f : 0.5f);
        return (int)(damage * multiplier);
    }
}
