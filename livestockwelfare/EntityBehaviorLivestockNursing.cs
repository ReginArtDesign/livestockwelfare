using System;
using System.Linq;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace livestockwelfare;

/// <summary>
/// Lambs, kids and piglets suckle from their mother. The mother is remembered at birth (vanilla
/// spawns the baby right where she stands); babies that were not born in the world, e.g. wild ones,
/// take the nearest adult female of their species. A suckling baby's nourishment follows the
/// mother's milk, which is poorer when she is thirsty, sick or stressed by the weather. Without its
/// mother (away or dead) the baby gets hungry, but food from a trough also nourishes it - once it has
/// learned to eat from one, by spending a few days with its mother or by being fed by hand. Until
/// then a motherless baby needs the player: sneak + right click with milk or its food. Poorly fed
/// babies grow more slowly; starving ones stop healing and slowly lose health. A sick mother can pass
/// her illness on to the baby she feeds. An orphan stays by its dead mother's body for a while, and
/// follows it when the player carries it away (AiTaskLivestockFollowMother); fed by hand, a wild one
/// is raised as the player's own (BabySettings.HandRaisedGeneration). After some days near a female
/// of its kind, she may take it in (UpdateAdoption).
/// </summary>
public class EntityBehaviorLivestockNursing : EntityBehavior
{
    public const string Code = "livestockwelfare.nursing";

    const string MotherIdAttr = "lwMotherId";
    // The orphan's dead mother, since when it is an orphan, and set once it was fed by hand since.
    const string DeadMotherIdAttr = "lwDeadMotherId";
    const string OrphanSinceAttr = "lwOrphanSinceHours";
    const string GriefOverAttr = "lwGriefOver";
    /// <summary>Synced for the info text: AiTaskLivestockFollowMother.Grief.</summary>
    public const string GrievingAttr = "lwGrieving";
    // Set when the mother died: an orphan doesn't take the nearest female for its mother, though one may
    // foster it after a while (UpdateAdoption).
    public const string OrphanAttr = "lwOrphan";
    const string NourishedAttr = "lwNourished";
    const string StateAttr = "lwNursingState";
    const string LastUpdateAttr = "lwNursingLastHours";
    const string LastSaturationAttr = "lwNursingLastSaturation";
    const string KnowsTroughAttr = "lwKnowsTrough";
    const string WithMotherHoursAttr = "lwWithMotherHours";
    const string HandFedAttr = "lwHandFed";
    // An orphan getting used to a female (her id, hours near her), and set once one took it in.
    const string FosterIdAttr = "lwFosterId";
    const string FosterHoursAttr = "lwFosterHours";
    public const string FosterAttr = "lwFostered";

    // Vanilla data: "origin" is set on babies born from EntityBehaviorMultiply; the "grow" tree holds
    // EntityBehaviorGrow's timer, and "hunger"/"saturation" what the baby ate at a trough.
    const string VanillaOrigin = "reproduction";
    const string VanillaGrowTree = "grow";
    const string VanillaGrowStart = "timeSpawned";

    enum NursingState { Nursing, MotherUnwell, MotherAway, Orphan }

    const float CheckIntervalSeconds = 5;
    // Like the other needs, at most a day counts after a gap (e.g. the chunk was unloaded).
    const double MaxCatchUpHours = 24;
    // Below this milk quality the info text says the mother is unwell.
    const double UnwellMilk = 0.75;
    // A baby this well fed refuses more food by hand.
    const float FullNourished = 0.95f;
    const float ChewSeconds = 8;

    static readonly AssetLocation DrinkSound = new("game", "sounds/player/drink1");
    static readonly AssetLocation EatSound = new("game", "sounds/creature/animal-eat-small");

    string species = "";
    CreatureDiet? diet;
    float accum;

    public EntityBehaviorLivestockNursing(Entity entity) : base(entity) { }

    public override string PropertyName() => Code;

    public override void Initialize(EntityProperties properties, JsonObject attributes)
    {
        base.Initialize(properties, attributes);
        species = attributes["species"].AsString("");
        diet = properties.Attributes?["creatureDiet"].AsObject<CreatureDiet?>(null);
    }

