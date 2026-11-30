using System;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// An orphan stays by its dead mother's body for a while (BabySettings.OrphanGrievingDays): by the
/// corpse where she fell, or, when the player carries her body away (a Butchering mod body, see
/// OrphanFollowsMother), after the player and then by the body wherever it is set down, thrown or
/// stored. Meanwhile it doesn't run from players, so it can be fed by hand and raised (see
/// EntityBehaviorLivestockNursing.HandFeed), but it still runs from predators and when hurt. Once her
/// body is gone (cut up, eaten, or out of reach) it waits where it last saw her until its grief is
/// over, shy again: it runs off a few blocks from a player coming near, unless they crouch with milk
/// or its food in hand, and then comes back to the spot.
/// </summary>
public class AiTaskLivestockFollowMother : AiTaskBase
{
    public const string Code = "livestockwelfare-followmother";

    const long CheckIntervalMs = 1000;
    const long ContainerScanIntervalMs = 5000;
    const long RepathIntervalMs = 1000;
    const string HurtEmotion = "fleeondamage";
    // How close it stays to the body or the player carrying it (plus half its own size).
    const double StayDistance = 2.5;
    // Waiting where it last saw her: how near a player may come before it runs off.
    const double ShyRange = 8;
    // Where it last saw her, kept with the animal (not synced) so it still waits there after a reload.
    const string LastSeenAttr = "lwBodyLastSeen";
    static readonly AssetLocation[] Predators =
        { new("game:wolf-*"), new("game:fox-*"), new("game:bear-*"), new("game:hyena-*") };

    public enum Grief { None, ByBody, FollowsCarrier, WaitsWhereLastSeen }

    readonly float moveSpeed;
    long checkedMs = -CheckIntervalMs;
    long containerScannedMs = -ContainerScanIntervalMs;
    long repathedMs;
    Vec3d? target;
    Vec3d? pathTarget;
    // Where the body was last seen, and the container it was last found in.
    Vec3d? lastSeen;
    BlockPos? containerPos;
    Grief grief;

    public AiTaskLivestockFollowMother(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        moveSpeed = taskConfig["movespeed"].AsFloat(0.02f);
    }

    /// <summary>Where its mother's body is now (null if it isn't grieving or the body is gone).</summary>
    public Vec3d? Target
    {
        get
        {
            long now = entity.World.ElapsedMilliseconds;
            if (now - checkedMs >= CheckIntervalMs)
            {
                checkedMs = now;
                Update();
            }
            return target;
        }
    }

    public Grief State => Target == null ? Grief.None : grief;

    /// <summary>By its mother's body, it doesn't run from players, unless it was hurt or a predator is near.</summary>
    public bool KeepsFromFleeing =>
        Target != null && entity.GetBehavior<EntityBehaviorEmotionStates>()?.IsInEmotionState(HurtEmotion) != true && !predatorNear && !Shy;

    bool predatorNear;
    bool scaredOfPlayer;

    // Waiting where it last saw her, it runs from a player coming near, unless they crouch with its food.
    bool Shy => grief == Grief.WaitsWhereLastSeen && scaredOfPlayer;

