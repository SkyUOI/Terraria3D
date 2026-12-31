using System;
using Godot;
using Terraria3D.audio;

namespace Terraria3D;

/// <summary>
/// Vanilla Player.ItemCheck_PlayInstruments paths that are not magic weapons:
/// - Bell (Item 507) plays SoundID.Item35 and Harp (Item 508) plays Item26 with
///   Main.musicPitch quantized to 1/6 over the normalized cursor range [-1, 1].
/// - Rain Song/CarbonGuitar (4057) and Ivy Guitar (4372) call PlayGuitarChord:
///   six range bands select legacy types 47..52 (Item_133..138) with 1/10 chance
///   of random -0.5..0.5 pitchOffset (RollOnlyBadLuckExtreme(10) == 0).
/// </summary>
public partial class Player
{
    public const float InstrumentUseTimeSeconds = 12f / 60f;
    public const float InstrumentApproxFullRangeWorld = 20f;
    public const int InstrumentMusicNotes = 6;
    /// <summary>
    /// Final 3D DrumSet interaction mapping: the placed model occupies the vanilla
    /// TileID 486 3x2 X/Y footprint in one Z voxel slice; the player's center cell
    /// may be on that slice or immediately in front/behind it (|dz| &lt;= 1).
    /// </summary>
    public const int DrumSetInteractionDepthCells = 1;
    /// <summary>Deterministic normalized cursor range [0,1]; negative uses camera aim.</summary>
    public float InstrumentRangeOverrideForTest { get; set; } = -1f;
    /// <summary>Deterministic RollOnlyBadLuckExtreme(10) roll: 0 = extreme bad luck, negative = random.</summary>
    public int InstrumentLuckRollOverrideForTest { get; set; } = -1;
    public string LastInstrumentSoundName { get; private set; } = string.Empty;
    public int InstrumentUseCount { get; private set; }

