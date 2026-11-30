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
/// Development aid, like SelfTest (LW_SELFTEST=1): an orphan and its mother's body. A wild ewe dies,
/// her lamb becomes an orphan at once and stays by her corpse without running from people; it finds
/// her Butchering body thrown on the ground and set down in ground storage, not another sheep's; fed
/// by hand it stops grieving and is raised as the player's own. Logs "[lwselftest] orphan" lines.
/// </summary>
public class SelfTestOrphanFollow : ModSystem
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
                new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => api.Event.EnqueueMainThreadTask(() => Check(spawn), "lwselftestorphan") });
        });
    }

    void Expect(string what, bool ok, object? detail = null)
    {
        if (!ok) failures++;
        sapi.Logger.Notification("[lwselftest] orphan {0}: {1}{2}", what, ok ? "OK" : "FAILED", detail == null ? "" : " (" + detail + ")");
    }

    Entity Spawn(string code, Vec3d pos)
    {
        var entity = sapi.World.ClassRegistry.CreateEntity(sapi.World.GetEntityType(new AssetLocation(code)));
        entity.Pos.SetPos(pos);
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
            sapi.Logger.Error("[lwselftest] orphan: FAILED with {0}", e);
        }
        sapi.Logger.Notification("[lwselftest] orphan done: {0}", failures == 0 ? "ALL OK" : failures + " FAILED");
    }

    void Run(BlockPos spawn)
    {
        // A stone floor high in the air, out of the way of the other tests.
        var accessor = sapi.World.BlockAccessor;
        var pos = spawn.AddCopy(-24, 44, 24);
        var stone = sapi.World.GetBlock(new AssetLocation("game:rock-granite"));
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 8; z++)
        {
            accessor.SetBlock(stone.BlockId, pos.AddCopy(x, -1, z));
            accessor.SetBlock(0, pos.AddCopy(x, 0, z));
        }

        var ewe = Spawn("game:sheep-bighorn-adult-female", pos.ToVec3d().Add(0.5, 0, 0.5));
        var lamb = Spawn("game:sheep-bighorn-baby-female", pos.ToVec3d().Add(1.5, 0, 0.5));
        lamb.WatchedAttributes.SetLong("lwMotherId", ewe.EntityId);
        var task = lamb.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.AllTasks.OfType<AiTaskLivestockFollowMother>().FirstOrDefault();
        Expect("lamb has the follow-mother task", task != null);
        if (task == null) return;
        Expect("lamb knows its living mother", EntityBehaviorLivestockNursing.IsBabyOf(lamb, ewe.EntityId) && EntityBehaviorLivestockNursing.GrievedMotherId(lamb) == 0);

        ewe.Die(EnumDespawnReason.Death, new DamageSource { Source = EnumDamageSource.Unknown, Type = EnumDamageType.PiercingAttack });
        long grieved = EntityBehaviorLivestockNursing.GrievedMotherId(lamb);
        Expect("mother's death makes it an orphan at once", lamb.WatchedAttributes.GetBool(EntityBehaviorLivestockNursing.OrphanAttr) && grieved == ewe.EntityId,
            $"orphan {lamb.WatchedAttributes.GetBool(EntityBehaviorLivestockNursing.OrphanAttr)}, grieves for #{grieved}");

        task.Update();
        Expect("stays by her corpse, not running from people", task.State == AiTaskLivestockFollowMother.Grief.ByBody
            && task.Target is { } byCorpse && byCorpse.SquareDistanceTo(ewe.Pos.XYZ) < 0.01 && task.KeepsFromFleeing,
            $"state {task.State}, target {task.Target}, calm {task.KeepsFromFleeing}, info '{lamb.GetBehavior<EntityBehaviorLivestockNursing>()?.StatusText("en")}'");

        // Picked up (Butchering): the corpse goes, her body is thrown on the ground a few blocks off;
        // another ewe's body nearer by doesn't fool the lamb.
        var bodyItem = sapi.World.GetItem(new AssetLocation("butchering:deadsheep-female-bighorn-1-dead"));
        if (bodyItem == null)
        {
            Expect("Butchering body item", false, "butchering:deadsheep-female-bighorn-1-dead missing, is Butchering installed?");
            return;
        }
        sapi.World.DespawnEntity(ewe, new EntityDespawnData { Reason = EnumDespawnReason.PickedUp });
        var other = new ItemStack(bodyItem);
        OrphanFollowsMother.Mark(other, ewe.EntityId + 1000);
        var body = new ItemStack(bodyItem);
        OrphanFollowsMother.Mark(body, ewe.EntityId);
        var otherDropped = sapi.World.SpawnItemEntity(other, pos.ToVec3d().Add(-2.5, 0.1, 0.5));
        var dropped = sapi.World.SpawnItemEntity(body, pos.ToVec3d().Add(6.5, 0.1, 0.5));
        task.Update();
        Expect("finds her body thrown on the ground", task.State == AiTaskLivestockFollowMother.Grief.ByBody
            && task.Target is { } byDropped && byDropped.SquareDistanceTo(dropped.Pos.XYZ) < 0.01, $"state {task.State}, target {task.Target}, body at {dropped.Pos.XYZ}");

        // Set down on the ground (ground storage) instead.
        dropped.Die(EnumDespawnReason.Removed);
        otherDropped.Die(EnumDespawnReason.Removed);
        var storagePos = pos.AddCopy(-5, 0, 3);
        var groundStorage = sapi.World.GetBlock(new AssetLocation("game:groundstorage"));
        accessor.SetBlock(groundStorage.Id, storagePos);
        if (accessor.GetBlockEntity(storagePos) == null) accessor.SpawnBlockEntity(groundStorage.EntityClass, storagePos);
        if (accessor.GetBlockEntity(storagePos) is BlockEntityGroundStorage storage)
        {
            storage.Inventory[0].Itemstack = body.Clone();
            storage.Inventory[0].MarkDirty();
            task.Update();
            Expect("finds her body set down in ground storage", task.Target is { } byStored && byStored.SquareDistanceTo(storagePos.ToVec3d().Add(0.5, 0, 0.5)) < 0.01,
                $"target {task.Target}");
        }
        else
        {
            Expect("ground storage", false);
        }

        // Fed by hand: it is raised as the player's own and stops grieving.
        var nursing = lamb.GetBehavior<EntityBehaviorLivestockNursing>()!;
        lamb.WatchedAttributes.SetFloat("lwNourished", 0.5f);
        var grain = new DummySlot(new ItemStack(sapi.World.GetItem(new AssetLocation("game:grain-flax")), 3));
        nursing.HandFeed(grain, (EntityAgent)lamb);
        task.Update();
        int generation = lamb.WatchedAttributes.GetInt("generation");
        Expect("fed by hand it is raised and stops grieving", grain.StackSize == 2 && generation == 3
            && EntityBehaviorLivestockNursing.GrievedMotherId(lamb) == 0 && task.Target == null && !task.KeepsFromFleeing && LivestockUtil.IsKept(lamb),
            $"grain left {grain.StackSize}, generation {generation}, target {task.Target}, kept {LivestockUtil.IsKept(lamb)}");

        lamb.Die(EnumDespawnReason.Removed);
    }
}