    public override void AfterInitialized(bool onFirstSpawn)
    {
        base.AfterInitialized(onFirstSpawn);
        if (entity.World.Side != EnumAppSide.Server) return;

        // Keeps the baby away from troughs until it has learned to eat from them.
        if (entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager is { } tasks)
        {
            tasks.OnShouldExecuteTask += task => task is not AiTaskSeekFoodAndEat || KnowsTrough;
            AddFollowMother(tasks);
        }
    }

    // Above vanilla running from players (1.5) and staying close to the herd's females (1.4).
    const float FollowMotherPriority = 1.6f;

    void AddFollowMother(AiTaskManager tasks)
    {
        if (entity is not EntityAgent agent) return;
        bool canRun = entity.Properties.Client?.Animations?.Any(a => a.Code == "run") == true;
        AiTaskLivestockFollowMother? follow = null;
        LivestockUtil.AddAiTask(agent, AiTaskLivestockFollowMother.Code, FollowMotherPriority, canRun ? 0.02f : 0.012f, 0, 0,
            (taskConfig, aiConfig) => follow = new AiTaskLivestockFollowMother(agent, taskConfig, aiConfig), canRun ? "run" : "walk");
        // By its mother's body it doesn't run from players (it still runs when hurt or from predators).
        tasks.OnShouldExecuteTask += task => task is not (AiTaskFleeEntity or AiTaskFleeEntityR) || follow?.KeepsFromFleeing != true;

        // Below running away (1.49-1.5) and being led on a rope (1.45), above vanilla staying close to
        // the females (1.4), luring with food (1.39), wandering, grazing and resting.
        var (animation, speed) = AiTaskLivestockStayWithMother.Gait(entity);
        LivestockUtil.AddAiTask(agent, AiTaskLivestockStayWithMother.Code, StayWithMotherPriority, speed, 0, 0,
            (taskConfig, aiConfig) => new AiTaskLivestockStayWithMother(agent, taskConfig, aiConfig), animation);
    }

    const float StayWithMotherPriority = 1.42f;

    /// <summary>Whether this baby takes the animal with this id for its mother (for OrphanFollowsMother).</summary>
    public static bool IsBabyOf(Entity baby, long motherId) =>
        baby.HasBehavior<EntityBehaviorLivestockNursing>() && !baby.WatchedAttributes.GetBool(OrphanAttr)
        && baby.WatchedAttributes.GetLong(MotherIdAttr) == motherId;

    /// <summary>
    /// Whether this baby, which hasn't taken any female for its mother yet (a wild one just loaded:
    /// it looks only every few seconds), would have taken this one: she is of its kind, within
    /// nursing distance, and no living female of its kind is nearer. For OrphanFollowsMother, when
    /// she was killed before it looked.
    /// </summary>
    public static bool WouldTakeFor(Entity baby, Entity female)
    {
        if (baby.GetBehavior<EntityBehaviorLivestockNursing>() is not { } nursing || LivestockUtil.BabySettings is not { } settings) return false;
        var attrs = baby.WatchedAttributes;
        if (attrs.GetBool(OrphanAttr) || attrs.HasAttribute(MotherIdAttr) || !IsFemale(female)) return false;
        if (baby.GetBehavior<EntityBehaviorLivestockAge>() is not { IsBaby: true } || female.GetBehavior<EntityBehaviorLivestockAge>()?.Species != nursing.species) return false;
        double distance = female.Pos.DistanceTo(baby.Pos);
        return distance <= settings.NursingDistance && nursing.FindFemale((float)distance) == null;
    }

    /// <summary>Server: its mother has died. It never adopts another female, and grieves for her for a while.</summary>
    public static void MakeOrphan(Entity baby, long motherId)
    {
        var attrs = baby.WatchedAttributes;
        if (attrs.GetBool(OrphanAttr)) return;
        attrs.SetBool(OrphanAttr, true);
        attrs.SetBool(FosterAttr, false);
        attrs.RemoveAttribute(MotherIdAttr);
        attrs.SetLong(DeadMotherIdAttr, motherId);
        attrs.SetDouble(OrphanSinceAttr, baby.World.Calendar.TotalHours);
        attrs.SetInt(StateAttr, (int)NursingState.Orphan);
        baby.World.Logger.Debug("[livestockwelfare] {0} #{1} lost its mother #{2}", baby.Code.Path, baby.EntityId, motherId);
    }

