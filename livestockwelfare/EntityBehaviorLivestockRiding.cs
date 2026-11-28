using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Vintagestory.API.Client;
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
/// Riding animals (RidingSettings). Ridden at a trot or faster they tire and sweat, sooner in the
/// heat. An exhausted one won't go faster than a trot until it has rested. Sweat dries slowly by
/// itself; until then the animal is stressed (EntityBehaviorLivestockShelter adds SweatStress), and
/// in the cold or rain it can fall ill: rub it down (grooming) under a roof. A wild-born one must be
/// tamed by hand (LivestockTaming) before it lets anyone on its back to be broken in.
/// </summary>
public class EntityBehaviorLivestockRiding : EntityBehavior
{
    public const string Code = "livestockwelfare.riding";

    // Synced, so the client can hold back the gait and show the info text.
    const string FatigueAttr = "lwFatigue";
    const string TiredAttr = "lwTired";
    const string SweatAttr = "lwSweat";
    const string BreakMinGenAttr = "lwBreakMinGen";
    const string LastHoursAttr = "lwRidingLastHours";

    // Gaits an exhausted animal won't go in; the fastest one left in its gait order is used instead.
    static readonly string[] DefaultFastGaits = { "canter", "gallop", "sprint", "run" };
    string[] fastGaits = DefaultFastGaits;

    const float CheckIntervalSeconds = 1;
    // Below this exertion (idle, walking) the animal gets its breath back.
    const double RestingExertion = 0.15;
    // Sweat comes from trotting on up.
    const double SweatingExertion = 0.2;
    // Swimming carries a rider but is hard work.
    const double SwimExertion = 0.6;
    // Less sweat than this doesn't count (no stress, no info text).
    const float SweatyAbove = 0.05f;

    float accum;
    bool notifiedTired;
    EntityBehaviorRideable? rideable;
    EntityBehaviorGait? gait;

    public EntityBehaviorLivestockRiding(Entity entity) : base(entity) { }

    public override string PropertyName() => Code;

    public override void Initialize(EntityProperties properties, JsonObject attributes)
    {
        base.Initialize(properties, attributes);
        if (attributes["fastGaits"].Exists) fastGaits = attributes["fastGaits"].AsArray(DefaultFastGaits);
    }

    public override void AfterInitialized(bool onFirstSpawn)
    {
        base.AfterInitialized(onFirstSpawn);
        rideable = entity.GetBehavior<EntityBehaviorRideable>();
        gait = entity.GetBehavior<EntityBehaviorGait>();
        if (rideable != null) rideable.CanSit += CanSit;
        jauntStamina = entity.GetBehavior(JauntStaminaCode);
        if (entity.World.Side == EnumAppSide.Server) HookJauntFatigue();
        if (entity.World.Side == EnumAppSide.Server && Settings is { } settings
            && entity.WatchedAttributes.GetInt(BreakMinGenAttr, -1) != settings.BreakMinGeneration)
        {
            entity.WatchedAttributes.SetInt(BreakMinGenAttr, settings.BreakMinGeneration);
        }
    }

    // Jaunt (Equus Ferus horses) has its own stamina: an exhausted Jaunt mount already slows down.
    // There only the heat is added, by scaling Jaunt's fatigue (its OnFatigued event).
    const string JauntStaminaCode = "jaunt:stamina";
    EntityBehavior? jauntStamina;
    Delegate? jauntHook;
    // Last heat factor (1 in mild weather), for Jaunt's fatigue.
    double lastHeat = 1;

    void HookJauntFatigue()
    {
        var onFatigued = jauntStamina?.GetType().GetEvent("OnFatigued");
        if (onFatigued?.EventHandlerType is not { } delegateType) return;
        try
        {
            // (fatigue, source) => fatigue * this.lastHeat, as Jaunt's own delegate type.
            var invoke = delegateType.GetMethod("Invoke")!;
            var parameters = invoke.GetParameters().Select(p => System.Linq.Expressions.Expression.Parameter(p.ParameterType)).ToArray();
            var heat = System.Linq.Expressions.Expression.Convert(
                System.Linq.Expressions.Expression.Field(System.Linq.Expressions.Expression.Constant(this), nameof(lastHeat)), typeof(float));
            var body = System.Linq.Expressions.Expression.Multiply(parameters[0], heat);
            jauntHook = System.Linq.Expressions.Expression.Lambda(delegateType, body, parameters).Compile();
            onFatigued.AddEventHandler(jauntStamina, jauntHook);
        }
        catch (Exception e)
        {
            entity.World.Logger.Warning("[livestockwelfare] Could not add heat to Jaunt stamina of {0}: {1}", entity.Code, e.Message);
        }
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        if (jauntHook != null) jauntStamina?.GetType().GetEvent("OnFatigued")?.RemoveEventHandler(jauntStamina, jauntHook);
        if (rideable != null) rideable.CanSit -= CanSit;
        base.OnEntityDespawn(despawn);
    }