    bool ScaredOfPlayer()
    {
        var nursing = entity.GetBehavior<EntityBehaviorLivestockNursing>();
        foreach (var player in entity.World.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } p || player.WorldData.CurrentGameMode is EnumGameMode.Spectator or EnumGameMode.Creative) continue;
            if (p.Pos.SquareDistanceTo(entity.Pos) > ShyRange * ShyRange) continue;
            bool crouches = p.Controls.Sneak || p.Controls.ShiftKey;
            bool holdsFood = nursing != null && (nursing.CanHandFeedWith(p.RightHandItemSlot?.Itemstack) || nursing.CanHandFeedWith(p.LeftHandItemSlot?.Itemstack));
            if (!crouches || !holdsFood) return true;
        }
        return false;
    }

    /// <summary>Finds the body again. Public for the self-test.</summary>
    public void Update()
    {
        long motherId = EntityBehaviorLivestockNursing.GrievedMotherId(entity);
        var found = Grief.None;
        target = null;
        if (motherId != 0 && LivestockUtil.BabySettings is { } settings)
        {
            // Another mother's body (orphaned again after a foster mother died): start afresh.
            if (lastSeenOf != motherId)
            {
                lastSeenOf = motherId;
                lastSeen = LoadLastSeen(motherId);
            }
            target = FindBody(motherId, settings.OrphanFollowRange, out found);
            if (target == null && lastSeen != null)
            {
                target = lastSeen;
                found = Grief.WaitsWhereLastSeen;
            }
            scaredOfPlayer = found == Grief.WaitsWhereLastSeen && ScaredOfPlayer();
            predatorNear = target != null && entity.World.GetEntitiesAround(entity.Pos.XYZ, 12, 4,
                e => e != entity && e.Alive && Predators.Any(code => WildcardUtil.Match(code, e.Code)) && !LivestockUtil.IsKept(e)).Length > 0;
        }
        if (target != null && found != Grief.WaitsWhereLastSeen && (lastSeen == null || lastSeen.SquareDistanceTo(target) > 0.25))
        {
            lastSeen = target.Clone();
            entity.Attributes.SetDouble(LastSeenAttr + "X", lastSeen.X);
            entity.Attributes.SetDouble(LastSeenAttr + "Y", lastSeen.Y);
            entity.Attributes.SetDouble(LastSeenAttr + "Z", lastSeen.Z);
            entity.Attributes.SetLong(LastSeenAttr + "Of", motherId);
        }
        grief = found;
        if ((int)found != entity.WatchedAttributes.GetInt(EntityBehaviorLivestockNursing.GrievingAttr))
        {
            entity.WatchedAttributes.SetInt(EntityBehaviorLivestockNursing.GrievingAttr, (int)found);
        }
    }

    long lastSeenOf;

    Vec3d? LoadLastSeen(long motherId) =>
        entity.Attributes.GetLong(LastSeenAttr + "Of") == motherId && entity.Attributes.HasAttribute(LastSeenAttr + "X")
            ? new Vec3d(entity.Attributes.GetDouble(LastSeenAttr + "X"), entity.Attributes.GetDouble(LastSeenAttr + "Y"), entity.Attributes.GetDouble(LastSeenAttr + "Z"))
            : null;

    Vec3d? FindBody(long motherId, double range, out Grief found)
    {
        found = Grief.ByBody;
        var world = entity.World;

        // Where she fell (cut open with a knife or not).
        if (world.GetEntityById(motherId) is { Alive: false } corpse && corpse.State != EnumEntityState.Despawned) return corpse.Pos.XYZ;

        // Carried by a player.
        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } playerEntity || player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;
            if (playerEntity.Pos.SquareDistanceTo(entity.Pos) > range * range) continue;
            if (OrphanFollowsMother.Carries(player, motherId))
            {
                found = Grief.FollowsCarrier;
                return playerEntity.Pos.XYZ;
            }
        }

        // Thrown on the ground.
        var center = lastSeen ?? entity.Pos.XYZ;
        if (world.GetNearestEntity(center, (float)range, (float)range / 2,
            e => e is EntityItem item && item.Alive && OrphanFollowsMother.IsBodyOf(item.Itemstack, motherId)) is { } dropped)
        {
            return dropped.Pos.XYZ;
        }

        // Set down on the ground (ground storage), hung on a butcher's hook, put in a chest ...
        if (containerPos != null && !InContainer(containerPos, motherId)) containerPos = null;
        long now = world.ElapsedMilliseconds;
        if (containerPos == null && now - containerScannedMs >= ContainerScanIntervalMs)
        {
            containerScannedMs = now;
            containerPos = ScanContainers(center, motherId);
        }
        if (containerPos != null) return containerPos.ToVec3d().Add(0.5, 0, 0.5);

        found = Grief.None;
        return null;
    }

    bool InContainer(BlockPos pos, long motherId) =>
        entity.World.BlockAccessor.GetBlockEntity(pos) is IBlockEntityContainer container
        && container.Inventory.Any(slot => OrphanFollowsMother.IsBodyOf(slot.Itemstack, motherId));

    // Containers only near where the body was last seen: it is not searched for across the map.
    const int ContainerScanRadius = 16;

    BlockPos? ScanContainers(Vec3d center, long motherId)
    {
        if (entity.Api is not ICoreServerAPI sapi) return null;
        const int size = GlobalConstants.ChunkSize;
        int cx = (int)center.X / size, cy = (int)center.Y / size, cz = (int)center.Z / size;
        int radius = ContainerScanRadius / size + 1;
        for (int x = cx - radius; x <= cx + radius; x++)
        for (int y = Math.Max(0, cy - 1); y <= cy + 1; y++)
        for (int z = cz - radius; z <= cz + radius; z++)
        {
            if (sapi.WorldManager.GetChunk(x, y, z)?.BlockEntities is not { } blockEntities) continue;
            foreach (var be in blockEntities.Values)
            {
                if (be is IBlockEntityContainer container && be.Pos.DistanceSqTo(center.X, center.Y, center.Z) <= ContainerScanRadius * ContainerScanRadius
                    && container.Inventory.Any(slot => OrphanFollowsMother.IsBodyOf(slot.Itemstack, motherId)))
                {
                    return be.Pos.Copy();
                }
            }
        }
        return null;
    }

    double StopDistance => StayDistance + entity.CollisionBox.XSize / 2;

    bool FarFromTarget(double extra) =>
        target is { } t && t.SquareDistanceTo(entity.Pos.XYZ) > (StopDistance + extra) * (StopDistance + extra);

    public override bool ShouldExecute() =>
        !IsOnCooldown() && PreconditionsSatisfied() && Target != null && !predatorNear && !Shy && FarFromTarget(1) && LivestockUtil.ShouldSimulate(entity);

    public override void StartExecute()
    {
        base.StartExecute();
        Repath();
    }

    void Repath()
    {
        if (target is not { } t) return;
        repathedMs = entity.World.ElapsedMilliseconds;
        pathTarget = t;
        pathTraverser.NavigateTo(pathTarget, moveSpeed, (float)StopDistance, OnGoalReached, OnStuck, null, giveUpWhenNoPath: false, 500, 1);
    }

    public override bool ContinueExecute(float dt)
    {
        if (Target is not { } t || predatorNear || Shy || !FarFromTarget(0)) return false;
        // Keep up with the player carrying the body.
        if (entity.World.ElapsedMilliseconds - repathedMs >= RepathIntervalMs
            && (pathTarget == null || t.SquareDistanceTo(pathTarget) > 1 || !pathTraverser.Active))
        {
            Repath();
        }
        return true;
    }

    public override void FinishExecute(bool cancelled)
    {
        base.FinishExecute(cancelled);
        pathTraverser.Stop();
    }

    void OnGoalReached() { }

    void OnStuck() { }
}