    /// <summary>
    /// The dead mother it still grieves for (stays by or follows her body), or 0: not an orphan, over
    /// BabySettings.OrphanGrievingDays ago, or fed by hand since.
    /// </summary>
    public static long GrievedMotherId(Entity baby)
    {
        var attrs = baby.WatchedAttributes;
        if (!baby.Alive || !attrs.GetBool(OrphanAttr) || attrs.GetBool(GriefOverAttr) || LivestockUtil.BabySettings is not { } settings) return 0;
        long motherId = attrs.GetLong(DeadMotherIdAttr);
        if (motherId == 0) return 0;
        return baby.World.Calendar.TotalHours - attrs.GetDouble(OrphanSinceAttr) < settings.OrphanGrievingDays * 24 ? motherId : 0;
    }

    bool KnowsTrough => LivestockUtil.BabySettings == null || entity.WatchedAttributes.GetBool(KnowsTroughAttr);

    public float Nourished => entity.WatchedAttributes.GetFloat(NourishedAttr, 1);

    NursingState State => (NursingState)entity.WatchedAttributes.GetInt(StateAttr);

    public override void OnEntitySpawn()
    {
        base.OnEntitySpawn();
        if (entity.World.Side != EnumAppSide.Server) return;

        // Called while the mother still stands exactly where the baby appeared.
        if (entity.Attributes.GetString("origin") == VanillaOrigin && FindFemale(1) is { } mother)
        {
            entity.WatchedAttributes.SetLong(MotherIdAttr, mother.EntityId);
        }
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        base.OnEntityDespawn(despawn);
        if (entity.World.Side == EnumAppSide.Server && entity.Alive) LivestockUtil.ReleaseRegen(entity);
    }

    /// <summary>The nearest living adult female of this species within the range.</summary>
    Entity? FindFemale(float range) =>
        entity.World.GetNearestEntity(entity.Pos.XYZ, range, 2, e =>
            e != entity && e.Alive && IsFemale(e)
            && e.GetBehavior<EntityBehaviorLivestockAge>() is { IsBaby: false } age && age.Species == species);

    // Vanilla ends the code with the gender ("sheep-bighorn-adult-female"); Fauna of the Stone Age puts
    // it in the middle ("bovinae-adult-female-bospriscus"), so the "gender" variant is checked too.
    static bool IsFemale(Entity e) =>
        e.Code.Path.EndsWith("-female")
        || e.Properties.Variant != null && e.Properties.Variant.TryGetValue("gender", out var gender) && gender == "female";

    public override void OnGameTick(float deltaTime)
    {
        if (entity.World.Side != EnumAppSide.Server || !entity.Alive) return;

        accum += deltaTime;
        if (accum < CheckIntervalSeconds) return;
        accum = 0;

        var settings = LivestockUtil.BabySettings;
        if (settings == null)
        {
            LivestockUtil.SetRegenBlocked(entity, "nursing", false);
            return;
        }

        // Checked often so the info text stays current; nourishment changes hourly.
        var mother = FindMother(settings);
        double milk = mother == null ? 0 : MilkQuality(mother, settings);
        var state = mother != null ? (milk < UnwellMilk ? NursingState.MotherUnwell : NursingState.Nursing)
            : entity.WatchedAttributes.GetBool(OrphanAttr) ? NursingState.Orphan : NursingState.MotherAway;
        if (state != State) entity.WatchedAttributes.SetInt(StateAttr, (int)state);

        var attrs = entity.WatchedAttributes;
        double nowHours = entity.World.Calendar.TotalHours;
        if (!attrs.HasAttribute(LastUpdateAttr))
        {
            attrs.SetDouble(LastUpdateAttr, nowHours);
            attrs.SetDouble(LastSaturationAttr, Saturation);
            return;
        }

        double hours = Math.Min(nowHours - attrs.GetDouble(LastUpdateAttr), MaxCatchUpHours);
        if (hours < 1) return;
        attrs.SetDouble(LastUpdateAttr, nowHours);
        if (!LivestockUtil.ShouldSimulate(entity)) return;

        if (mother != null)
        {
            double withMother = attrs.GetDouble(WithMotherHoursAttr) + hours;
            attrs.SetDouble(WithMotherHoursAttr, withMother);
            if (withMother >= settings.LearnTroughWithMotherDays * 24) attrs.SetBool(KnowsTroughAttr, true);
        }
        UpdateNourishment(settings, hours, mother, milk);
        if (attrs.GetBool(OrphanAttr)) UpdateAdoption(settings, hours);
        if (mother?.GetBehavior<EntityBehaviorLivestockHygiene>() is { IsSick: true }
            && LivestockUtil.Roll(entity, settings.SickMotherContagionPerDay, hours))
        {
            entity.GetBehavior<EntityBehaviorLivestockHygiene>()?.Infect();
        }
        ApplyEffects(settings, hours);
    }