    static RidingSettings? Settings => livestockwelfareModSystem.Config?.Riding is { Enabled: true } settings ? settings : null;

    public float Fatigue => entity.WatchedAttributes.GetFloat(FatigueAttr);
    public bool Tired => entity.WatchedAttributes.GetBool(TiredAttr);
    public float Sweat => entity.WatchedAttributes.GetFloat(SweatAttr);
    public bool Sweaty => Sweat > SweatyAbove;

    bool Ridden => rideable?.AnyMounted() == true;

    /// <summary>
    /// Whether it may be broken in (vanilla saddle breaks): not wild-born, or tamed by hand far enough.
    /// Works on both sides (the client only uses it for the message).
    /// </summary>
    public bool CanBeBrokenIn =>
        entity.WatchedAttributes.GetInt("generation") >= entity.WatchedAttributes.GetInt(BreakMinGenAttr, 2)
        || LivestockUtil.IsKeptRegardlessOfGeneration(entity);

    bool CanSit(EntityAgent byEntity, out string errorMessage)
    {
        errorMessage = null!;
        if (rideable == null || rideable.RemainingSaddleBreaks <= 0 || CanBeBrokenIn) return true;
        // Shown as Lang "cantride-" + this (assets/game/lang).
        errorMessage = "livestockwelfare-untamed";
        return false;
    }

    public override void OnGameTick(float deltaTime)
    {
        if (!entity.Alive) return;
        // Both sides: the rider's client picks the gait, the server moves the animal.
        if (Tired) HoldBackGait();
        if (entity.World.Side != EnumAppSide.Server)
        {
            if (Sweaty) ShowSweat(deltaTime);
            return;
        }

        accum += deltaTime;
        if (accum < CheckIntervalSeconds) return;
        float seconds = accum;
        accum = 0;

        var settings = Settings;
        if (settings == null)
        {
            if (Tired) entity.WatchedAttributes.SetBool(TiredAttr, false);
            if (Sweat > 0) entity.WatchedAttributes.SetFloat(SweatAttr, 0);
            return;
        }

        var attrs = entity.WatchedAttributes;
        // Not synced: only the server needs it.
        double nowHours = entity.World.Calendar.TotalHours;
        double hours = Math.Clamp(nowHours - entity.Attributes.GetDouble(LastHoursAttr, nowHours), 0, 24);
        entity.Attributes.SetDouble(LastHoursAttr, nowHours);

        if (TryConvertTamed(settings)) return;

        var pos = entity.Pos.AsBlockPos;
        var climate = entity.World.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.NowValues);
        float temperature = climate?.Temperature ?? 15;
        bool roofed = entity.World.BlockAccessor.GetRainMapHeightAt(pos) > pos.Y;
        bool raining = !roofed && (climate?.Rainfall ?? 0) > 0.05f;
        bool sunny = !roofed && !raining && entity.World.Calendar.GetDayLightStrength(pos) > 0.7f;

        double heat = 1 + Math.Max(0, temperature - settings.HeatAboveC) * settings.HeatFactorPerDegree;
        if (sunny && temperature > settings.HeatAboveC) heat += settings.HotSunFactor;
        double exertion = Ridden ? Exertion() : 0;
        lastHeat = heat;

