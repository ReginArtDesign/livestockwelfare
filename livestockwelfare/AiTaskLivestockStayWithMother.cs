using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// A baby keeps close to its own mother (the one it was born to, or the female it took for its mother,
/// see EntityBehaviorLivestockNursing) and follows her about. Vanilla only keeps lambs, kids and
/// piglets within 7 blocks of the nearest adult female of their kind, slowly and only when she is
/// within 2 blocks up or down; a placed lamb wandered off from its mother. Running from danger, being
/// led on a rope and the grieving orphan's task (AiTaskLivestockFollowMother) come first.
/// </summary>
public class AiTaskLivestockStayWithMother : AiTaskBase
{
    public const string Code = "livestockwelfare-staywithmother";

    // Its mother further away than this is lost (sold, moved away): it doesn't cross the map after her.
    const double MaxRange = 48;
    const long RepathIntervalMs = 1000;

    readonly float moveSpeed;
    long repathedMs;
    Vec3d? pathTarget;
    Entity? mother;

    public AiTaskLivestockStayWithMother(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        moveSpeed = taskConfig["movespeed"].AsFloat(0.015f);
    }

    /// <summary>It starts after her when further away than this (BabySettings.StayWithMotherDistance).</summary>
    static double FollowDistance => LivestockUtil.BabySettings?.StayWithMotherDistance ?? 0;

    double StopDistance => mother == null ? 2 : StopDistanceFor(mother);

    /// <summary>Its living mother within reach, or null. Public for the self-test.</summary>
    public Entity? Mother()
    {
        var found = EntityBehaviorLivestockNursing.MotherOf(entity);
        return found is { Alive: true, State: not EnumEntityState.Despawned } && found.Pos.SquareDistanceTo(entity.Pos) <= MaxRange * MaxRange ? found : null;
    }

    /// <summary>Whether it is too far from its mother. Public for the self-test.</summary>
    public bool TooFar()
    {
        double follow = FollowDistance;
        if (follow <= 0 || Mother() is not { } m) return false;
        double distance = follow + StopDistanceFor(m);
        return m.Pos.SquareDistanceTo(entity.Pos) > distance * distance;
    }

    // Where it stops: close beside her.
    double StopDistanceFor(Entity m) => 1.5 + (entity.CollisionBox.XSize + m.CollisionBox.XSize) / 2;

    public override bool ShouldExecute() =>
        !IsOnCooldown() && PreconditionsSatisfied() && LivestockUtil.ShouldSimulate(entity)
        && !Grieving() && TooFar();

    // A grieving orphan's own task leads it to her body.
    bool Grieving() => EntityBehaviorLivestockNursing.GrievedMotherId(entity) != 0;

    public override void StartExecute()
    {
        base.StartExecute();
        mother = Mother();
        Repath();
    }

    void Repath()
    {
        if (mother == null) return;
        repathedMs = entity.World.ElapsedMilliseconds;
        pathTarget = mother.Pos.XYZ;
        pathTraverser.NavigateTo(pathTarget, moveSpeed, (float)StopDistance, OnGoalReached, OnStuck, null, giveUpWhenNoPath: false, 500, 1);
    }

    public override bool ContinueExecute(float dt)
    {
        if (mother is not { Alive: true } m || m.State == EnumEntityState.Despawned
            || m.Pos.SquareDistanceTo(entity.Pos) > MaxRange * MaxRange
            || m.Pos.SquareDistanceTo(entity.Pos) <= StopDistance * StopDistance)
        {
            return false;
        }
        // She keeps walking: keep up with her.
        if (entity.World.ElapsedMilliseconds - repathedMs >= RepathIntervalMs
            && (pathTarget == null || m.Pos.SquareDistanceTo(pathTarget) > 1 || !pathTraverser.Active))
        {
            Repath();
        }
        return true;
    }

    public override void FinishExecute(bool cancelled)
    {
        base.FinishExecute(cancelled);
        pathTraverser.Stop();
        mother = null;
    }

    void OnGoalReached() { }

    void OnStuck() { }

    /// <summary>The trot (or else run, or walk) animation and a speed to go with it.</summary>
    public static (string animation, float speed) Gait(Entity entity)
    {
        var animations = entity.Properties.Client?.Animations;
        bool Has(string code) => animations?.Any(a => a.Code == code) == true;
        if (Has("trot")) return ("trot", 0.015f);
        if (Has("run")) return ("run", 0.02f);
        return ("walk", 0.012f);
    }
}
