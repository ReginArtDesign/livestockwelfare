using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace livestockwelfare;

public class livestockwelfareModSystem : ModSystem
{
    /// <summary>Only set on the server; the client reads everything it needs from WatchedAttributes.</summary>
    public static LivestockWelfareConfig? Config { get; private set; }

    public override void Start(ICoreAPI api)
    {
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockAge.Code, typeof(EntityBehaviorLivestockAge));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockHygiene.Code, typeof(EntityBehaviorLivestockHygiene));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockShelter.Code, typeof(EntityBehaviorLivestockShelter));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockThirst.Code, typeof(EntityBehaviorLivestockThirst));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockNursing.Code, typeof(EntityBehaviorLivestockNursing));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockMouth.Code, typeof(EntityBehaviorLivestockMouth));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockDog.Code, typeof(EntityBehaviorLivestockDog));
        api.RegisterEntityBehaviorClass(EntityBehaviorLivestockRiding.Code, typeof(EntityBehaviorLivestockRiding));
        // Both sides need it (the rider's client picks the gait); once per process in singleplayer.
        ridingPatches ??= EntityBehaviorLivestockRiding.Patch(Mod.Info.ModID + ".riding");
        api.RegisterCollectibleBehaviorClass(CollectibleBehaviorGroom.Code, typeof(CollectibleBehaviorGroom));
        api.RegisterCollectibleBehaviorClass(CollectibleBehaviorHandFeed.Code, typeof(CollectibleBehaviorHandFeed));
        api.RegisterBlockBehaviorClass(BlockBehaviorMuckNeedsGround.Code, typeof(BlockBehaviorMuckNeedsGround));
        api.RegisterItemClass(ItemChickenCoop.ClassName, typeof(ItemChickenCoop));
        api.RegisterBlockEntityClass(BlockEntityDogBowl.ClassName, typeof(BlockEntityDogBowl));
        api.RegisterBlockEntityClass(BlockEntityHayBale.ClassName, typeof(BlockEntityHayBale));
        api.RegisterBlockEntityBehaviorClass(BlockEntityBehaviorGroundFood.Code, typeof(BlockEntityBehaviorGroundFood));
        api.RegisterBlockClass(BlockScatteredGrain.ClassName, typeof(BlockScatteredGrain));
        api.RegisterBlockEntityClass(BlockEntityScatteredGrain.ClassName, typeof(BlockEntityScatteredGrain));
        // Added to livestock in code (see the thirst and shelter behaviors), not through JSON.
        AiTaskRegistry.Register<AiTaskLivestockSeekWater>(AiTaskLivestockSeekWater.Code);
        AiTaskRegistry.Register<AiTaskLivestockSeekShelter>(AiTaskLivestockSeekShelter.Code);
        AiTaskRegistry.Register<AiTaskLivestockDustBath>(AiTaskLivestockDustBath.Code);
        AiTaskRegistry.Register<AiTaskLivestockFollowFood>(AiTaskLivestockFollowFood.Code);
        AiTaskRegistry.Register<AiTaskLivestockStayNearHome>(AiTaskLivestockStayNearHome.Code);
        AiTaskRegistry.Register<AiTaskLivestockFollowMother>(AiTaskLivestockFollowMother.Code);
        AiTaskRegistry.Register<AiTaskLivestockStayWithMother>(AiTaskLivestockStayWithMother.Code);
        AiTaskRegistry.Register<AiTaskLivestockDogGuard>(AiTaskLivestockDogGuard.Code);
        AiTaskRegistry.Register<AiTaskLivestockDogRest>(AiTaskLivestockDogRest.Code);
        AiTaskRegistry.Register<AiTaskLivestockDogPotty>(AiTaskLivestockDogPotty.Code);
        AiTaskRegistry.Register<AiTaskLivestockBedding>(AiTaskLivestockBedding.Code);
    }

    // Hand feeding works with any food or liquid container (milk is checked on use), so it is added in
    // code rather than patched into each item. Runs on both sides, so they agree on the behaviors.
    public override void AssetsFinalize(ICoreAPI api)
    {
        foreach (var collectible in api.World.Collectibles)
        {
            // Raw meat and fish have no nutrition of their own (people can't eat them), only food
            // tags; animals that eat meat can still be fed them by hand.
            bool food = collectible?.NutritionProps != null || collectible?.Attributes?["foodTags"].Exists == true;
            if (collectible?.Code == null || (!food && collectible is not BlockLiquidContainerBase)) continue;
            // Plain dry grass grooms with the same sneak + hold right click: the dry grass bundle feeds.
            if (collectible.Code.Domain == "game" && collectible.Code.Path == "drygrass") continue;
            collectible.CollectibleBehaviors = collectible.CollectibleBehaviors.Append(new CollectibleBehaviorHandFeed(collectible));
        }
        // Medicine for sick animals that isn't food (herbs, the herbal bolus) is given by hand too.
        foreach (var remedy in LivestockMedicine.Register(api))
        {
            if (remedy.CollectibleBehaviors.Any(b => b is CollectibleBehaviorHandFeed)) continue;
            remedy.CollectibleBehaviors = remedy.CollectibleBehaviors.Append(new CollectibleBehaviorHandFeed(remedy));
        }
        RestoreVegetablesOnGround(api);
        if (api is ICoreServerAPI sapi)
        {
            MoveHygieneBeforeHealth(api);
            api.Logger.Notification("[livestockwelfare] Pecking animation added to {0} chicken eating tasks", BlockEntityScatteredGrain.AddPeckAnimation(api));
            LivestockBreeding.Apply(api, LoadConfig(sapi).Breeding);
        }
    }

    // Hygiene must run before vanilla "health" so it can cancel shovel damage. The patches append it
    // at the end, because inserting it at the front would shift the behavior indices that other mods'
    // patches use ("/server/behaviors/10/aitasks/..."), so it is moved here, once all patches are in.
    static void MoveHygieneBeforeHealth(ICoreAPI api)
    {
        foreach (var type in api.World.EntityTypes)
        {
            if (type?.Server?.BehaviorsAsJsonObj is not { } behaviors) continue;
            int hygiene = Array.FindIndex(behaviors, b => b["code"].AsString() == EntityBehaviorLivestockHygiene.Code);
            int health = Array.FindIndex(behaviors, b => b["code"].AsString() == "health");
            if (hygiene < 0 || health < 0 || hygiene < health) continue;

            var moved = behaviors[hygiene];
            Array.Copy(behaviors, health, behaviors, health + 1, hygiene - health);
            behaviors[health] = moved;
        }
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        LoadConfig(api);
        api.Event.OnEntitySpawn += CarryOverFromBaby;
        DogHunting.Start(api);
        beddingPatches = LivestockBedding.Patch(Mod.Info.ModID + ".bedding");
        if (api.ModLoader.IsModEnabled(FeedOrFallowCompat.ModId)) feedOrFallowPatches = FeedOrFallowCompat.Patch(Mod.Info.ModID + ".feedorfallow");
    }

    // Vegetables set down on the ground feed the animals (BlockEntityBehaviorGroundFood). Pet AI (and
    // Feverstone Wilds with it) patches vanilla vegetables with "add" on /behaviors, which replaces the
    // list on the server and drops vanilla's GroundStorable, so they could not be set down any more.
    // Put it back. Vanilla sets four down side by side (Quadrants); a feeding pile holds twelve, scattered
    // like seeds (Messy12), for fruit and grain too. Done in code on both sides, so client and server agree.
    static void RestoreVegetablesOnGround(ICoreAPI api)
    {
        const string Properties = "{ layout: 'Messy12', collisionBox: { x1: 0, y1: 0, z1: 0, x2: 1, y2: 0.125, z2: 1 } }";
        int restored = 0, piled = 0;
        foreach (var item in api.World.Items)
        {
            if (item?.Code is not { Domain: "game" } code
                || !(code.Path.StartsWith("vegetable-") || code.Path.StartsWith("fruit-") || code.Path.StartsWith("grain-"))) continue;
            if (item.CollectibleBehaviors.OfType<CollectibleBehaviorGroundStorable>().FirstOrDefault() is { } existing)
            {
                if (existing.StorageProps?.Layout != EnumGroundStorageLayout.Quadrants) continue;
                existing.StorageProps.Layout = EnumGroundStorageLayout.Messy12;
                piled++;
                continue;
            }
            if (!code.Path.StartsWith("vegetable-")) continue;
            var groundStorable = new CollectibleBehaviorGroundStorable(item);
            groundStorable.Initialize(new JsonObject(JToken.Parse(Properties)));
            item.CollectibleBehaviors = item.CollectibleBehaviors.Append(groundStorable);
            restored++;
        }
        api.Logger.Notification("[livestockwelfare] Vegetables, fruit and grain pile up to twelve on the ground ({0}); set down again where another mod's patch had lost it ({1})", piled, restored);
    }

    // Needed by AssetsFinalize (breeding settings) and StartServerSide; loaded by whichever runs first.
    LivestockWelfareConfig LoadConfig(ICoreServerAPI api)
    {
        if (Config != null) return Config;
        LivestockWelfareConfig config;
        try
        {
            config = api.LoadModConfig<LivestockWelfareConfig>(LivestockWelfareConfig.FileName) ?? new LivestockWelfareConfig();
            config.Sanitize();
            // Writes the file on first launch, and adds settings introduced by newer versions.
            api.StoreModConfig(config, LivestockWelfareConfig.FileName);
        }
        catch (Exception e)
        {
            // Keep the broken file as it is, so the player's edits are not lost.
            Mod.Logger.Error("Could not read {0}, using defaults: {1}", LivestockWelfareConfig.FileName, e.Message);
            config = new LivestockWelfareConfig();
        }

        Config = config;
        return config;
    }

    // Kept when a baby grows up: its age, sickness and how stressed it is by the weather.
    static readonly string[] GrownUpKeepsAttrs = { "lwBirthTotalDays", "lwSick", "lwImmuneUntilDays", "lwWeatherStress" };

    // Vanilla EntityBehaviorGrow turns a baby into an adult by killing the baby (reason "expire") and
    // spawning a new adult entity at the same spot, marked with "wasFedToAdulthood". The baby is still
    // in the world at that moment, so the adult picks up what is worth keeping from it.
    static void CarryOverFromBaby(Entity adult)
    {
        if (!adult.Attributes.HasAttribute("wasFedToAdulthood") || !adult.HasBehavior<EntityBehaviorLivestockAge>()) return;

        var baby = adult.World.GetNearestEntity(adult.Pos.XYZ, 0.5f, 0.5f, e =>
            e != adult && !e.Alive && e.DespawnReason?.Reason == EnumDespawnReason.Expire
            && e.GetBehavior<EntityBehaviorLivestockAge>() is { IsBaby: true });
        if (baby == null) return;

        foreach (string attr in GrownUpKeepsAttrs)
        {
            if (baby.WatchedAttributes.HasAttribute(attr)) adult.WatchedAttributes[attr] = baby.WatchedAttributes[attr].Clone();
        }
        LivestockUtil.SetRegenBlocked(adult, "sick", adult.WatchedAttributes.GetBool("lwSick"));
        adult.World.Logger.Debug("[livestockwelfare] {0} #{1} grew up from #{2}, sick: {3}", adult.Code, adult.EntityId, baby.EntityId, adult.WatchedAttributes.GetBool("lwSick"));
    }

    HarmonyLib.Harmony? beddingPatches;
    HarmonyLib.Harmony? feedOrFallowPatches;
    static HarmonyLib.Harmony? ridingPatches;

    public override void Dispose()
    {
        beddingPatches?.UnpatchAll(beddingPatches.Id);
        feedOrFallowPatches?.UnpatchAll(feedOrFallowPatches.Id);
        ridingPatches?.UnpatchAll(ridingPatches.Id);
        ridingPatches = null;
        Config = null;
        DogHunting.Clear();
        // The client texture atlas is rebuilt for every world, so cached positions become invalid.
        DirtTextures.Clear();
    }
}
