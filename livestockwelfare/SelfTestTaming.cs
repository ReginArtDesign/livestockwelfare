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
/// Development aid, like SelfTest (LW_SELFTEST=1): taming with food set down on the ground. A wild
/// sheep eats a dry grass bundle off a pile once a day, which counts towards taming; a carrot pile
/// doesn't tempt it. Wild horses set down from the creative inventory stay wild (not kept, can't be
/// broken in yet), and Equus Ferus wild horses can be tamed. Logs "[lwselftest] taming" lines.
/// </summary>
public class SelfTestTaming : ModSystem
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
                new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => api.Event.EnqueueMainThreadTask(() => Check(spawn), "lwselftesttaming") });
        });
    }

    void Expect(string what, bool ok, object? detail = null)
    {
        if (!ok) failures++;
        sapi.Logger.Notification("[lwselftest] taming {0}: {1}{2}", what, ok ? "OK" : "FAILED", detail == null ? "" : " (" + detail + ")");
    }

    Entity? Spawn(string code, Vec3d pos, bool placed = false)
    {
        var type = sapi.World.GetEntityType(new AssetLocation(code));
        if (type == null) return null;
        var entity = sapi.World.ClassRegistry.CreateEntity(type);
        entity.Pos.SetPos(pos);
        // As set down from the creative inventory (vanilla ItemCreature).
        if (placed) entity.Attributes.SetString("origin", "playerplaced");
        sapi.World.SpawnEntity(entity);
        return entity;
    }

    void Check(BlockPos spawn)
    {
        try
        {
            Run(spawn);
        }
        catch (Exception e)
        {
            failures++;
            sapi.Logger.Error("[lwselftest] taming: FAILED with {0}", e);
        }
        sapi.Logger.Notification("[lwselftest] taming done: {0}", failures == 0 ? "ALL OK" : failures + " FAILED");
    }

    void Run(BlockPos spawn)
    {
        var bundle = sapi.World.GetItem(new AssetLocation("livestockwelfare:drygrassbundle"));
        bool storable = bundle?.CollectibleBehaviors.OfType<CollectibleBehaviorGroundStorable>().Any() == true;
        Expect("dry grass bundle can be set down", storable);

        // A pile high in the air, out of the way of the other tests.
        var accessor = sapi.World.BlockAccessor;
        var pos = spawn.AddCopy(24, 44, -24);
        var stone = sapi.World.GetBlock(new AssetLocation("game:rock-granite"));
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        {
            accessor.SetBlock(stone.BlockId, pos.AddCopy(x, -1, z));
            accessor.SetBlock(0, pos.AddCopy(x, 0, z));
        }
        var block = sapi.World.GetBlock(new AssetLocation("game:groundstorage"));
        accessor.SetBlock(block.Id, pos);
        if (accessor.GetBlockEntity(pos) == null) accessor.SpawnBlockEntity(block.EntityClass, pos);
        var storage = accessor.GetBlockEntity(pos) as BlockEntityGroundStorage;
        var pile = storage?.GetBehavior<BlockEntityBehaviorGroundFood>();
        if (storage == null || pile == null || bundle == null)
        {
            Expect("ground pile", false, $"storage {storage != null}, food behavior {pile != null}");
            return;
        }

        var sheep = Spawn("game:sheep-bighorn-adult-female", pos.ToVec3d().Add(2.5, 0, 0.5))!;
        storage.Inventory[0].Itemstack = new ItemStack(sapi.World.GetItem(new AssetLocation("game:vegetable-carrot")), 3);
        Expect("carrots don't tempt a wild sheep", pile.TameFoodFor(sheep) == null && !LivestockTaming.FeedFromGround(sheep, pile, null));
        storage.Inventory[0].Itemstack = new ItemStack(bundle, 3);
        bool tempted = pile.TameFoodFor(sheep) != null;
        bool first = LivestockTaming.FeedFromGround(sheep, pile, null);
        bool twice = LivestockTaming.FeedFromGround(sheep, pile, null);
        int left = storage.Inventory[0].StackSize;
        string? info = LivestockTaming.InfoText(sheep);
        Expect("wild sheep eats a bundle off the ground once a day", tempted && first && !twice && left == 2 && info != null,
            $"tempted {tempted}, first {first}, again {twice}, left {left}, info '{info}'");
        // The last one takes the pile away.
        LivestockTaming.ForgetFedDay(sheep);
        LivestockTaming.FeedFromGround(sheep, pile, null);
        LivestockTaming.ForgetFedDay(sheep);
        LivestockTaming.FeedFromGround(sheep, pile, null);
        bool gone = accessor.GetBlock(pos).Id == 0;
        int generation = sheep.WatchedAttributes.GetInt("generation");
        Expect("three days make it tamer, the pile is eaten up", gone && generation == 1, $"pile gone {gone}, generation {generation}");

        // Wild horses set down from the creative inventory stay wild.
        foreach (string code in new[] { "equusferus:wildhorse-adult-female-ferus", "feverstonewilds:horse-wild-male-donkey" })
        {
            var horse = Spawn(code, pos.ToVec3d().Add(-2.5, 0, 0.5), placed: true);
            if (horse == null)
            {
                sapi.Logger.Notification("[lwselftest] taming {0}: not installed", code);
                continue;
            }
            bool kept = LivestockUtil.IsKept(horse);
            bool tamable = LivestockTaming.IsTamable(horse);
            bool follows = horse.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.AllTasks.Any(t => t is AiTaskLivestockFollowFood) == true;
            var riding = horse.GetBehavior<EntityBehaviorLivestockRiding>();
            bool brokenIn = riding?.CanBeBrokenIn ?? false;
            Expect("placed " + code + " stays wild", !kept && tamable && follows && !brokenIn,
                $"kept {kept}, tamable {tamable}, follow task {follows}, riding {riding != null}, can be broken in {brokenIn}");
            horse.Die(EnumDespawnReason.Removed);
        }
        // A partly tamed Feverstone Wilds horse set down counts as kept: it can be broken in.
        if (Spawn("feverstonewilds:taminghorse-wild-female-arabian", pos.ToVec3d().Add(-2.5, 0, 2.5), placed: true) is { } taming)
        {
            bool canBreak = taming.GetBehavior<EntityBehaviorLivestockRiding>()?.CanBeBrokenIn == true;
            Expect("placed partly tamed horse can be broken in", canBreak && LivestockUtil.IsKept(taming),
                $"can be broken in {canBreak}, kept {LivestockUtil.IsKept(taming)}, tags {taming.Tags}, variant {string.Join(",", taming.Properties.Variant.Values)}");
            taming.Die(EnumDespawnReason.Removed);
        }

        sheep.Die(EnumDespawnReason.Removed);
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        {
            accessor.SetBlock(0, pos.AddCopy(x, -1, z));
            accessor.SetBlock(0, pos.AddCopy(x, 0, z));
        }
    }
}
