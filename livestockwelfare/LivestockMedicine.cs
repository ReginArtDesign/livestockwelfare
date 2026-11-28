using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// Herbal medicine (MedicineSettings): items fed by hand (sneak + hold right click) to a sick animal.
/// A mild remedy (a medicinal herb) cures a mild illness; a strong one (the herbal bolus, healing
/// potions) cures a serious one too. Known on both sides, so the client knows which held items are
/// medicine: the lists below, plus any item or block whose attributes say
/// <c>livestockwelfareRemedy: "mild"</c> or <c>"strong"</c> (for other mods to add theirs).
/// Liquid medicine (a potion) is given from its container, a sip at a time.
/// </summary>
public static class LivestockMedicine
{
    public const string RemedyAttribute = "livestockwelfareRemedy";

    // Wildcards; codes of mods that aren't installed simply match nothing.
    static readonly string[] MildCodes =
    {
        // Base game: horsetail and mugwort grow wild, licorice is a crop.
        "game:flower-horsetail-*", "game:flower-mugwort-*", "game:spice-licorice-*",
        // Culinary herbs (creative only in the base game, but other mods make them obtainable).
        "game:herb-*", "game:herbbundle-*",
        // Alchemy: cuttings of the same plants, and catmint, which it uses in healing potions.
        "alchemy:cuttings-horsetail-*", "alchemy:cuttings-mugwort-*", "alchemy:cuttings-catmint-*",
    };

    static readonly string[] StrongCodes =
    {
        "livestockwelfare:herbalbolus",
        // Alchemy: healing and regeneration, as herb balls and as potions (liquid, given from a flask).
        "alchemy:herbball-healingeffect", "alchemy:herbball-regen",
        "alchemy:potionportion-healingeffect-*", "alchemy:potionportion-regen-*",
    };

    /// <summary>A sip of liquid medicine, in litres.</summary>
    public const float DoseLitres = 0.1f;
    const float SwallowSeconds = 1.5f;
    static readonly AssetLocation EatSound = new("game", "sounds/creature/animal-eat-small");

    // Both sides fill this in AssetsFinalize (in singleplayer they share it, with their own objects).
    static readonly Dictionary<CollectibleObject, bool> remedies = new();

    /// <summary>
    /// Called from AssetsFinalize: finds the remedies, and returns the ones that are not food or liquid
    /// containers (herbs, the bolus), which need the hand feeding behavior added too.
    /// </summary>
    public static List<CollectibleObject> Register(ICoreAPI api)
    {
        var mild = MildCodes.Select(code => new AssetLocation(code)).ToArray();
        var strong = StrongCodes.Select(code => new AssetLocation(code)).ToArray();
        var found = new List<CollectibleObject>();
        int count = 0;
        foreach (var collectible in api.World.Collectibles)
        {
            if (collectible?.Code == null) continue;
            bool? isStrong = collectible.Attributes?[RemedyAttribute].AsString() switch
            {
                "strong" => true,
                "mild" => false,
                _ => strong.Any(code => WildcardUtil.Match(code, collectible.Code)) ? true
                    : mild.Any(code => WildcardUtil.Match(code, collectible.Code)) ? false
                    : null,
            };
            if (isStrong is not { } value) continue;
            remedies[collectible] = value;
            count++;
            found.Add(collectible);
        }
        api.Logger.Notification("[livestockwelfare] {0} items are medicine for sick animals", count);
        return found;
    }

    // The medicine itself: the held item, or the liquid in a held container.
    static ItemStack? Dose(ItemStack? stack)
    {
        if (stack?.Collectible is BlockLiquidContainerBase container)
        {
            var content = container.GetContent(stack);
            if (content == null) return null;
            var props = BlockLiquidContainerBase.GetContainableProps(content);
            float litres = props == null ? 0 : content.StackSize / props.ItemsPerLitre;
            return litres >= DoseLitres - 0.001f ? content : null;
        }
        return stack;
    }

    /// <summary>Whether this held stack is medicine, and if so whether it is a strong one.</summary>
    public static bool IsRemedy(ItemStack? stack, out bool strong)
    {
        strong = false;
        return Dose(stack) is { } dose && remedies.TryGetValue(dose.Collectible, out strong);
    }

    /// <summary>Animals that can be given medicine: those that fall sick.</summary>
    public static bool CanTreat(Entity entity) => entity.Alive && entity.HasBehavior<EntityBehaviorLivestockHygiene>();

    /// <summary>Medicine it would take from the hand now.</summary>
    public static bool WouldTake(Entity entity, ItemStack? stack) =>
        CanTreat(entity) && IsRemedy(stack, out bool strong) && entity.GetBehavior<EntityBehaviorLivestockHygiene>()!.MedicineRefusal(strong) == null;

    /// <summary>Medicine it turns down now: the reason (a lang key), or null.</summary>
    public static string? Refusal(Entity entity, ItemStack? stack) =>
        CanTreat(entity) && IsRemedy(stack, out bool strong) ? entity.GetBehavior<EntityBehaviorLivestockHygiene>()!.MedicineRefusal(strong) : null;

    /// <summary>Server: the animal takes one dose from the player's hand.</summary>
    public static void Give(Entity entity, ItemSlot slot, EntityAgent byEntity)
    {
        if (!CanTreat(entity) || !IsRemedy(slot.Itemstack, out bool strong)) return;
        var hygiene = entity.GetBehavior<EntityBehaviorLivestockHygiene>()!;
        if (hygiene.MedicineRefusal(strong) != null || !hygiene.Treat(strong)) return;

        var stack = slot.Itemstack!;
        // A potion is swallowed, not carried in the mouth.
        if (stack.Collectible is not BlockLiquidContainerBase) entity.GetBehavior<EntityBehaviorLivestockMouth>()?.Hold(stack, SwallowSeconds);
        hygiene.HoldStill(SwallowSeconds, "eat");
        entity.World.PlaySoundAt(EatSound, entity, null, randomizePitch: true, range: 12);
        if ((byEntity as EntityPlayer)?.Player?.WorldData.CurrentGameMode == EnumGameMode.Creative) return;

        if (stack.Collectible is BlockLiquidContainerBase container)
        {
            var props = BlockLiquidContainerBase.GetContainableProps(container.GetContent(stack));
            container.TryTakeContent(stack, (int)System.Math.Ceiling(DoseLitres * (props?.ItemsPerLitre ?? 100)));
        }
        else slot.TakeOut(1);
        slot.MarkDirty();
        entity.World.Logger.Debug("[livestockwelfare] {0} #{1} given {2} medicine by {3}", entity.Code.Path, entity.EntityId,
            strong ? "strong" : "mild", ((byEntity as EntityPlayer)?.Player as IServerPlayer)?.PlayerName);
    }
}
