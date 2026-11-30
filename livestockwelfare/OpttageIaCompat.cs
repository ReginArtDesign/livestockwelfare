using System.Linq;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// Opttage IA (KristKing) makes wild animals live in family herds: they gather, patrol, graze and
/// wander together, flee as a group and defend each other, and its wolves hunt. It leaves an animal
/// alone only when Pet AI gives it an owner or its own Gentage mod keeps it in a pen, so without this
/// it treated the player's own sheep, goats, pigs and chickens (born in their care or set down by
/// them) as wild: they were herded away from the trough, the water and the roof. Its group flight also
/// ran over an orphan staying by its mother's body and over an animal being tamed, and it starts the
/// vanilla flee and attack tasks directly when an animal notices a player, past the usual checks.
/// So when Opttage IA is installed, kept animals get none of its tasks, and an orphan by its mother's
/// body or a wild animal calmed by a crouching player with its food doesn't run off or attack.
/// </summary>
public class OpttageIaCompat : ModSystem
{
    public const string ModId = "opttageia";
    const string TaskPrefix = "oia-";
    // Howling stays: a kept dog may answer the wild wolves.
    const string HowlTask = "oia-aullar";

    public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        if (!api.ModLoader.IsModEnabled(ModId)) return;
        api.Event.OnEntitySpawn += Install;
        api.Event.OnEntityLoaded += Install;
        Mod.Logger.Notification("Opttage IA found: kept animals, grieving orphans and animals being tamed are left out of its herds.");
    }

    void Install(Entity entity)
    {
        if (entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager is not { } tasks
            || !entity.HasBehavior<EntityBehaviorLivestockAge>()
            || Installed.TryGetValue(tasks, out _)) return;
        Installed.Add(tasks, entity);
        tasks.OnShouldExecuteTask += task => !Blocks(entity, tasks, task);
        tasks.OnExecuteTask += (task, _) => !Blocks(entity, tasks, task);
    }

    // The task managers already hooked (not an entity attribute: those are saved with the world).
    static readonly ConditionalWeakTable<AiTaskManager, Entity> Installed = new();

    /// <summary>Whether this task must not run on this animal (also used by the self-test).</summary>
    public static bool Blocks(Entity entity, AiTaskManager tasks, IAiTask task)
    {
        bool oia = task.Id?.StartsWith(TaskPrefix) == true;
        if (oia && task.Id != HowlTask && LivestockUtil.IsKept(entity)) return true;
        if (!(oia || task is AiTaskFleeEntity or AiTaskFleeEntityR or AiTaskSeekEntity or AiTaskSeekEntityR or AiTaskMeleeAttack or AiTaskMeleeAttackR)) return false;
        // Opttage IA starts these directly (ExecuteTask), so our own OnShouldExecuteTask vetoes don't see them.
        return tasks.AllTasks.OfType<AiTaskLivestockFollowMother>().Any(t => t.KeepsFromFleeing)
            || tasks.AllTasks.OfType<AiTaskLivestockFollowFood>().Any(t => t.KeepsFromFleeing);
    }

    /// <summary>Whether Blocks was hooked onto this animal's tasks.</summary>
    public static bool IsInstalled(Entity entity) =>
        entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager is { } tasks && Installed.TryGetValue(tasks, out _);
}
