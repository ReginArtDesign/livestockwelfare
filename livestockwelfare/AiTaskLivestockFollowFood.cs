using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// Treats (see TreatSettings): the animal walks after a player holding food it eats, or once kept
/// its ground food (scattered grain, a hay bale, vegetables), and stops a little way off,
/// waiting to be fed. A wild one being tamed (LivestockTaming) walks to its food set down on the ground
/// near a crouching player instead. Meanwhile it doesn't run from that player, but still runs
/// from predators and when hurt. Kept predators (the player's own dogs) don't scare it off.
/// </summary>
public class AiTaskLivestockFollowFood : AiTaskBase
{
    public const string Code = "livestockwelfare-followfood";

    const long LureCheckIntervalMs = 1000;
    const long RepathIntervalMs = 1000;
    const string HurtEmotion = "fleeondamage";
    // Animals they still run from while lured.
    static readonly AssetLocation[] Predators =
        { new("game:wolf-*"), new("game:fox-*"), new("game:bear-*"), new("game:hyena-*") };

    readonly float moveSpeed;
    EntityPlayer? lure;
    long lureCheckedMs = -LureCheckIntervalMs;
    long repathedMs;
    Vec3d? pathTarget;

    public AiTaskLivestockFollowFood(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        moveSpeed = taskConfig["movespeed"].AsFloat(0.015f);
    }

    /// <summary>
    /// What lures it, instead of the treats (TreatSettings): wolf pups follow meat and bones, which
    /// Wolf taming then lets the player feed them to tame them.
    /// </summary>
    public System.Func<ItemStack, bool>? Lures { get; set; }

    /// <summary>The player nearby holding food for this animal (null if none, or a predator is near).</summary>
    public EntityPlayer? Lure
    {
        get
        {
            long now = entity.World.ElapsedMilliseconds;
            if (now - lureCheckedMs >= LureCheckIntervalMs)
            {
                lureCheckedMs = now;
                lure = FindLure();
            }
            return lure;
        }
    }

    /// <summary>
    /// Lured, or calmed by a crouching player holding its food (taming, see LivestockTaming), it
    /// doesn't run from players or go for them, unless it was hurt.
    /// </summary>
    public bool KeepsFromFleeing =>
        (Lure != null || calm != null) && entity.GetBehavior<EntityBehaviorEmotionStates>()?.IsInEmotionState(HurtEmotion) != true;

    // The player last seen holding its food, and since when.
    EntityPlayer? seenHolding;
    long seenHoldingSinceMs;

    // Taming: the crouching player it waits by, since when, and how long it waits before coming to
    // the food set down for it.
    EntityPlayer? calm;
    BlockEntityBehaviorGroundFood? tamePile;
    Vec3d? calmPos;
    long calmSinceMs;
    long patienceMs;

    EntityPlayer? FindLure()
    {
        if (LivestockTreats.Settings is not { } settings)
        {
            calm = null;
            tamePile = null;
            return null;
        }
        bool predatorNear = entity.World.GetEntitiesAround(entity.Pos.XYZ, 12, 4,
            e => e != entity && e.Alive && Predators.Any(code => WildcardUtil.Match(code, e.Code)) && !LivestockUtil.IsKept(e) && !IsYoung(e)).Length > 0;
        if (predatorNear)
        {
            calm = null;
            tamePile = null;
            return null;
        }

        // A crouching player is hand-feeding a baby: the grown-ups don't crowd in (wolf pups and
        // other babies still come).
        // Only food held out a while lures (FollowAfterSeconds), not food scrolled past in the hotbar.
        var holder = (Lures != null || settings.FollowHeldFood && LivestockTreats.IsLured(entity))
            ? Nearest(settings.FollowRadius, p => Holds(p) && (!Crouches(p) || Lures != null || IsBaby)) : null;
        long nowMs = entity.World.ElapsedMilliseconds;
        if (holder != seenHolding)
        {
            seenHolding = holder;
            seenHoldingSinceMs = nowMs;
        }
        if (holder != null)
        {
            calm = null;
            tamePile = null;
            return nowMs - seenHoldingSinceMs >= settings.FollowAfterSeconds * 1000 ? holder : null;
        }
        if (Lures != null || !LivestockTaming.IsTamable(entity))
        {
            calm = null;
            tamePile = null;
            return null;
        }

        // A wild one: it stops running from a player crouching nearby with its food in hand or set down
        // on the ground near them, and after a while comes to eat what is on the ground.
        var player = Nearest(settings.FollowRadius, p => Crouches(p) && (HoldsTameFood(p) || TamePileNear(p) != null));
        long now = entity.World.ElapsedMilliseconds;
        if (player == null)
        {
            calm = null;
            tamePile = null;
            return null;
        }
        // Waiting starts over when the player moves off.
        if (calm != player || calmPos == null || player.Pos.SquareDistanceTo(calmPos) > 4)
        {
            calm = player;
            calmPos = player.Pos.XYZ;
            calmSinceMs = now;
            patienceMs = (long)(settings.TamePatienceSeconds * (0.5 + entity.World.Rand.NextDouble()) * 1000);
        }
        tamePile = now - calmSinceMs < patienceMs || LivestockTaming.FedToday(entity) ? null : TamePileNear(player);
        if (tamePile == null) return null;
        if (!FarFromTarget(0.5))
        {
            LivestockTaming.FeedFromGround(entity, tamePile, player.Player as Vintagestory.API.Server.IServerPlayer);
            tamePile = null;
            return null;
        }
        return player;
    }