    /// <summary>
    /// The mother if she is alive and close enough to suckle from. Notices when she has died, and lets
    /// a baby without a known mother (wild or placed) take the nearest female.
    /// </summary>
    Entity? FindMother(BabySettings settings)
    {
        var attrs = entity.WatchedAttributes;
        if (attrs.GetBool(OrphanAttr)) return null;

        if (!attrs.HasAttribute(MotherIdAttr))
        {
            var female = FindFemale(settings.NursingDistance);
            if (female == null) return null;
            attrs.SetLong(MotherIdAttr, female.EntityId);
            return female;
        }

        // Null if she is unloaded or her carcass is gone; then she just counts as away.
        var mother = entity.World.GetEntityById(attrs.GetLong(MotherIdAttr));
        if (mother == null) return null;
        if (!mother.Alive)
        {
            MakeOrphan(entity, mother.EntityId);
            return null;
        }
        return mother.Pos.SquareDistanceTo(entity.Pos) <= settings.NursingDistance * settings.NursingDistance ? mother : null;
    }

    /// <summary>The mother remembered at birth (or adopted), if she is still around; for the bedding.</summary>
    public static Entity? MotherOf(Entity baby) =>
        baby.WatchedAttributes.HasAttribute(MotherIdAttr) ? baby.World.GetEntityById(baby.WatchedAttributes.GetLong(MotherIdAttr)) : null;

    /// <summary>How good the mother's milk is, from 0 (none) to 1 (healthy mother).</summary>
    static double MilkQuality(Entity mother, BabySettings settings)
    {
        var hygiene = mother.GetBehavior<EntityBehaviorLivestockHygiene>();
        if (hygiene?.IsCollapsed == true) return 0;

        double milk = 1;
        if (hygiene?.IsSick == true) milk *= settings.SickMotherMilk;
        // A little thirst doesn't matter; a parched mother has no milk.
        float thirst = mother.GetBehavior<EntityBehaviorLivestockThirst>()?.Thirst ?? 0;
        milk *= 1 - Math.Clamp((thirst - 0.25) / 0.7, 0, 1);
        float stress = mother.GetBehavior<EntityBehaviorLivestockShelter>()?.Stress ?? 0;
        milk *= 1 - stress * settings.StressedMotherMilkLoss;
        return Math.Clamp(milk, 0, 1);
    }

    float Saturation => entity.WatchedAttributes.GetTreeAttribute("hunger")?.GetFloat("saturation") ?? 0;

