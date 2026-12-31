using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.npcs;

public partial class Npc
{
    /// <summary>Vanilla NPC.GetPettingInfo: town pet offset distance and isPetSmall table.</summary>
    public PlayerPettingInfo GetPettingInfo(Player player)
    {
        int type = VanillaNpcIdMap.TryGet(TypeId, out int npcId) ? npcId : 0;
        bool isPetSmall = false;
        float num2 = 36f;
        switch (TypeId)
        {
            case "TownCat":
                isPetSmall = true;
                num2 = 28f;
                break;
            case "TownBunny":
                isPetSmall = true;
                num2 = 24f;
                break;
            case "TownSlimeBlue":
            case "TownSlimeGreen":
            case "TownSlimeOld":
            case "TownSlimePurple":
            case "TownSlimeRainbow":
            case "TownSlimeYellow":
                isPetSmall = true;
                num2 = 26f;
                break;
            case "TownSlimeRed":
                isPetSmall = true;
                num2 = 22f;
                break;
            case "TownSlimeCopper":
                isPetSmall = true;
                num2 = 20f;
                break;
        }

        Vector3 horizontal = player.GlobalPosition - GlobalPosition;
        horizontal.Y = 0f;
        Vector3 dir = horizontal.LengthSquared() > 0.0001f
            ? horizontal.Normalized()
            : Vector3.Left;
        return PlayerPettingInfo.ForNpc(this, type, TypeId,
            dir * (num2 * PlayerPettingInfo.PixelWorldSize), isPetSmall);
    }
}
