using System;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// Development aid, like SelfTest (LW_SELFTEST=1): herbal medicine. Checks which items are medicine
/// and can be given by hand, the bolus recipe, and on kept sheep that a mild illness is cured by a
/// herb, that it turns serious after a few days or when the animal is weak, that a herb then only
/// eases it and a bolus (or an Alchemy healing potion) cures it, and that a wild sheep stays mildly
/// ill. Logs "[lwselftest] medicine" lines.
/// </summary>
public class SelfTestMedicine : ModSystem
{
    ICoreServerAPI sapi = null!;
    int failures;

    public override bool ShouldLoad(EnumAppSide forSide) =>
        forSide == EnumAppSide.Server && Environment.GetEnvironmentVariable("LW_SELFTEST") == "1";

    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi = api;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
        {
            var spawn = api.World.DefaultSpawnPosition.AsBlockPos;
            api.WorldManager.LoadChunkColumnPriority(spawn.X / GlobalConstants.ChunkSize, spawn.Z / GlobalConstants.ChunkSize,
                new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => api.Event.EnqueueMainThreadTask(() => Check(spawn), "lwselftestmedicine") });
        });
    }

    void Expect(string what, bool ok, object? detail = null)
    {
        if (!ok) failures++;
        sapi.Logger.Notification("[lwselftest] medicine {0}: {1}{2}", what, ok ? "OK" : "FAILED", detail == null ? "" : " (" + detail + ")");
    }

    CollectibleObject? Collectible(string code) =>
        (CollectibleObject?)sapi.World.GetItem(new AssetLocation(code)) ?? sapi.World.GetBlock(new AssetLocation(code));

    void CheckRemedy(string code, bool? strong)
    {
        var collectible = Collectible(code);
        if (collectible == null)
        {
            sapi.Logger.Notification("[lwselftest] medicine item {0}: not installed", code);
            return;
        }
        bool isRemedy = LivestockMedicine.IsRemedy(new ItemStack(collectible), out bool isStrong);
        bool byHand = collectible.CollectibleBehaviors.Any(b => b is CollectibleBehaviorHandFeed);
        bool ok = strong == null ? !isRemedy : isRemedy && isStrong == strong && byHand;
        Expect("item " + code, ok, $"remedy {isRemedy}, strong {isStrong}, by hand {byHand}");
    }

    Entity Spawn(string code, BlockPos pos, bool kept)
    {
        var entity = sapi.World.ClassRegistry.CreateEntity(sapi.World.GetEntityType(new AssetLocation(code)));
        entity.Pos.SetPos(pos.X + 0.5, pos.Y, pos.Z + 0.5);
        if (kept) entity.WatchedAttributes.SetInt("generation", 1);
        sapi.World.SpawnEntity(entity);
        return entity;
    }

    // Runs the hygiene update as if a few hours had passed (it updates at most once per in-game hour).
    static void Update(Entity entity, double sickForDays = -1)
    {
        var attrs = entity.WatchedAttributes;
        if (sickForDays >= 0) attrs.SetDouble("lwSickSinceDays", entity.World.Calendar.TotalDays - sickForDays);
        attrs.SetDouble("lwHygieneLastHours", entity.World.Calendar.TotalHours - 2);
        attrs.SetFloat("lwFilth", 0);
        entity.GetBehavior<EntityBehaviorLivestockHygiene>()!.OnGameTick(10);
    }

    static float Health(Entity entity) => entity.GetBehavior<EntityBehaviorHealth>()?.Health ?? -1;

    void Check(BlockPos spawn)
    {
        // Nothing must recover them by chance during the test; put back afterwards, for the other tests
        // (all of this runs at once, on the main thread).
        var config = livestockwelfareModSystem.Config;
        double? recovery = config?.Hygiene.RecoveryChancePerDay, seriousRecovery = config?.Medicine.SeriousRecoveryChancePerDay;
        try
        {
            if (config != null)
            {
                config.Hygiene.RecoveryChancePerDay = 0;
                config.Medicine.SeriousRecoveryChancePerDay = 0;
            }
            Run(spawn);
        }
        catch (Exception e)
        {
            failures++;
            sapi.Logger.Error("[lwselftest] medicine: FAILED with {0}", e);
        }
        finally
        {
            if (config != null)
            {
                config.Hygiene.RecoveryChancePerDay = recovery!.Value;
                config.Medicine.SeriousRecoveryChancePerDay = seriousRecovery!.Value;
            }
        }
        sapi.Logger.Notification("[lwselftest] medicine done: {0}", failures == 0 ? "ALL OK" : failures + " FAILED");
    }

    void Run(BlockPos spawn)
    {
        var medicine = livestockwelfareModSystem.Config?.Medicine;
        var hygieneSettings = livestockwelfareModSystem.Config?.Hygiene;
        Expect("config", medicine is { Enabled: true } && hygieneSettings is { Enabled: true },
            $"serious after {medicine?.SeriousAfterDays} days or below {medicine?.SeriousBelowHealthFraction:0.00} health, relief {medicine?.MildRemedyReliefHours} h");

        CheckRemedy("livestockwelfare:herbalbolus", true);
        CheckRemedy("game:flower-horsetail-free", false);
        CheckRemedy("game:flower-mugwort-free", false);
        CheckRemedy("game:spice-licorice-raw", false);
        CheckRemedy("game:spice-licorice-dried", false);
        CheckRemedy("game:flower-lilyofthevalley-free", null);
        CheckRemedy("game:honeycomb", null);
        CheckRemedy("alchemy:cuttings-horsetail-dried", false);
        CheckRemedy("alchemy:herbball-healingeffect", true);
        CheckRemedy("alchemy:herbball-poison", null);

        var recipe = sapi.World.GridRecipes.FirstOrDefault(r => r.Output?.Code?.Path == "herbalbolus");
        Expect("bolus recipe", recipe?.Output?.Quantity == 4 && recipe.ResolvedIngredients?.Count(i => i != null) == 3,
            recipe == null ? "missing" : string.Join(", ", recipe.ResolvedIngredients!.Where(i => i != null).Select(i => i!.Quantity + "x " + i.Code)));

        var ground = spawn.Copy();
        ground.Y = sapi.World.BlockAccessor.GetTerrainMapheightAt(ground) + 1;
        const string Sheep = "game:sheep-bighorn-adult-female";
        var bolus = new DummySlot(new ItemStack(Collectible("livestockwelfare:herbalbolus"), 3));
        var herb = new DummySlot(new ItemStack(Collectible("game:flower-horsetail-free"), 3));

        // A healthy sheep turns medicine down.
        var healthy = Spawn(Sheep, ground.AddCopy(3, 0, 0), kept: true);
        Expect("healthy refuses", LivestockMedicine.Refusal(healthy, herb.Itemstack) == "livestockwelfare:medicine-notsick");

        // Mild: a herb cures it.
        var mild = Spawn(Sheep, ground.AddCopy(-3, 0, 0), kept: true);
        var mildHygiene = mild.GetBehavior<EntityBehaviorLivestockHygiene>()!;
        mildHygiene.Infect();
        Update(mild, sickForDays: 0.5);
        Expect("mild stays mild", mildHygiene.IsSick && !mildHygiene.IsSeriouslySick, mildHygiene.StatusText("en"));
        Expect("mild takes a herb", LivestockMedicine.WouldTake(mild, herb.Itemstack));
        LivestockMedicine.Give(mild, herb, null!);
        Expect("herb cures mild", !mildHygiene.IsSick && herb.Itemstack?.StackSize == 2, $"herbs left {herb.Itemstack?.StackSize}");

        // Serious after some days: a herb eases it, a bolus cures it.
        var serious = Spawn(Sheep, ground.AddCopy(0, 0, 3), kept: true);
        var seriousHygiene = serious.GetBehavior<EntityBehaviorLivestockHygiene>()!;
        seriousHygiene.Infect();
        Update(serious, sickForDays: (medicine?.SeriousAfterDays ?? 3) + 0.5);
        Expect("turns serious after days", seriousHygiene.IsSeriouslySick, seriousHygiene.StatusText("en"));
        LivestockMedicine.Give(serious, herb, null!);
        float before = Health(serious);
        Update(serious);
        Expect("herb only eases serious", seriousHygiene.IsSeriouslySick && seriousHygiene.IsRelieved && Health(serious) == before,
            $"health {before} -> {Health(serious)}, {seriousHygiene.StatusText("en")}");
        Expect("second herb refused", LivestockMedicine.Refusal(serious, herb.Itemstack) == "livestockwelfare:medicine-relieved");
        Expect("bolus still taken", LivestockMedicine.WouldTake(serious, bolus.Itemstack));
        LivestockMedicine.Give(serious, bolus, null!);
        Expect("bolus cures serious", !seriousHygiene.IsSick && !seriousHygiene.IsSeriouslySick && bolus.Itemstack?.StackSize == 2, $"boluses left {bolus.Itemstack?.StackSize}");

        // Serious when weak, and it loses health without relief.
        var weak = Spawn(Sheep, ground.AddCopy(0, 0, -3), kept: true);
        var weakHygiene = weak.GetBehavior<EntityBehaviorLivestockHygiene>()!;
        var health = weak.GetBehavior<EntityBehaviorHealth>()!;
        health.Health = health.MaxHealth * 0.5f;
        weakHygiene.Infect();
        before = Health(weak);
        Update(weak, sickForDays: 0.1);
        Expect("turns serious when weak", weakHygiene.IsSeriouslySick && Health(weak) < before, $"health {before} -> {Health(weak)}");

        // Wild: stays mild.
        var wild = Spawn(Sheep, ground.AddCopy(3, 0, 3), kept: false);
        var wildHygiene = wild.GetBehavior<EntityBehaviorLivestockHygiene>()!;
        wildHygiene.Infect();
        Update(wild, sickForDays: 10);
        Expect("wild stays mild", wildHygiene.IsSick && !wildHygiene.IsSeriouslySick, wildHygiene.StatusText("en"));

        CheckPotion(weak, weakHygiene);

        foreach (var e in new[] { healthy, mild, serious, weak, wild }) e.Die(EnumDespawnReason.Removed);
    }

    // Alchemy: a healing potion in a flask cures a serious illness, a sip at a time.
    void CheckPotion(Entity sick, EntityBehaviorLivestockHygiene hygiene)
    {
        var flask = sapi.World.GetBlock(new AssetLocation("alchemy:potionflask-normal-quartz"));
        var potion = sapi.World.GetItem(new AssetLocation("alchemy:potionportion-healingeffect-medium"));
        if (flask == null || potion == null)
        {
            sapi.Logger.Notification("[lwselftest] medicine potion: Alchemy not installed");
            return;
        }
        if (flask is not BlockLiquidContainerBase container)
        {
            Expect("potion flask is a liquid container", false, flask.GetType().Name);
            return;
        }
        var stack = new ItemStack(flask);
        var props = BlockLiquidContainerBase.GetContainableProps(new ItemStack(potion));
        int items = (int)((props?.ItemsPerLitre ?? 100) * 0.25f);
        container.SetContent(stack, new ItemStack(potion, items));
        var slot = new DummySlot(stack);
        Expect("potion is medicine", LivestockMedicine.IsRemedy(stack, out bool strong) && strong
            && flask.CollectibleBehaviors.Any(b => b is CollectibleBehaviorHandFeed));
        LivestockMedicine.Give(sick, slot, null!);
        int left = container.GetContent(slot.Itemstack)?.StackSize ?? 0;
        Expect("potion cures serious", !hygiene.IsSick && left < items && left > 0, $"potion {items} -> {left} items");
    }
}
