using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// Added to vanilla ground storage (patches/groundfood.json): vegetables, fruit, grain and other food
/// set down on the ground (sneak + right click) is a trough for the animals that eat it. Pigs walk to a
/// pile of carrots, horses to a pile of apples, hens to grain; each portion is one item taken off the pile, and the
/// pile is gone with the last one. Only the food in it counts, so a pile of bricks is left alone. A wild
/// animal being tamed comes to its food set down near a crouching player (LivestockTaming).
/// </summary>
public class BlockEntityBehaviorGroundFood : BlockEntityBehavior, IAnimalFoodSource
{
    public const string Code = "livestockwelfare.groundfood";

    public BlockEntityBehaviorGroundFood(BlockEntity blockentity) : base(blockentity) { }

    public Vec3d Position => Blockentity.Pos.ToVec3d().Add(0.5, 0.25, 0.5);

    public string Type => "food";

    InventoryBase? Inventory => (Blockentity as BlockEntityGroundStorage)?.Inventory;

    public override void Initialize(ICoreAPI api, JsonObject properties)
    {
        base.Initialize(api, properties);
        if (api.Side == EnumAppSide.Server) api.ModLoader.GetModSystem<POIRegistry>().AddPOI(this);
    }

    // Food only: grass eaters' hay blocks stored in a pile would be a "grass" match too, but those are
    // building material there; the hay bale is the hay meant for the pen.
    static bool IsFood(ItemStack stack) => stack.Collectible.NutritionProps != null || stack.Collectible.Attributes?["nutritionPropsWhenInMeal"].Exists == true;

    ItemSlot? FoodFor(Entity entity, CreatureDiet? diet) =>
        diet == null ? null : Inventory?.FirstOrDefault(slot => slot.Itemstack is { } stack && IsFood(stack) && diet.Matches(stack)
            && (!IsGrain(stack) || GrainEater(entity)));

    // Grain on the ground is for chickens and other birds (ScatteredGrainSettings.AnimalCodes): pigs
    // would eat a hen's feed.
    static bool IsGrain(ItemStack stack) => stack.Collectible.Code is { Domain: "game" } code && code.Path.StartsWith("grain-");

    static bool GrainEater(Entity entity) =>
        livestockwelfareModSystem.Config?.ScatteredGrain.AnimalCodes.Any(code => WildcardUtil.Match(new AssetLocation(code), entity.Code)) == true;

    public bool IsSuitableFor(Entity entity, CreatureDiet diet) => FoodFor(entity, diet) != null;

    public float ConsumeOnePortion(Entity entity)
    {
        if (FoodFor(entity, LivestockTreats.Diet(entity)) is not { } slot) return 0;
        TakeOne(slot);
        return 1;
    }

    /// <summary>
    /// Taming (LivestockTaming): the food a wild one of this kind comes to eat here, set down for it by
    /// a player (its tame food, LureFood.TameFoodCodes; a dry grass bundle counts, though it isn't trough food).
    /// </summary>
    public ItemSlot? TameFoodFor(Entity entity) =>
        Inventory?.FirstOrDefault(slot => slot.Itemstack is { } stack && LivestockTaming.Tempts(entity, stack));

    /// <summary>Takes one item off the pile and returns it; the pile is gone with the last one.</summary>
    public ItemStack? TakeOne(ItemSlot slot)
    {
        var taken = slot.TakeOut(1);
        slot.MarkDirty();
        if (Inventory!.Empty)
        {
            // The same as taking the last item off by hand.
            Api.World.BlockAccessor.SetBlock(0, Blockentity.Pos);
        }
        else
        {
            Blockentity.MarkDirty(true);
        }
        Api.World.BlockAccessor.MarkBlockDirty(Blockentity.Pos);
        return taken;
    }

    public override void OnBlockRemoved()
    {
        base.OnBlockRemoved();
        if (Api?.Side == EnumAppSide.Server) Api.ModLoader.GetModSystem<POIRegistry>().RemovePOI(this);
    }

    public override void OnBlockUnloaded()
    {
        base.OnBlockUnloaded();
        if (Api?.Side == EnumAppSide.Server) Api.ModLoader.GetModSystem<POIRegistry>().RemovePOI(this);
    }
}