    bool HoldsTameFood(EntityPlayer player) =>
        LivestockTaming.Tempts(entity, player.RightHandItemSlot?.Itemstack) || LivestockTaming.Tempts(entity, player.LeftHandItemSlot?.Itemstack);

    // Taming: how far from the crouching player the food may be set down.
    const double TamePileRadius = 5;
    POIRegistry? pois;

    // Its food set down on the ground near this player.
    BlockEntityBehaviorGroundFood? TamePileNear(EntityPlayer player)
    {
        pois ??= entity.Api.ModLoader.GetModSystem<POIRegistry>();
        return pois.GetNearestPoi(player.Pos.XYZ, (float)TamePileRadius, poi => poi is BlockEntityBehaviorGroundFood pile && pile.TameFoodFor(entity) != null)
            as BlockEntityBehaviorGroundFood;
    }

    static bool Crouches(EntityPlayer player) => player.Controls.Sneak || player.Controls.ShiftKey;

    bool IsBaby => entity.GetBehavior<EntityBehaviorLivestockAge>()?.IsBaby == true;

    EntityPlayer? Nearest(double range, System.Func<EntityPlayer, bool> wanted)
    {
        EntityPlayer? nearest = null;
        double nearestDistance = range * range;
        foreach (var player in entity.World.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } playerEntity || player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;
            double distance = playerEntity.Pos.SquareDistanceTo(entity.Pos);
            if (distance > nearestDistance || !wanted(playerEntity)) continue;
            nearest = playerEntity;
            nearestDistance = distance;
        }
        return nearest;
    }

    // A wolf pup's brothers and sisters are no danger to it.
    static bool IsYoung(Entity e) => e.Code.Path.Contains("-baby") || e.Code.Path.Contains("-pup");

    bool Holds(EntityPlayer player) => Tempts(player.RightHandItemSlot?.Itemstack) || Tempts(player.LeftHandItemSlot?.Itemstack);

    bool Tempts(ItemStack? stack) => Lures != null ? stack != null && Lures(stack) : LivestockTreats.Lures(entity, stack);

    // Measured from the animal's middle: half its body is added, so a horse stops as far off as a hen.
    // A wild one being tamed walks right up to the food on the ground; a lured one waits a little way off.
    double StopDistance => (tamePile != null ? FoodDistance : LivestockTreats.Settings?.FollowDistance ?? 2) + entity.CollisionBox.XSize / 2;

    const double FoodDistance = 0.3;

    // Where it is going: the food set down for it while being tamed, else the player holding its food.
    Vec3d? Target => tamePile?.Position ?? lure?.Pos.XYZ;

    bool FarFromTarget(double extra) =>
        Target is { } target && target.SquareDistanceTo(entity.Pos.XYZ) > (StopDistance + extra) * (StopDistance + extra);

    public override bool ShouldExecute() =>
        !IsOnCooldown() && PreconditionsSatisfied() && Lure != null && FarFromTarget(1) && LivestockUtil.ShouldSimulate(entity);

    public override void StartExecute()
    {
        base.StartExecute();
        Repath();
    }

    void Repath()
    {
        if (Target is not { } target) return;
        repathedMs = entity.World.ElapsedMilliseconds;
        pathTarget = target;
        pathTraverser.NavigateTo(pathTarget, moveSpeed, (float)StopDistance, OnGoalReached, OnStuck, null, giveUpWhenNoPath: false, 500, 1);
    }

    public override bool ContinueExecute(float dt)
    {
        if (Lure == null || !FarFromTarget(0) || Target is not { } target) return false;
        // Keep up with the player: a new path once they have moved on.
        if (entity.World.ElapsedMilliseconds - repathedMs >= RepathIntervalMs
            && (pathTarget == null || target.SquareDistanceTo(pathTarget) > 1 || !pathTraverser.Active))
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