/// <summary>
/// Server: notices when a mother dies and tells her babies at once, and marks her body when a player
/// picks it up (Butchering mod: right click with an empty hand turns the corpse into an item and
/// despawns it), so her orphans know which body to follow.
/// </summary>
public class OrphanFollowsMother : ModSystem
{
    /// <summary>On a Butchering mod body: the entity id of the animal it was.</summary>
    public const string BodyOfAttr = "lwBodyOf";
    // How far from the corpse the player picking it up may be, and how far her babies are looked for.
    const double PickUpRange = 8;
    const double BabyRange = 48;

    public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Event.OnEntityDeath += (entity, _) => OrphanBabiesOf(entity);
        api.Event.OnEntityDespawn += OnDespawn;
    }

    static void OnDespawn(Entity entity, EntityDespawnData? despawn)
    {
        if (despawn?.Reason != EnumDespawnReason.PickedUp || entity.Alive || entity is EntityItem) return;
        if (entity.GetBehavior<EntityBehaviorLivestockAge>() is not { IsBaby: false }) return;
        OrphanBabiesOf(entity);
        MarkBody(entity);
    }

    /// <summary>Her babies nearby become orphans now (not only when they next look for her). Public for the self-test.</summary>
    public static void OrphanBabiesOf(Entity mother)
    {
        if (mother.World.Side != EnumAppSide.Server || mother is EntityItem || LivestockUtil.BabySettings == null) return;
        if (mother.GetBehavior<EntityBehaviorLivestockAge>() is not { IsBaby: false }) return;
        foreach (var baby in mother.World.GetEntitiesAround(mother.Pos.XYZ, (float)BabyRange, (float)BabyRange / 2,
            e => e.Alive && (EntityBehaviorLivestockNursing.IsBabyOf(e, mother.EntityId) || EntityBehaviorLivestockNursing.WouldTakeFor(e, mother))))
        {
            EntityBehaviorLivestockNursing.MakeOrphan(baby, mother.EntityId);
        }
    }

    // Butchering gives the player the body before it despawns the corpse: the newest unmarked body in
    // the inventory of the nearest player is hers.
    static void MarkBody(Entity corpse)
    {
        IPlayer? nearest = null;
        double nearestDistance = PickUpRange * PickUpRange;
        foreach (var player in corpse.World.AllOnlinePlayers)
        {
            if (player.Entity == null) continue;
            double distance = player.Entity.Pos.SquareDistanceTo(corpse.Pos);
            if (distance > nearestDistance) continue;
            nearest = player;
            nearestDistance = distance;
        }
        if (nearest == null) return;

        foreach (var slot in Slots(nearest))
        {
            if (!IsBody(slot.Itemstack) || slot.Itemstack!.Attributes.HasAttribute(BodyOfAttr)) continue;
            Mark(slot.Itemstack, corpse.EntityId);
            slot.MarkDirty();
            corpse.World.Logger.Debug("[livestockwelfare] body of {0} #{1} picked up by {2}", corpse.Code, corpse.EntityId, nearest.PlayerName);
            return;
        }
    }

    /// <summary>Marks a body as the one of this animal. Public for the self-test.</summary>
    public static void Mark(ItemStack body, long entityId) => body.Attributes.SetLong(BodyOfAttr, entityId);

    static System.Collections.Generic.IEnumerable<ItemSlot> Slots(IPlayer player)
    {
        foreach (var inventory in player.InventoryManager.Inventories.Values)
        {
            if (inventory.ClassName == GlobalConstants.creativeInvClassName) continue;
            foreach (var slot in inventory) yield return slot;
        }
    }

    /// <summary>A Butchering mod body ("butcherable" item class).</summary>
    public static bool IsBody(ItemStack? stack) => stack?.Collectible?.GetType().Name == "ItemButcherable";

    /// <summary>The body of this animal (still whole: a Butchering body keeps its mark only until cut up).</summary>
    public static bool IsBodyOf(ItemStack? stack, long entityId) =>
        IsBody(stack) && stack!.Attributes.GetLong(BodyOfAttr) == entityId;

    /// <summary>Whether the player has this animal's body with them (in hand, the hotbar or the backpack).</summary>
    public static bool Carries(IPlayer player, long entityId) => Slots(player).Any(slot => IsBodyOf(slot.Itemstack, entityId));
}