        if (jauntStamina == null) UpdateFatigue(settings, exertion, heat, seconds);
        UpdateSweat(settings, exertion, heat, seconds, hours, temperature, raining, sunny);
        if (!Ridden && Sweaty && Chilled(settings, temperature, raining)) MaybeFallIll(settings, hours);
    }

    void UpdateFatigue(RidingSettings settings, double exertion, double heat, float seconds)
    {
        double fatigue = Fatigue;
        if (exertion > RestingExertion) fatigue += exertion * heat * seconds / settings.ExhaustedAfterSeconds;
        else fatigue -= seconds / settings.RecoverSeconds;
        fatigue = Math.Clamp(fatigue, 0, 1);
        if (Math.Abs(fatigue - Fatigue) > 0.0001) entity.WatchedAttributes.SetFloat(FatigueAttr, (float)fatigue);

        bool tired = Tired;
        if (!tired && fatigue >= 1)
        {
            entity.WatchedAttributes.SetBool(TiredAttr, true);
            HoldBackGait();
            TellRider("livestockwelfare:riding-exhausted-msg");
        }
        else if (tired && fatigue <= settings.RestedBelow)
        {
            entity.WatchedAttributes.SetBool(TiredAttr, false);
            notifiedTired = false;
        }
    }

    void UpdateSweat(RidingSettings settings, double exertion, double heat, float seconds, double hours, float temperature, bool raining, bool sunny)
    {
        double sweat = Sweat;
        if (exertion > SweatingExertion)
        {
            sweat += (exertion - SweatingExertion) / (1 - SweatingExertion) * heat * seconds / settings.SweatAfterSeconds;
        }
        else if (sweat > 0 && !raining)
        {
            // Dries faster in the sun, slowly in the cold.
            double dry = sunny ? 2 : temperature < 5 ? 0.5 : 1;
            sweat -= hours / settings.SweatDryHours * dry;
        }
        sweat = Math.Clamp(sweat, 0, 1);
        if (Math.Abs(sweat - Sweat) > 0.0001) entity.WatchedAttributes.SetFloat(SweatAttr, (float)sweat);
    }

    bool Chilled(RidingSettings settings, float temperature, bool raining) => temperature < settings.ChillBelowC || raining;

    // Client: drops of sweat falling off its flanks and belly, and in the cold steam rising off its back,
    // as a hot horse steams; more the sweatier it is. The client has no config, so the chill limit is
    // the default one.
    const float SteamBelowC = 10;
    public const string SteamTestAttr = "lwSteamTest";
    const double SweatViewRange = 32;
    float sweatFxAccum;
    float climateAccum = 10;
    bool steaming;
    static SimpleParticleProperties? sweatDrops;
    static SimpleParticleProperties? steam;

    void ShowSweat(float deltaTime)
    {
        sweatFxAccum += deltaTime;
        climateAccum += deltaTime;
        if (sweatFxAccum < 0.1f) return;
        float seconds = sweatFxAccum;
        sweatFxAccum = 0;
        var world = entity.World;
        if (world is not IClientWorldAccessor clientWorld || clientWorld.Player?.Entity is not { } viewer
            || viewer.Pos.SquareDistanceTo(entity.Pos) > SweatViewRange * SweatViewRange) return;

        if (climateAccum >= 5)
        {
            climateAccum = 0;
            var pos = entity.Pos.AsBlockPos;
            var climate = world.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.NowValues);
            bool roofed = world.BlockAccessor.GetRainMapHeightAt(pos) > pos.Y;
            steaming = (climate?.Temperature ?? 15) < SteamBelowC || !roofed && (climate?.Rainfall ?? 0) > 0.05f;
        }
        // /lwtest set steam: steam whatever the weather, to see it.
        steaming |= entity.WatchedAttributes.GetBool(SteamTestAttr);

        var box = entity.SelectionBox;
        double x = entity.Pos.X, y = entity.Pos.Y, z = entity.Pos.Z;
        float sweat = Sweat;
        var rand = world.Rand;

        // About 3 drops a second soaked, fewer as it dries.
        if (rand.NextDouble() < sweat * 3 * seconds)
        {
            sweatDrops ??= new SimpleParticleProperties(
                1, 2, ColorUtil.ToRgba(150, 225, 235, 245),
                new Vec3d(), new Vec3d(),
                new Vec3f(-0.05f, -0.1f, -0.05f), new Vec3f(0.1f, 0.05f, 0.1f),
                1.2f, 1f, 0.08f, 0.14f, EnumParticleModel.Cube)
            {
                WithTerrainCollision = true,
                ShouldDieInLiquid = true,
            };
            // Under the belly and down the flanks, between a third and two thirds of its height.
            sweatDrops.MinPos.Set(x + box.X1 + box.Width * 0.15, y + box.Y2 * 0.35, z + box.Z1 + box.Length * 0.15);
            sweatDrops.AddPos.Set(box.Width * 0.7, box.Y2 * 0.3, box.Length * 0.7);
            world.SpawnParticles(sweatDrops);
        }

        // Steam off the back in the cold or rain: a soft puff every so often.
        if (steaming && rand.NextDouble() < (0.3 + sweat) * 4 * seconds)
        {
            steam ??= new SimpleParticleProperties(
                1, 2, ColorUtil.ToRgba(60, 235, 235, 235),
                new Vec3d(), new Vec3d(),
                new Vec3f(-0.08f, 0.15f, -0.08f), new Vec3f(0.16f, 0.15f, 0.16f),
                2.5f, -0.02f, 0.4f, 0.8f, EnumParticleModel.Quad)
            {
                SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, 1.5f),
                OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -60),
                SelfPropelled = true,
                WindAffected = true,
            };
            steam.MinPos.Set(x + box.X1 + box.Width * 0.2, y + box.Y2 * 0.85, z + box.Z1 + box.Length * 0.2);
            steam.AddPos.Set(box.Width * 0.6, box.Y2 * 0.1, box.Length * 0.6);
            world.SpawnParticles(steam);
        }
    }

    void MaybeFallIll(RidingSettings settings, double hours)
    {
        if (hours <= 0 || !LivestockUtil.IsKept(entity) || !LivestockUtil.ShouldSimulate(entity)) return;
        if (entity.GetBehavior<EntityBehaviorLivestockHygiene>() is not { IsSick: false } hygiene) return;
        if (!LivestockUtil.Roll(entity, settings.ChillSicknessChancePerDay * Sweat, hours)) return;
        entity.World.Logger.Notification("[livestockwelfare] {0} #{1} caught a chill, left sweaty (sweat {2:0.00})", entity.Code, entity.EntityId, Sweat);
        hygiene.Infect();
    }

    /// <summary>
    /// Stress a sweaty animal is pulled towards (EntityBehaviorLivestockShelter), more when chilled.
    /// Nothing while ridden: a working horse sweats.
    /// </summary>
    public double SweatStress(float temperature, bool wet)
    {
        if (Settings is not { } settings || !Sweaty || Ridden) return 0;
        double stress = settings.SweatStress * Sweat;
        return Chilled(settings, temperature, wet) ? stress * settings.ChillStressFactor : stress;
    }

    /// <summary>Server: rubs some sweat off (grooming). Only under a roof; returns false if nothing was done.</summary>
    public bool RubDown(out bool needsRoof)
    {
        needsRoof = false;
        if (Settings is not { } settings || !Sweaty) return false;
        var pos = entity.Pos.AsBlockPos;
        if (entity.World.BlockAccessor.GetRainMapHeightAt(pos) <= pos.Y)
        {
            needsRoof = true;
            return false;
        }
        float sweat = (float)Math.Max(0, Sweat - settings.RubDownPerStroke);
        entity.WatchedAttributes.SetFloat(SweatAttr, sweat <= SweatyAbove ? 0 : sweat);
        return true;
    }

    // How hard the current gait works the animal: 0 walking, 1 at its fastest gait.
    double Exertion()
    {
        if (gait?.CurrentGait is not { } current || rideable?.RideableGaitOrder == null) return 0;
        if (current.Environment != EnumHabitat.Land) return current.HasMotion ? SwimExertion : 0;
        if (Order(EnumHabitat.Land) is not { } order) return 0;
        var forward = order.Where(g => g.HasForwardMotion).ToList();
        if (forward.Count < 2 || !current.HasForwardMotion) return 0;
        float slowest = forward.Min(g => g.MoveSpeed), fastest = forward.Max(g => g.MoveSpeed);
        // Saddle breaking forces a gait outside the order: count it by its speed too.
        return fastest <= slowest ? 0 : Math.Clamp((current.MoveSpeed - slowest) / (fastest - slowest), 0, 1);
    }

    /// <summary>The fastest gait an exhausted animal still goes in, in the current environment's gait order.</summary>
    public GaitMeta? TiredGaitCap(GaitMeta current)
    {
        if (Order(current.Environment) is not { } order) return null;
        return order.Where(g => g.HasForwardMotion && !IsFast(g)).OrderByDescending(g => g.MoveSpeed).FirstOrDefault();
    }

    List<GaitMeta>? Order(EnumHabitat habitat)
    {
        List<GaitMeta>? order = null;
        rideable?.RideableGaitOrder?.TryGetValue(habitat, out order);
        return order;
    }

    public bool IsFast(GaitMeta gait) => fastGaits.Contains(gait.Code);

    void HoldBackGait()
    {
        // Saddle breaking forces its own gait: leave it.
        if (gait?.CurrentGait is not { } current || rideable == null || rideable.RemainingSaddleBreaks > 0 || !IsFast(current)) return;
        if (TiredGaitCap(current) is { } cap) gait.CurrentGait = cap;
    }

    void TellRider(string langKey)
    {
        if (notifiedTired || rideable?.Seats == null) return;
        notifiedTired = true;
        foreach (var seat in rideable.Seats)
        {
            if (seat?.Passenger is EntityPlayer { Player: IServerPlayer player })
            {
                player.SendIngameError("livestockwelfare-riding", Lang.GetL(player.LanguageCode, langKey));
            }
        }
    }

    // A wild kind that can't be ridden becomes the kind that can be broken in, once tamed by hand.
    bool TryConvertTamed(RidingSettings settings)
    {
        if (settings.TamedConversions.Count == 0 || entity.WatchedAttributes.GetInt("generation") < settings.BreakMinGeneration) return false;
        string? target = settings.TamedConversions.FirstOrDefault(c => WildcardUtil.Match(new AssetLocation(c.Key), entity.Code)).Value;
        if (target == null) return false;

        foreach (var variant in entity.Properties.Variant) target = target.Replace("{" + variant.Key + "}", variant.Value);
        var type = entity.World.GetEntityType(new AssetLocation(target));
        if (type == null)
        {
            entity.World.Logger.Warning("[livestockwelfare] TamedConversions: no entity type {0} for {1}", target, entity.Code);
            settings.TamedConversions.Remove(settings.TamedConversions.First(c => WildcardUtil.Match(new AssetLocation(c.Key), entity.Code)).Key);
            return false;
        }

        // Same as vanilla EntityBehaviorRideable.ConvertToTamedAnimal: a new entity with all its data.
        var tamed = entity.World.ClassRegistry.CreateEntity(type);
        tamed.Pos.SetFrom(entity.Pos);
        tamed.WatchedAttributes = entity.WatchedAttributes.Clone();
        entity.World.Logger.Notification("[livestockwelfare] {0} #{1} tamed by hand, now {2}", entity.Code, entity.EntityId, type.Code);
        entity.Die(EnumDespawnReason.Removed);
        entity.World.SpawnEntity(tamed);
        return true;
    }

    public override void GetInfoText(StringBuilder infotext)
    {
        if (!entity.Alive) return;
        if (Tired) infotext.AppendLine(Lang.Get("livestockwelfare:riding-exhausted"));
        else if (Fatigue > 0.5f) infotext.AppendLine(Lang.Get("livestockwelfare:riding-tiring"));
        if (Sweaty) infotext.AppendLine(Lang.Get(Sweat > 0.5f ? "livestockwelfare:riding-soaked" : "livestockwelfare:riding-sweaty"));
        if (rideable is { RemainingSaddleBreaks: > 0 } && !CanBeBrokenIn) infotext.AppendLine(Lang.Get("livestockwelfare:riding-untamed"));
    }

    /// <summary>
    /// Keeps an exhausted animal from being sped up past a trot (the rider's sprint and speed-up keys
    /// go through EntityBehaviorRideable.GetNextGait).
    /// </summary>
    public static Harmony Patch(string harmonyId)
    {
        var harmony = new Harmony(harmonyId);
        harmony.Patch(AccessTools.Method(typeof(EntityBehaviorRideable), nameof(EntityBehaviorRideable.GetNextGait)),
            postfix: new HarmonyMethod(typeof(EntityBehaviorLivestockRiding), nameof(GetNextGaitPostfix)));
        return harmony;
    }

    static void GetNextGaitPostfix(EntityBehaviorRideable __instance, ref GaitMeta __result)
    {
        if (__result == null || __instance.RemainingSaddleBreaks > 0) return;
        if (__instance.entity.GetBehavior<EntityBehaviorLivestockRiding>() is not { Tired: true } riding || !riding.IsFast(__result)) return;
        if (riding.TiredGaitCap(__result) is { } cap) __result = cap;
    }
}