    internal bool TryUseVanillaInstrument(items.ItemStack selected)
    {
        string? itemId = selected?.ItemId;
        if (itemId is "Bell" or "Harp")
        {
            float pitch = QuantizeInstrumentMusicPitch(ResolveInstrumentRangeNormalized());
            // Vanilla Player.ItemCheck_PlayInstruments defaults to SoundID.Item26
            // and overrides type 507 Bell to SoundID.Item35; Harp (508) stays 26.
            int style = itemId == "Bell" ? 35 : 26;
            PlayInstrumentNote(style, pitch);
            _useCooldown = Mathf.Max(_useCooldown, InstrumentUseTimeSeconds);
            return true;
        }
        if (itemId is "CarbonGuitar" or "IvyGuitar")
        {
            PlayGuitarInstrumentChord(ResolveInstrumentRangeNormalized());
            _useCooldown = Mathf.Max(_useCooldown, InstrumentUseTimeSeconds);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla ItemCheck_PlayInstruments side paths for items whose normal tool/magic
    /// attack continues after the instrument sound: TheAxe (Item47), SparkleGuitar
    /// (guitar chord), and DrumStick (PlayDrums while near a placed DrumSet).
    /// Returns true when the instrument consumed the item use (DrumStick).
    /// </summary>
    internal bool TryUseVanillaSideEffectInstrument(items.ItemStack selected, bool freshClick)
    {
        string? itemId = selected?.ItemId;
        if (itemId == "TheAxe")
        {
            // Vanilla ItemCheck_PlayInstruments plays SoundID.Item47 only on the
            // fresh mouse click (Main.mouseLeft && mouseLeftRelease); held autoReuse
            // continues the tool attack silently.
            if (freshClick)
                PlayInstrumentNote(47, QuantizeInstrumentMusicPitch(ResolveInstrumentRangeNormalized()));
            return false;
        }
        if (itemId == "SparkleGuitar")
        {
            PlayGuitarInstrumentChord(ResolveInstrumentRangeNormalized());
            return false;
        }
        if (itemId == "DrumStick")
        {
            // Vanilla plays PlayDrums only when Player.Center's tile is DrumSet 486
            // on a fresh left/right click; the item animation still consumes item time.
            if (freshClick && IsPlayerCenterOnDrumSet())
                PlayDrumsInstrumentChord(ResolveInstrumentRangeNormalized());
            _useCooldown = Mathf.Max(_useCooldown, InstrumentUseTimeSeconds);
            return true;
        }
        return false;
    }

    /// <summary>Fresh right-click DrumStick path (vanilla mouseRight && mouseRightRelease).</summary>
    public bool TryPlayDrumStickRightClick()
    {
        if (Inventory.SelectedItem?.ItemId != "DrumStick") return false;
        if (!IsPlayerCenterOnDrumSet()) return false;
        PlayDrumsInstrumentChord(ResolveInstrumentRangeNormalized());
        _useCooldown = Mathf.Max(_useCooldown, InstrumentUseTimeSeconds);
        return true;
    }

    private static float QuantizeInstrumentMusicPitch(float range)
    {
        float pitch = Mathf.Clamp(range * 2f - 1f, -1f, 1f);
        // Vanilla: (float)Math.Round(num6 * (float)musicNotes) / musicNotes
        // uses banker's rounding (MidpointRounding.ToEven), not Mathf.Round's
        // away-from-zero midpoint behavior.
        return (float)Math.Round(pitch * InstrumentMusicNotes) / InstrumentMusicNotes;
    }

    private void PlayInstrumentNote(int style, float musicPitch)
    {
        var sm = SoundManager.Instance;
        if (sm == null || !GodotObject.IsInstanceValid(sm)) return;
        sm.MusicPitch = musicPitch;
        sm.PlayLegacy(2, style, GlobalPosition);
        LastInstrumentSoundName = $"Item_{style}";
        InstrumentUseCount++;
    }

    private bool IsPlayerCenterOnDrumSet()
    {
        if (_main?.Terrain == null || _main.SpatialIndex == null) return false;
        // Vanilla checks Main.tile[(int)base.Center.X / 16, (int)base.Center.Y / 16]
        // for TileID.DrumSet (486). Tile 486 uses TileObjectData.Style3x2
        // (Width 3, Height 2, Origin (1,1) bottom-center). The 3D floor model owns
        // that 3x2 X/Y footprint in one Z voxel slice; accept the same center cell
        // in that slice or one voxel directly in front/behind (3x2x3 interaction
        // volume) so a player in a 3D world can stand beside the one-voxel-deep prop.
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        var cell = new Vector3I(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        for (int dz = -DrumSetInteractionDepthCells; dz <= DrumSetInteractionDepthCells; dz++)
        {
            PlacedHouseItem? model = _main.SpatialIndex.FindFloorModelAt(
                new Vector3I(cell.X, cell.Y, cell.Z + dz));
            if (model != null && GodotObject.IsInstanceValid(model) &&
                !model.IsQueuedForDeletion() && model.FurnitureId == "DrumSet")
                return true;
        }
        return false;
    }

    private void PlayDrumsInstrumentChord(float range)
    {
        int legacyType = range > 9f / 10f ? 59 :
            range > 8f / 10f ? 58 :
            range > 7f / 10f ? 53 :
            range > 6f / 10f ? 57 :
            range > 5f / 10f ? 62 :
            range > 4f / 10f ? 61 :
            range > 3f / 10f ? 54 :
            range > 2f / 10f ? 56 :
            range > 1f / 10f ? 55 : 60;
        var sm = SoundManager.Instance;
        if (sm == null || !GodotObject.IsInstanceValid(sm)) return;
        sm.PlayLegacy(legacyType, 1, GlobalPosition);
        LastInstrumentSoundName = $"Item_{139 + legacyType - 53}";
        InstrumentUseCount++;
    }

    private float ResolveInstrumentRangeNormalized()
    {
        if (InstrumentRangeOverrideForTest >= 0f)
            return Mathf.Clamp(InstrumentRangeOverrideForTest, 0f, 1f);
        if (_camera3D == null) return 0f;
        Vector3 playerCenter = GlobalPosition + Vector3.Up * 1.2f;
        Vector3 aim = _main?.Terrain != null
            ? ResolveMagicAimPoint(40f, 14f)
            : _camera3D.GlobalPosition - _camera3D.GlobalBasis.Z.Normalized() * 14f;
        float distance = aim.DistanceTo(playerCenter);
        return Mathf.Clamp(distance / InstrumentApproxFullRangeWorld, 0f, 1f);
    }

    private void PlayGuitarInstrumentChord(float range)
    {
        bool extremeBadLuck = InstrumentLuckRollOverrideForTest >= 0
            ? InstrumentLuckRollOverrideForTest == 0
            : GD.RandRange(0, 9) == 0;
        float pitchOffset = extremeBadLuck ? GD.RandRange(-50, 50) * 0.01f : 0f;
        int legacyType = range > 5f / 6f ? 49 :
            range > 4f / 6f ? 48 :
            range > 3f / 6f ? 47 :
            range > 2f / 6f ? 51 :
            range > 1f / 6f ? 52 : 50;
        var sm = SoundManager.Instance;
        if (sm == null || !GodotObject.IsInstanceValid(sm)) return;
        sm.PlayLegacy(legacyType, 1, GlobalPosition, 1f, pitchOffset, 0f);
        LastInstrumentSoundName = $"Item_{legacyType + 86}";
        InstrumentUseCount++;
    }
}