    void UpdateNourishment(BabySettings settings, double hours, Entity? mother, double milk)
    {
        double nourished = Nourished;
        if (mother != null)
        {
            // Moves towards the milk quality; after NourishAdaptHours about 63% of the way.
            nourished += (milk - nourished) * (1 - Math.Exp(-hours / settings.NourishAdaptHours));
        }
        else
        {
            nourished -= settings.HungerPerDay * hours / 24;
        }

        // Food eaten at a trough since the last check (vanilla adds up the portions as "saturation").
        float saturation = Saturation;
        double eaten = saturation - entity.WatchedAttributes.GetDouble(LastSaturationAttr, saturation);
        if (eaten > 0) nourished += eaten * settings.NourishmentPerPortion;
        entity.WatchedAttributes.SetDouble(LastSaturationAttr, saturation);

        entity.WatchedAttributes.SetFloat(NourishedAttr, (float)Math.Clamp(nourished, 0, 1));
    }

    /// <summary>Whether the baby would take milk or food by hand now: it is not suckling and still hungry.</summary>
    public bool WantsHandFeeding => entity.Alive && State != NursingState.Nursing && Nourished < FullNourished;

    /// <summary>Why the baby turns down food by hand right now (a lang key), or null if it would eat.</summary>
    public string? HandFeedRefusal =>
        !entity.Alive ? null
        : State == NursingState.Nursing ? "livestockwelfare:handfeed-suckling"
        : Nourished >= FullNourished ? "livestockwelfare:handfeed-full"
        : null;

    static bool IsMilk(ItemStack stack) =>
        stack.Collectible is BlockLiquidContainerBase container
        && container.GetContent(stack)?.Collectible.Code is { Domain: "game", Path: "milkportion" };

    /// <summary>Milk in a container, or one of the foods this animal eats from a trough.</summary>
    public bool CanHandFeedWith(ItemStack? stack) =>
        stack != null && (IsMilk(stack) || (stack.Collectible is not BlockLiquidContainerBase && diet?.Matches(stack) == true));

    long lastHandFedMs = long.MinValue / 2;

    /// <summary>
    /// Feeds the baby from the player's hand (server side): takes some milk or one food item and adds
    /// nourishment. Being fed this way a few times teaches it to eat from a trough.
    /// </summary>
    public void HandFeed(ItemSlot slot, EntityAgent byEntity)
    {
        var settings = LivestockUtil.BabySettings;
        if (settings == null || !WantsHandFeeding || !CanHandFeedWith(slot.Itemstack)) return;
        // The game may end one held use twice (when the item says it is done, and again when the
        // player lets go): one feeding, not two.
        long now = entity.World.ElapsedMilliseconds;
        if (now - lastHandFedMs < 1000) return;
        lastHandFedMs = now;

        bool creative = (byEntity as EntityPlayer)?.Player?.WorldData.CurrentGameMode == EnumGameMode.Creative;
        double nourishment;
        if (slot.Itemstack!.Collectible is BlockLiquidContainerBase container)
        {
            double litres = Math.Min(container.GetCurrentLitres(slot.Itemstack), settings.HandFeedMilkLitres);
            if (litres <= 0) return;
            if (!creative)
            {
                container.SplitStackAndPerformAction(byEntity, slot, stack => container.TryTakeLiquid(stack, (float)litres)?.StackSize ?? 0);
                slot.MarkDirty();
            }
            nourishment = settings.HandFeedMilkNourishment * litres / settings.HandFeedMilkLitres;
            entity.World.PlaySoundAt(DrinkSound, entity, null, randomizePitch: true, range: 12);
        }
        else
        {
            // It takes the food from the hand and chews it, holding it in its mouth meanwhile.
            entity.GetBehavior<EntityBehaviorLivestockMouth>()?.Hold(slot.Itemstack, ChewSeconds);
            entity.GetBehavior<EntityBehaviorLivestockHygiene>()?.HoldStill(ChewSeconds, "eat");
            if (!creative)
            {
                slot.TakeOut(1);
                slot.MarkDirty();
            }
            nourishment = settings.HandFeedFoodNourishment;
            entity.World.PlaySoundAt(EatSound, entity, null, randomizePitch: true, range: 12);
        }

        var attrs = entity.WatchedAttributes;
        float before = Nourished;
        attrs.SetFloat(NourishedAttr, (float)Math.Clamp(before + nourishment, 0, 1));
        int fed = attrs.GetInt(HandFedAttr) + 1;
        attrs.SetInt(HandFedAttr, fed);
        bool knew = attrs.GetBool(KnowsTroughAttr);
        if (fed >= settings.HandFeedingsToLearnTrough) attrs.SetBool(KnowsTroughAttr, true);
        bool raised = RaiseOrphan(settings);

        // Tells the player it worked and how far the baby is from learning the trough.
        if ((byEntity as EntityPlayer)?.Player is IServerPlayer player)
        {
            string lang = player.LanguageCode;
            string message = LivestockUtil.Translate(lang, "livestockwelfare:handfed", entity.GetName(),
                (int)Math.Round(before * 100), (int)Math.Round(Nourished * 100));
            if (!knew)
            {
                int left = settings.HandFeedingsToLearnTrough - fed;
                message += " " + (left <= 0
                    ? LivestockUtil.Translate(lang, "livestockwelfare:handfed-learned")
                    : LivestockUtil.Translate(lang, "livestockwelfare:handfed-left", left));
            }
            if (raised) message += " " + LivestockUtil.Translate(lang, "livestockwelfare:handfed-raised");
            player.SendMessage(GlobalConstants.GeneralChatGroup, message, EnumChatType.Notification);
        }
        entity.World.Logger.Debug("[livestockwelfare] {0} #{1} fed by hand ({2} times), nourished {3:0.00}",
            entity.Code.Path, entity.EntityId, fed, Nourished);
    }

