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
/// Development aid, like SelfTest (LW_SELFTEST=1), run only with Opttage IA installed: a kept sheep
/// gets none of its herd tasks, even when it starts them directly, while a wild one keeps them; an
/// orphan by its mother's body doesn't run off. Logs "[lwselftest] opttageia" lines.
/// </summary>
public class SelfTestOpttageIa : ModSystem
{
    ICoreServerAPI sapi = null!;
    int failures;

    public override bool ShouldLoad(EnumAppSide forSide) =>
        forSide == EnumAppSide.Server && Environment.GetEnvironmentVariable("LW_SELFTEST") == "1";

    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi = api;
        if (!api.ModLoader.IsModEnabled(OpttageIaCompat.ModId)) return;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
        {
            var spawn = api.World.DefaultSpawnPosition.AsBlockPos;
            api.WorldManager.LoadChunkColumnPriority(spawn.X / GlobalConstants.ChunkSize, spawn.Z / GlobalConstants.ChunkSize,
                new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => api.Event.EnqueueMainThreadTask(() => Check(spawn), "lwselftestoia") });
        });
    }

    void Expect(string what, bool ok, object? detail = null)
    {
        if (!ok) failures++;
        sapi.Logger.Notification("[lwselftest] opttageia {0}: {1}{2}", what, ok ? "OK" : "FAILED", detail == null ? "" : " (" + detail + ")");
    }

    Entity Spawn(string code, Vec3d pos, bool kept)
    {
        var entity = sapi.World.ClassRegistry.CreateEntity(sapi.World.GetEntityType(new AssetLocation(code)));
        entity.Pos.SetPos(pos);
        if (kept) entity.Attributes.SetString("origin", "playerplaced");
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
            sapi.Logger.Error("[lwselftest] opttageia: FAILED with {0}", e);
        }
        sapi.Logger.Notification("[lwselftest] opttageia done: {0}", failures == 0 ? "ALL OK" : failures + " FAILED");
    }

    static AiTaskManager Tasks(Entity e) => e.GetBehavior<EntityBehaviorTaskAI>()!.TaskManager;

    static IAiTask? Oia(Entity e, string id) => Tasks(e).AllTasks.FirstOrDefault(t => t.Id == id);

    // Starts the task directly, as Opttage IA does, and tells whether it is running.
    static bool Starts(Entity e, IAiTask task)
    {
        Tasks(e).ExecuteTask(task, task.Slot);
        bool running = Tasks(e).ActiveTasksBySlot[task.Slot] == task;
        if (running) Tasks(e).StopTask(task.Slot);
        return running;
    }

    void Run(BlockPos spawn)
    {
        var accessor = sapi.World.BlockAccessor;
        var pos = spawn.AddCopy(24, 44, -24);
        var stone = sapi.World.GetBlock(new AssetLocation("game:rock-granite"));
        for (int x = -6; x <= 6; x++)
        for (int z = -6; z <= 6; z++)
        {
            accessor.SetBlock(stone.BlockId, pos.AddCopy(x, -1, z));
            accessor.SetBlock(0, pos.AddCopy(x, 0, z));
        }

        var kept = Spawn("game:sheep-bighorn-adult-female", pos.ToVec3d().Add(0.5, 0, 0.5), true);
        var wild = Spawn("game:sheep-bighorn-adult-female", pos.ToVec3d().Add(3.5, 0, 0.5), false);
        var keptGraze = Oia(kept, "oia-pastar");
        var wildGraze = Oia(wild, "oia-pastar");
        Expect("sheep have its herd tasks", keptGraze != null && wildGraze != null,
            string.Join(", ", Tasks(wild).AllTasks.Select(t => t.Id).Where(id => id?.StartsWith("oia-") == true)));
        if (keptGraze == null || wildGraze == null) return;
        Expect("hooked onto both", OpttageIaCompat.IsInstalled(kept) && OpttageIaCompat.IsInstalled(wild));
        Expect("kept sheep doesn't herd, even started directly", OpttageIaCompat.Blocks(kept, Tasks(kept), keptGraze) && !Starts(kept, keptGraze));
        Expect("wild sheep still herds", !OpttageIaCompat.Blocks(wild, Tasks(wild), wildGraze) && Starts(wild, wildGraze));

        // An orphan by its mother's body: neither its group flight nor the vanilla flee it starts directly.
        var ewe = Spawn("game:sheep-bighorn-adult-female", pos.ToVec3d().Add(-3.5, 0, 0.5), false);
        var lamb = Spawn("game:sheep-bighorn-baby-female", pos.ToVec3d().Add(-2.5, 0, 0.5), false);
        lamb.WatchedAttributes.SetLong("lwMotherId", ewe.EntityId);
        ewe.Die(EnumDespawnReason.Death, new DamageSource { Source = EnumDamageSource.Unknown, Type = EnumDamageType.PiercingAttack });
        Tasks(lamb).AllTasks.OfType<AiTaskLivestockFollowMother>().FirstOrDefault()?.Update();
        var flee = Tasks(lamb).AllTasks.FirstOrDefault(t => t is AiTaskFleeEntity or AiTaskFleeEntityR);
        var groupFlight = Oia(lamb, "oia-huirgrupo");
        Expect("orphan by the body doesn't run off", flee != null && groupFlight != null
            && OpttageIaCompat.Blocks(lamb, Tasks(lamb), flee) && OpttageIaCompat.Blocks(lamb, Tasks(lamb), groupFlight) && !Starts(lamb, groupFlight),
            $"flee {flee?.Id}, group flight {groupFlight?.Id}");

        foreach (var e in new[] { kept, wild, lamb }) e.Die(EnumDespawnReason.Removed);
    }
}
