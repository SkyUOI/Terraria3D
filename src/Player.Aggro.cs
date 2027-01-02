using Terraria3D.entities;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 player aggro computation (Player.cs:14725, 20889-20980)
/// and Royal Gel pacification checks.
/// </summary>
public partial class Player
{
    public int DeathEpoch { get; private set; }
    public bool IsGhost { get; set; }
    public float PostDeathAggroGraceTimer { get; private set; }

    public void ClearPostDeathAggroGrace() => PostDeathAggroGraceTimer = 0f;

    public bool IsUsingItemForAggro => !ItemTimeIsZero || IsSwingingForSync;

    public int ArmorAggroIncrease => Equipment.ArmorAggroIncrease;

    public int EffectiveAggro
    {
        get
        {
            int aggro = Equipment.TotalEquipmentAggroOffset;

            // Vanilla Player.cs:20889-20894: Invisibility clamps aggro ceiling.
            if (IsInvisible)
            {
                if (!IsUsingItemForAggro && aggro > -750)
                    aggro = -750;
                else if (aggro > -250)
                    aggro = -250;
            }

            // Vanilla Player.cs:20896-20980: mutually exclusive stealth sources.
            if (SelectedItemIsPsychoKnife)
                aggro += PsychoStealthAggroOffset;
            else if (Equipment.HasShroomiteSet)
                aggro += ShroomiteStealthAggroOffset;
            else if (Equipment.HasVortexSet)
                aggro += VortexStealthAggroOffset;

            return aggro;
        }
    }

    public bool HasNoAggroForNpc(string? typeId) =>
        !IsDead && Equipment.HasRoyalGel && AggroSystem.IsRoyalGelPacified(typeId);
}