    /// <summary>
    /// Fed by hand, an orphan stops grieving, and a wild one is raised as the player's own: it no longer
    /// runs from people and can be led on a rope. True if it was wild until now.
    /// </summary>
    bool RaiseOrphan(BabySettings settings)
    {
        var attrs = entity.WatchedAttributes;
        if (!attrs.GetBool(OrphanAttr)) return false;
        attrs.SetBool(GriefOverAttr, true);
        attrs.SetInt(GrievingAttr, 0);
        if (settings.HandRaisedGeneration <= 0 || attrs.GetInt("generation") >= settings.HandRaisedGeneration) return false;
        attrs.SetInt("generation", settings.HandRaisedGeneration);
        entity.World.Logger.Debug("[livestockwelfare] orphan {0} #{1} raised by hand, generation {2}", entity.Code.Path, entity.EntityId, settings.HandRaisedGeneration);
        return true;
    }

    /// <summary>
    /// A female of its kind may take an orphan in once it has kept near her for a while
    /// (BabySettings.FosterAfterDays), with a daily chance (FosterChancePerDay): as in real life many
    /// turn a strange baby away. Not while it still grieves by its mother's body, and not a sick one.
    /// Public for the self-test.
    /// </summary>
    public void UpdateAdoption(BabySettings settings, double hours)
    {
        var attrs = entity.WatchedAttributes;
        if (!attrs.GetBool(OrphanAttr) || settings.FosterChancePerDay <= 0 || GrievedMotherId(entity) != 0) return;

        var female = FindFemale(settings.NursingDistance);
        if (female == null || female.GetBehavior<EntityBehaviorLivestockHygiene>() is { IsSick: true } or { IsCollapsed: true })
        {
            attrs.RemoveAttribute(FosterIdAttr);
            attrs.RemoveAttribute(FosterHoursAttr);
            return;
        }
        // Time counts with one female: with another the getting used to each other starts over.
        double together = attrs.GetLong(FosterIdAttr) == female.EntityId ? attrs.GetDouble(FosterHoursAttr) + hours : hours;
        attrs.SetLong(FosterIdAttr, female.EntityId);
        attrs.SetDouble(FosterHoursAttr, together);
        if (together < settings.FosterAfterDays * 24 || !LivestockUtil.Roll(entity, settings.FosterChancePerDay, hours)) return;
        Adopt(entity, female);
    }

    /// <summary>The female takes the orphan in as her own: it suckles from her and follows her.</summary>
    public static void Adopt(Entity baby, Entity female)
    {
        var attrs = baby.WatchedAttributes;
        attrs.SetBool(OrphanAttr, false);
        attrs.SetBool(FosterAttr, true);
        attrs.SetLong(MotherIdAttr, female.EntityId);
        attrs.RemoveAttribute(FosterIdAttr);
        attrs.RemoveAttribute(FosterHoursAttr);
        attrs.SetInt(GrievingAttr, 0);
        attrs.SetInt(StateAttr, (int)NursingState.Nursing);
        baby.World.Logger.Debug("[livestockwelfare] orphan {0} #{1} adopted by #{2}", baby.Code.Path, baby.EntityId, female.EntityId);
    }

    void ApplyEffects(BabySettings settings, double hours)
    {
        float nourished = Nourished;

        // Poorly fed babies grow more slowly: push vanilla's growth timer forward, fully at 0 nourishment.
        if (nourished < settings.SlowGrowthBelow && entity.WatchedAttributes.GetTreeAttribute(VanillaGrowTree) is { } grow)
        {
            double delayHours = hours * (1 - nourished / settings.SlowGrowthBelow);
            grow.SetDouble(VanillaGrowStart, grow.GetDouble(VanillaGrowStart) + delayHours);
            entity.WatchedAttributes.MarkPathDirty(VanillaGrowTree);
        }

        // Like thirst and the weather, hunger only harms kept babies: a wild one that has lost its
        // herd's mother out of reach (or whose mother is not loaded) must not starve in the wild.
        bool harmed = nourished < settings.HarmBelow && LivestockUtil.IsKept(entity);
        LivestockUtil.SetRegenBlocked(entity, "nursing", harmed);
        if (!harmed) return;

        var health = entity.GetBehavior<EntityBehaviorHealth>();
        if (health == null) return;

        LivestockUtil.Harm(entity, health, settings.HarmPerDay * hours / 24, LivestockUtil.MalnutritionDeathCause, $"malnutrition (nourished {nourished:0.00})");
    }

    /// <summary>Nursing status for the info text and chat, e.g. "Nourished: 80% (suckling from its mother)".</summary>
    /// <param name="langCode">Language to use, or null for the local game language.</param>
    public string StatusText(string? langCode = null)
    {
        string key = State switch
        {
            NursingState.MotherUnwell => "livestockwelfare:nursing-unwell",
            NursingState.MotherAway => "livestockwelfare:nursing-away",
            NursingState.Orphan when !entity.WatchedAttributes.GetBool(KnowsTroughAttr) => "livestockwelfare:nursing-orphan-handfeed",
            NursingState.Orphan => "livestockwelfare:nursing-orphan",
            _ when entity.WatchedAttributes.GetBool(FosterAttr) => "livestockwelfare:nursing-foster",
            _ => "livestockwelfare:nursing-well"
        };
        string text = LivestockUtil.Translate(langCode, "livestockwelfare:nourished-percent", (int)Math.Round(Nourished * 100))
            + " (" + LivestockUtil.Translate(langCode, key) + ")";
        return (AiTaskLivestockFollowMother.Grief)entity.WatchedAttributes.GetInt(GrievingAttr) switch
        {
            AiTaskLivestockFollowMother.Grief.ByBody => text + "\n" + LivestockUtil.Translate(langCode, "livestockwelfare:nursing-grieving"),
            AiTaskLivestockFollowMother.Grief.FollowsCarrier => text + "\n" + LivestockUtil.Translate(langCode, "livestockwelfare:nursing-following-body"),
            AiTaskLivestockFollowMother.Grief.WaitsWhereLastSeen => text + "\n" + LivestockUtil.Translate(langCode, "livestockwelfare:nursing-waiting"),
            _ => text,
        };
    }

    public override void GetInfoText(StringBuilder infotext)
    {
        if (entity.Alive) infotext.AppendLine(StatusText());
    }

    public override WorldInteraction[]? GetInteractionHelp(IClientWorldAccessor world, EntitySelection es, IClientPlayer player, ref EnumHandling handled)
    {
        if (!WantsHandFeeding) return base.GetInteractionHelp(world, es, player, ref handled);
        return new[]
        {
            new WorldInteraction
            {
                ActionLangCode = "livestockwelfare:interact-handfeed",
                MouseButton = EnumMouseButton.Right,
                HotKeyCode = "shift"
            }
        };
    }
}
