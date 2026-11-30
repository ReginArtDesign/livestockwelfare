using System;
using System.Collections.Generic;

namespace livestockwelfare;

/// <summary>
/// Server-side settings, stored in ModConfig/livestockwelfare.json.
/// Ages are in in-game years, so they scale with the world's month length.
/// </summary>
public class LivestockWelfareConfig
{
    public const string FileName = "livestockwelfare.json";

    /// <summary>Animals count as old after this fraction of their lifespan.</summary>
    public double OldAgeFraction { get; set; } = 0.75;

    /// <summary>Old females can no longer get pregnant.</summary>
    public bool OldAnimalsInfertile { get; set; } = true;

    /// <summary>
    /// Old animals look old: their coat turns grey and faded in 3 steps, from the start of old age
    /// to the end of their life.
    /// </summary>
    public bool OldAnimalsLookOld { get; set; } = true;

    /// <summary>Animals die when they reach the end of their lifespan.</summary>
    public bool DieOfOldAge { get; set; } = true;

    /// <summary>
    /// Lifespan per species. The key is the "species" set in the entity patch.
    /// Each animal gets a random lifespan between min and max when it is first seen.
    /// </summary>
    public Dictionary<string, SpeciesAging> Species { get; set; } = new()
    {
        // Shorter than real life on purpose: with the default 9-day months an in-game year
        // is ~86 real hours, so realistic lifespans would never be reached in most worlds.
        ["sheep"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["goat"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["pig"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 4 },
        ["chicken"] = new SpeciesAging { LifespanYearsMin = 2, LifespanYearsMax = 3 },
        ["dog"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 7 },
        // Other mods' animals (patches/othermods).
        ["giantboar"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["greathorn"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["giantredriver"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["cow"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 8 },
        // Fauna of the Stone Age (patches/othermods/fotsa.json). Elephant calves take most of a
        // game year to grow up and their pregnancy is longer than that, so they live longest.
        ["cattle"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 8 },
        ["bison"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 8 },
        ["waterbuffalo"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 8 },
        ["dwarfbuffalo"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["capebuffalo"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["antelope"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["elephant"] = new SpeciesAging { LifespanYearsMin = 10, LifespanYearsMax = 14 },
        ["mammoth"] = new SpeciesAging { LifespanYearsMin = 10, LifespanYearsMax = 14 },
        ["giantdeer"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 7 },
        // Rideable animals: vanilla elk (patches/elk.json) and Feverstone Wilds horses, donkeys
        // and bison (patches/othermods/feverstonewilds.json). Donkeys outlive horses.
        ["elk"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 7 },
        ["horse"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["donkey"] = new SpeciesAging { LifespanYearsMin = 7, LifespanYearsMax = 10 },
        // Fauna of the Stone Age predators and small mammals (patches/othermods/fotsa-predators.json),
        // kept as pets with Tamables: FOTSA.
        ["bigcat"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["cavelion"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["snowleopard"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["cloudedleopard"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 8 },
        ["sabertooth"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["lynx"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 7 },
        ["caracal"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 7 },
        ["wolf"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 7 },
        ["jackal"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["smallcanid"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["fox"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["arcticfox"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["desertfox"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["civet"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["pangolin"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        // Fauna of the Stone Age birds of New Zealand (patches/othermods/fotsa-birds.json).
        ["giantmoa"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
        ["moa"] = new SpeciesAging { LifespanYearsMin = 5, LifespanYearsMax = 8 },
        ["adzebill"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["kiwi"] = new SpeciesAging { LifespanYearsMin = 4, LifespanYearsMax = 6 },
        ["duck"] = new SpeciesAging { LifespanYearsMin = 2, LifespanYearsMax = 4 },
        ["goose"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["rail"] = new SpeciesAging { LifespanYearsMin = 3, LifespanYearsMax = 5 },
        ["kakapo"] = new SpeciesAging { LifespanYearsMin = 6, LifespanYearsMax = 9 },
    };

    public HygieneSettings Hygiene { get; set; } = new();

    public MedicineSettings Medicine { get; set; } = new();

    public WeatherSettings Weather { get; set; } = new();

    public ThirstSettings Thirst { get; set; } = new();

    public BabySettings Babies { get; set; } = new();

    public SafetySettings Safety { get; set; } = new();

    public DogSettings Dogs { get; set; } = new();

    public TreatSettings Treats { get; set; } = new();

    public BreedingSettings Breeding { get; set; } = new();

    public ScatteredGrainSettings ScatteredGrain { get; set; } = new();

    public CarcassSettings Carcasses { get; set; } = new();

    public RidingSettings Riding { get; set; } = new();

    public void Sanitize()
    {
        if (OldAgeFraction is < 0.1 or > 1) OldAgeFraction = 0.75;
        foreach (var aging in Species.Values)
        {
            if (aging.LifespanYearsMin < 0.1) aging.LifespanYearsMin = 0.1;
            if (aging.LifespanYearsMax < aging.LifespanYearsMin) aging.LifespanYearsMax = aging.LifespanYearsMin;
        }
        Hygiene.Sanitize();
        Medicine ??= new();
        Medicine.Sanitize();
        Weather.Sanitize();
        Thirst.Sanitize();
        Babies ??= new();
        Babies.Sanitize();
        Safety.Sanitize();
        Dogs ??= new();
        Dogs.Sanitize();
        Treats ??= new();
        Treats.Sanitize();
        Breeding ??= new();
        Breeding.Sanitize();
        ScatteredGrain ??= new();
        ScatteredGrain.Sanitize();
        Carcasses ??= new();
        Carcasses.Sanitize();
        Riding ??= new();
        Riding.Sanitize();
    }
}

/// <summary>
/// How often animals breed and how fast their young grow up, per species (the key is the "species"
/// set in the entity patch, so other mods' animals covered by this mod can be added too). Off by
/// default, because other mods may change these values as well; when on, it overrides them.
/// Takes effect after a restart, for existing animals too. A value left out (null) keeps the
/// game's own one. For hens, "breeding" means laying an egg.
/// </summary>
public class BreedingSettings
{
    /// <summary>Switches the per-species values below on. The straw bedding rules work on their own.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Kept animals only mate on clean straw bedding under a roof: the ewe and the ram walk there and
    /// lie down together for a while. A pregnant female then spends her pregnancy on the bedding,
    /// leaving only to eat and drink, and gives birth there, which soils it. Wild animals and hens
    /// (they lay eggs) are not affected.
    /// </summary>
    public bool RequireBedding { get; set; } = true;

    /// <summary>How far (in blocks) animals look for bedding.</summary>
    public int BeddingRadius { get; set; } = 16;

    /// <summary>How long (real seconds) the pair lies together on the bedding before she can get pregnant.</summary>
    public float MatingSeconds { get; set; } = 15;

    /// <summary>
    /// After giving birth on the bedding, the mother stays there with her young this many in-game
    /// days, nursing them, and goes out only to eat and drink. The newborns lie next to her. 0: off.
    /// </summary>
    public double NewbornDays { get; set; } = 1;

    /// <summary>Blocks that count as clean bedding (wildcards allowed).</summary>
    public string[] BeddingBlockCodes { get; set; } = { "livestockwelfare:strawbedding-clean" };

    /// <summary>
    /// Only with Feed or Fallow installed: in vanilla a pregnant female, or a hen that has nowhere to
    /// lay, never goes to the trough, and Feed or Fallow then lets her starve. After this many hours
    /// without a meal she goes to eat anyway (Feed or Fallow starts hurting at 72). 0: off.
    /// </summary>
    public double HungryEatAfterHours { get; set; } = 24;

    // Pre-filled with the game's own values, so they are easy to change.
    public Dictionary<string, SpeciesBreeding> Species { get; set; } = new()
    {
        ["sheep"] = new SpeciesBreeding { PortionsToBreed = 10, PregnancyDays = 20, RestDaysMin = 4, RestDaysMax = 11, GrowUpDays = 14 },
        ["goat"] = new SpeciesBreeding { PortionsToBreed = 10, PregnancyDays = 20, RestDaysMin = 4, RestDaysMax = 11, GrowUpDays = 14 },
        ["pig"] = new SpeciesBreeding { PortionsToBreed = 10, PregnancyDays = 25, RestDaysMin = 6, RestDaysMax = 11, GrowUpDays = 7 },
        // Chick (128 h) and young hen (72 h) together; young roosters take a few hours longer.
        ["chicken"] = new SpeciesBreeding { PortionsToBreed = 4, RestDaysMin = 0, RestDaysMax = 3, GrowUpDays = 8.3 },
    };

    public void Sanitize()
    {
        BeddingRadius = Math.Clamp(BeddingRadius, 2, 32);
        MatingSeconds = Math.Clamp(MatingSeconds, 1, 300);
        NewbornDays = Math.Clamp(NewbornDays, 0, 10);
        HungryEatAfterHours = Math.Clamp(HungryEatAfterHours, 0, 1000);
        BeddingBlockCodes ??= Array.Empty<string>();
        Species ??= new();
        foreach (var breeding in Species.Values)
        {
            if (breeding == null) continue;
            if (breeding.PortionsToBreed < 0) breeding.PortionsToBreed = 0;
            if (breeding.PregnancyDays < 0) breeding.PregnancyDays = 0;
            if (breeding.RestDaysMin < 0) breeding.RestDaysMin = 0;
            if (breeding.RestDaysMax < breeding.RestDaysMin) breeding.RestDaysMax = breeding.RestDaysMin;
            if (breeding.GrowUpDays < 0.1) breeding.GrowUpDays = 0.1;
        }
    }
}

public class SpeciesBreeding
{
    /// <summary>Portions a female must eat (from a trough or by hand) before she can get pregnant or lay an egg.</summary>
    public double? PortionsToBreed { get; set; }
    /// <summary>In-game days from mating to birth (not used for hens).</summary>
    public double? PregnancyDays { get; set; }
    /// <summary>In-game days of rest after a birth or an egg before the next one, picked at random in this range.</summary>
    public double? RestDaysMin { get; set; }
    public double? RestDaysMax { get; set; }
    /// <summary>In-game days from birth or hatching until a well-fed young is grown up (all stages together). Poorly fed young take longer (see Babies.SlowGrowthBelow).</summary>
    public double? GrowUpDays { get; set; }
}

/// <summary>
/// Lambs, kids, piglets and chicks. They never get dirty (their mother keeps them clean) and don't
/// need water, but they feel the weather more than adults and can fall sick. Lambs, kids and piglets
/// suckle from their mother: the healthier she is, the better fed they are. Orphans and babies of
/// unwell mothers can be fed at a trough. Chicks hatch from eggs, so they have no mother.
/// </summary>
public class BabySettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>A baby suckles while its mother is within this many blocks.</summary>
    public int NursingDistance { get; set; } = 10;
    /// <summary>How quickly a suckling baby's nourishment follows the mother's milk, in in-game hours.</summary>
    public double NourishAdaptHours { get; set; } = 6;
    /// <summary>Nourishment lost per in-game day while the baby cannot suckle (1.0 = fully fed).</summary>
    public double HungerPerDay { get; set; } = 0.6;
    /// <summary>Nourishment gained per portion of food eaten at a trough.</summary>
    public double NourishmentPerPortion { get; set; } = 0.25;

    /// <summary>
    /// A newborn does not know how to eat from a trough yet. It learns by spending this many days with
    /// its mother, or by being fed by hand (sneak + right click with milk or its food) this many times.
    /// </summary>
    public double LearnTroughWithMotherDays { get; set; } = 2;
    public int HandFeedingsToLearnTrough { get; set; } = 3;
    /// <summary>Milk (litres) taken from the container per hand feeding, and the nourishment it gives.</summary>
    public double HandFeedMilkLitres { get; set; } = 0.5;
    public double HandFeedMilkNourishment { get; set; } = 0.35;
    /// <summary>Nourishment from one food item (e.g. grain) given by hand.</summary>
    public double HandFeedFoodNourishment { get; set; } = 0.2;

    /// <summary>
    /// A baby goes after its own mother when it is further than this many blocks from her side, so it
    /// keeps close to her and follows her about. 0: only vanilla's looser staying near the females.
    /// </summary>
    public double StayWithMotherDistance { get; set; } = 3;

    /// <summary>
    /// For this many in-game days an orphan stays by its dead mother's body, and follows the player
    /// carrying it (a Butchering mod body); meanwhile it doesn't run from players. 0 turns it off.
    /// </summary>
    public double OrphanGrievingDays { get; set; } = 2;
    /// <summary>How far away (blocks) an orphan still finds its mother's body or the player carrying it.</summary>
    public int OrphanFollowRange { get; set; } = 32;
    /// <summary>
    /// A wild orphan fed by hand gets at least this generation, as if raised by the player: 2 can be
    /// led on a rope, 3 no longer runs from people (vanilla lambs and piglets). 0: no change.
    /// </summary>
    public int HandRaisedGeneration { get; set; } = 3;
    /// <summary>
    /// After this many in-game days near the same female of its kind (within NursingDistance), an
    /// orphan may be fostered by her: each day after that she takes it in with this chance. Many
    /// females turn a strange baby away, so it may take a while. 0 turns fostering off.
    /// </summary>
    public double FosterAfterDays { get; set; } = 2;
    public double FosterChancePerDay { get; set; } = 0.25;

    /// <summary>A sick mother gives this much milk compared to a healthy one.</summary>
    public double SickMotherMilk { get; set; } = 0.5;
    /// <summary>A mother at 100% weather stress gives this much less milk.</summary>
    public double StressedMotherMilkLoss { get; set; } = 0.5;
    /// <summary>Daily chance that a suckling baby catches its sick mother's illness.</summary>
    public double SickMotherContagionPerDay { get; set; } = 0.3;

    /// <summary>Below this nourishment the baby grows more slowly (not at all at 0).</summary>
    public double SlowGrowthBelow { get; set; } = 0.5;
    /// <summary>Below this nourishment the baby stops healing and slowly loses health.</summary>
    public double HarmBelow { get; set; } = 0.15;
    public double HarmPerDay { get; set; } = 2;

    /// <summary>Babies feel the cold this many degrees (°C) sooner than adults of their species.</summary>
    public double ColdSensitivityC { get; set; } = 5;
    /// <summary>Babies suffer in the hot sun this many degrees (°C) sooner than adults.</summary>
    public double HeatSensitivityC { get; set; } = 2;

    public void Sanitize()
    {
        NursingDistance = Math.Clamp(NursingDistance, 2, 32);
        if (NourishAdaptHours < 1) NourishAdaptHours = 1;
        if (HungerPerDay < 0) HungerPerDay = 0;
        if (NourishmentPerPortion < 0) NourishmentPerPortion = 0;
        if (LearnTroughWithMotherDays < 0) LearnTroughWithMotherDays = 0;
        if (HandFeedingsToLearnTrough < 0) HandFeedingsToLearnTrough = 0;
        HandFeedMilkLitres = Math.Clamp(HandFeedMilkLitres, 0.1, 10);
        HandFeedMilkNourishment = Math.Clamp(HandFeedMilkNourishment, 0, 1);
        HandFeedFoodNourishment = Math.Clamp(HandFeedFoodNourishment, 0, 1);
        StayWithMotherDistance = Math.Clamp(StayWithMotherDistance, 0, 16);
        OrphanGrievingDays = Math.Clamp(OrphanGrievingDays, 0, 30);
        OrphanFollowRange = Math.Clamp(OrphanFollowRange, 4, 64);
        HandRaisedGeneration = Math.Clamp(HandRaisedGeneration, 0, 10);
        FosterAfterDays = Math.Clamp(FosterAfterDays, 0, 30);
        FosterChancePerDay = Math.Clamp(FosterChancePerDay, 0, 1);
        SickMotherMilk = Math.Clamp(SickMotherMilk, 0, 1);
        StressedMotherMilkLoss = Math.Clamp(StressedMotherMilkLoss, 0, 1);
        SickMotherContagionPerDay = Math.Clamp(SickMotherContagionPerDay, 0, 1);
        SlowGrowthBelow = Math.Clamp(SlowGrowthBelow, 0, 1);
        HarmBelow = Math.Clamp(HarmBelow, 0, 1);
        if (HarmPerDay < 0) HarmPerDay = 0;
    }
}

/// <summary>
/// Rain, snow, cold and strong sun stress animals that have no shelter. A roof keeps off rain,
/// snow and sun; a closed room (no open exits) also keeps out the cold. Stress makes animals
/// sick more easily, stops breeding and, when severe, slowly hurts them.
/// </summary>
public class WeatherSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>Stress while standing in rain (scaled by how hard it rains).</summary>
    public double RainStress { get; set; } = 0.35;
    /// <summary>Stress while standing in snowfall (scaled by how hard it snows).</summary>
    public double SnowStress { get; set; } = 0.45;
    /// <summary>Stress per degree below the species' cold limit, outside a closed room.</summary>
    public double ColdStressPerDegree { get; set; } = 0.05;
    /// <summary>Under a roof but not in a closed room, cold stress is multiplied by this.</summary>
    public double RoofColdFactor { get; set; } = 0.5;
    /// <summary>Stress per degree above the species' heat limit, in direct daytime sun.</summary>
    public double HeatStressPerDegree { get; set; } = 0.06;

    /// <summary>
    /// In the hot sun, animals this stressed are listless: now and then they lie down for a while.
    /// Above 1 turns it off.
    /// </summary>
    public double HeatListlessAboveStress { get; set; } = 0.25;
    /// <summary>Chance per check (every 5 seconds) that a listless animal lies down for 20-60 seconds.</summary>
    public double HeatLieDownChance { get; set; } = 0.05;
    /// <summary>In the hot sun animals lose their appetite: they don't go to the trough until it is cooler or they are in the shade.</summary>
    public bool HeatLossOfAppetite { get; set; } = true;

    /// <summary>
    /// At night, kept animals (see Hygiene.MuckMinGeneration) with no roof over them have no safe
    /// place to sleep: stress this much (like rain). Wild animals don't mind. 0 turns it off.
    /// </summary>
    public double SleepOutsideStress { get; set; } = 0.3;

    /// <summary>How quickly stress follows the weather, in in-game hours.</summary>
    public double StressAdaptHours { get; set; } = 12;

    /// <summary>
    /// How much weather stress counts towards falling sick, compared to filth: the daily sickness
    /// chance scales with filth² + (stress × this)². 1 = stress is as bad as dirt.
    /// </summary>
    public double SicknessWeight { get; set; } = 1;
    /// <summary>Animals this stressed do not breed.</summary>
    public double NoBreedingAboveStress { get; set; } = 0.5;
    /// <summary>Animals this stressed stop healing and slowly lose health.</summary>
    public double HarmAboveStress { get; set; } = 0.8;
    public double HarmPerDay { get; set; } = 2;

    /// <summary>In bad weather, animals in the open walk to the nearest spot under a roof.</summary>
    public bool SeekShelter { get; set; } = true;
    /// <summary>How far (blocks) animals look for a roof. Large enough for big paddocks with the barn at one end.</summary>
    public int SeekShelterRadius { get; set; } = 24;
    /// <summary>At night animals also go under the roof and sleep there until morning.</summary>
    public bool SleepUnderRoof { get; set; } = true;
    /// <summary>
    /// Sheltering from bad weather, animals wait to go out to the trough until this many in-game
    /// hours after their last meal; then food comes first, and they come back under the roof after.
    /// </summary>
    public double ShelterYieldsHoursWithoutFood { get; set; } = 4;
    /// <summary>The same for water: sheltering animals go out to drink above this thirst.</summary>
    public double ShelterYieldsAboveThirst { get; set; } = 0.35;

    /// <summary>Stress removed by petting (right click with an empty hand).</summary>
    public double PetStressReduction { get; set; } = 0.2;
    /// <summary>An animal can be petted once per this many in-game hours.</summary>
    public double PetCooldownHours { get; set; } = 2;

    /// <summary>Temperatures (°C) each species copes with; "default" is used for others.</summary>
    public Dictionary<string, WeatherTolerance> Species { get; set; } = new()
    {
        // Wool and thick coats handle cold well; pigs and chickens much less.
        ["default"] = new WeatherTolerance { ColdBelowC = -2, HotAboveC = 30 },
        ["sheep"] = new WeatherTolerance { ColdBelowC = -10, HotAboveC = 27 },
        ["goat"] = new WeatherTolerance { ColdBelowC = -6, HotAboveC = 32 },
        ["pig"] = new WeatherTolerance { ColdBelowC = 2, HotAboveC = 26 },
        ["chicken"] = new WeatherTolerance { ColdBelowC = 0, HotAboveC = 30 },
        ["dog"] = new WeatherTolerance { ColdBelowC = -12, HotAboveC = 28 },
        // Giant boars have a thick bristly coat, great bighorns live in the mountains, and giant
        // red river hogs come from the warm south.
        ["giantboar"] = new WeatherTolerance { ColdBelowC = -8, HotAboveC = 27 },
        ["greathorn"] = new WeatherTolerance { ColdBelowC = -15, HotAboveC = 25 },
        ["giantredriver"] = new WeatherTolerance { ColdBelowC = 6, HotAboveC = 33 },
        // Cattle cope well with cold but suffer in the heat.
        ["cow"] = new WeatherTolerance { ColdBelowC = -15, HotAboveC = 26 },
        // Fauna of the Stone Age: steppe bison, woolly mammoths and giant deer lived through ice
        // ages; buffaloes, antelopes and elephants come from warm lands.
        ["cattle"] = new WeatherTolerance { ColdBelowC = -15, HotAboveC = 26 },
        ["bison"] = new WeatherTolerance { ColdBelowC = -25, HotAboveC = 26 },
        ["waterbuffalo"] = new WeatherTolerance { ColdBelowC = 2, HotAboveC = 35 },
        ["dwarfbuffalo"] = new WeatherTolerance { ColdBelowC = 8, HotAboveC = 32 },
        ["capebuffalo"] = new WeatherTolerance { ColdBelowC = 5, HotAboveC = 36 },
        ["antelope"] = new WeatherTolerance { ColdBelowC = 2, HotAboveC = 34 },
        ["elephant"] = new WeatherTolerance { ColdBelowC = 5, HotAboveC = 35 },
        ["mammoth"] = new WeatherTolerance { ColdBelowC = -30, HotAboveC = 18 },
        ["giantdeer"] = new WeatherTolerance { ColdBelowC = -15, HotAboveC = 24 },
        // Elk are made for snowy forests; horses take cold well, donkeys come from dry warm lands.
        ["elk"] = new WeatherTolerance { ColdBelowC = -25, HotAboveC = 24 },
        ["horse"] = new WeatherTolerance { ColdBelowC = -15, HotAboveC = 30 },
        ["donkey"] = new WeatherTolerance { ColdBelowC = -5, HotAboveC = 35 },
        // Cave lions, snow leopards, wolves and arctic foxes are made for the cold; civets,
        // pangolins, desert foxes and caracals for the heat.
        ["bigcat"] = new WeatherTolerance { ColdBelowC = 0, HotAboveC = 38 },
        ["cavelion"] = new WeatherTolerance { ColdBelowC = -20, HotAboveC = 28 },
        ["snowleopard"] = new WeatherTolerance { ColdBelowC = -25, HotAboveC = 22 },
        ["cloudedleopard"] = new WeatherTolerance { ColdBelowC = 8, HotAboveC = 34 },
        ["sabertooth"] = new WeatherTolerance { ColdBelowC = -10, HotAboveC = 32 },
        ["lynx"] = new WeatherTolerance { ColdBelowC = -25, HotAboveC = 28 },
        ["caracal"] = new WeatherTolerance { ColdBelowC = 2, HotAboveC = 40 },
        ["wolf"] = new WeatherTolerance { ColdBelowC = -25, HotAboveC = 28 },
        ["jackal"] = new WeatherTolerance { ColdBelowC = 0, HotAboveC = 38 },
        ["smallcanid"] = new WeatherTolerance { ColdBelowC = 2, HotAboveC = 34 },
        ["fox"] = new WeatherTolerance { ColdBelowC = -15, HotAboveC = 30 },
        ["arcticfox"] = new WeatherTolerance { ColdBelowC = -40, HotAboveC = 18 },
        ["desertfox"] = new WeatherTolerance { ColdBelowC = 5, HotAboveC = 42 },
        ["civet"] = new WeatherTolerance { ColdBelowC = 10, HotAboveC = 34 },
        ["pangolin"] = new WeatherTolerance { ColdBelowC = 12, HotAboveC = 34 },
        // New Zealand birds: mild climate; moas also lived in the mountains.
        ["giantmoa"] = new WeatherTolerance { ColdBelowC = -8, HotAboveC = 28 },
        ["moa"] = new WeatherTolerance { ColdBelowC = -8, HotAboveC = 28 },
        ["adzebill"] = new WeatherTolerance { ColdBelowC = -4, HotAboveC = 28 },
        ["kiwi"] = new WeatherTolerance { ColdBelowC = -2, HotAboveC = 26 },
        ["duck"] = new WeatherTolerance { ColdBelowC = -10, HotAboveC = 30 },
        ["goose"] = new WeatherTolerance { ColdBelowC = -10, HotAboveC = 28 },
        ["rail"] = new WeatherTolerance { ColdBelowC = -2, HotAboveC = 28 },
        ["kakapo"] = new WeatherTolerance { ColdBelowC = -4, HotAboveC = 26 },
    };

    public WeatherTolerance ToleranceFor(string species) =>
        Species.TryGetValue(species, out var t) ? t : Species.TryGetValue("default", out var d) ? d : new WeatherTolerance();

    public void Sanitize()
    {
        if (StressAdaptHours < 1) StressAdaptHours = 1;
        RoofColdFactor = Math.Clamp(RoofColdFactor, 0, 1);
        if (SicknessWeight < 0) SicknessWeight = 0;
        PetStressReduction = Math.Clamp(PetStressReduction, 0, 1);
        // 12 was the default before 0.12.1; too short for large paddocks, so old files get the new one.
        if (SeekShelterRadius == 12) SeekShelterRadius = 24;
        SeekShelterRadius = Math.Clamp(SeekShelterRadius, 2, 32);
        if (PetCooldownHours < 0) PetCooldownHours = 0;
        if (HarmPerDay < 0) HarmPerDay = 0;
        if (HeatListlessAboveStress < 0) HeatListlessAboveStress = 0;
        HeatLieDownChance = Math.Clamp(HeatLieDownChance, 0, 1);
        SleepOutsideStress = Math.Clamp(SleepOutsideStress, 0, 1);
        Species ??= new();
    }
}

/// <summary>
/// Animals get thirsty over time, faster in warm weather and much faster in the hot sun. They drink
/// for free from fresh water (ponds, rivers) nearby; from barrels and placed buckets the water is
/// really used up, so they have to be refilled.
/// </summary>
public class ThirstSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>Thirst gained per in-game day at mild temperatures (1.0 = fully parched).</summary>
    public double ThirstPerDay { get; set; } = 0.8;
    /// <summary>Above this temperature (°C) thirst grows faster: +10% per degree.</summary>
    public double WarmAboveC { get; set; } = 20;
    /// <summary>In the hot sun (see Weather) thirst grows this many times faster on top.</summary>
    public double HotSunMultiplier { get; set; } = 1.5;

    /// <summary>Animals drink once thirst is above this.</summary>
    public double DrinkAboveThirst { get; set; } = 0.25;

    /// <summary>Thirsty animals walk to water (like to a trough) and drink there.</summary>
    public bool WalkToWater { get; set; } = true;
    /// <summary>Animals start looking for water above this thirst.</summary>
    public double SeekWaterAboveThirst { get; set; } = 0.2;
    /// <summary>How far (blocks) animals look for water to walk to.</summary>
    public int SeekWaterRadius { get; set; } = 16;
    /// <summary>With WalkToWater, animals only drink without walking (within DrinkRadius) above this.</summary>
    public double RemoteDrinkAboveThirst { get; set; } = 0.6;
    /// <summary>Horizontal distance (blocks) an animal looks for water.</summary>
    public int DrinkRadius { get; set; } = 6;
    /// <summary>Animals may drink from ponds and rivers (never from salt water).</summary>
    public bool DrinkFromNaturalWater { get; set; } = true;

    /// <summary>Animals this thirsty do not breed.</summary>
    public double NoBreedingAboveThirst { get; set; } = 0.6;
    /// <summary>Animals this thirsty stop healing and slowly lose health.</summary>
    public double HarmAboveThirst { get; set; } = 0.95;
    public double HarmPerDay { get; set; } = 3;

    /// <summary>Litres of water a fully parched animal drinks from a barrel; "default" for others.</summary>
    // Less than real animals drink: at these amounts 10 sheep use about 8 litres a day, so a full
    // 50 litre barrel lasts roughly 6 in-game days in mild weather (half that in a heat wave).
    public Dictionary<string, double> LitresPerFullDrink { get; set; } = new()
    {
        ["default"] = 1,
        ["sheep"] = 1,
        ["goat"] = 1,
        ["pig"] = 1.5,
        ["chicken"] = 0.1,
        ["dog"] = 0.5,
        ["giantboar"] = 2.5,
        ["greathorn"] = 2,
        ["giantredriver"] = 2,
        ["cow"] = 3,
        ["cattle"] = 3,
        ["bison"] = 3,
        ["waterbuffalo"] = 3,
        ["dwarfbuffalo"] = 1,
        ["capebuffalo"] = 3,
        ["antelope"] = 1.5,
        ["elephant"] = 8,
        ["mammoth"] = 8,
        ["giantdeer"] = 2.5,
        ["elk"] = 2.5,
        ["horse"] = 3,
        ["donkey"] = 1.5,
        ["bigcat"] = 2.5,
        ["cavelion"] = 2.5,
        ["snowleopard"] = 1.5,
        ["cloudedleopard"] = 1,
        ["sabertooth"] = 3,
        ["lynx"] = 0.7,
        ["caracal"] = 0.5,
        ["wolf"] = 1,
        ["jackal"] = 0.5,
        ["smallcanid"] = 0.5,
        ["fox"] = 0.3,
        ["arcticfox"] = 0.3,
        ["desertfox"] = 0.3,
        ["civet"] = 0.3,
        ["pangolin"] = 0.3,
        ["giantmoa"] = 1.5,
        ["moa"] = 1,
        ["adzebill"] = 0.5,
        ["kiwi"] = 0.2,
        ["duck"] = 0.15,
        ["goose"] = 0.3,
        ["rail"] = 0.15,
        ["kakapo"] = 0.2,
    };

    public double LitresFor(string species) =>
        LitresPerFullDrink.TryGetValue(species, out double l) ? l : LitresPerFullDrink.TryGetValue("default", out double d) ? d : 2;

    public void Sanitize()
    {
        if (ThirstPerDay < 0) ThirstPerDay = 0;
        if (HotSunMultiplier < 1) HotSunMultiplier = 1;
        DrinkAboveThirst = Math.Clamp(DrinkAboveThirst, 0, 1);
        DrinkRadius = Math.Clamp(DrinkRadius, 1, 16);
        SeekWaterRadius = Math.Clamp(SeekWaterRadius, 2, 32);
        SeekWaterAboveThirst = Math.Clamp(SeekWaterAboveThirst, 0, 1);
        RemoteDrinkAboveThirst = Math.Clamp(RemoteDrinkAboveThirst, 0, 1);
        if (HarmPerDay < 0) HarmPerDay = 0;
        LitresPerFullDrink ??= new();
    }
}

/// <summary>
/// Ways to make the mod gentler, e.g. for multiplayer servers where owners are not always online.
/// </summary>
public class SafetySettings
{
    /// <summary>Master switch: false = no animal ever dies from this mod (they still get old, sick, weak).</summary>
    public bool AnimalsCanDie { get; set; } = true;
    /// <summary>Per cause. A cause that cannot kill leaves the animal at 1 health instead.</summary>
    public bool OldAgeCanKill { get; set; } = true;
    public bool DiseaseCanKill { get; set; } = true;
    public bool ExposureCanKill { get; set; } = true;
    public bool ThirstCanKill { get; set; } = true;
    public bool MalnutritionCanKill { get; set; } = true;

    /// <summary>
    /// Pause everything (aging, dirt, sickness, weather, thirst) for animals with no player within
    /// PlayerRadius blocks, so animals don't suffer or age while their owner is away or offline.
    /// </summary>
    public bool PauseWhenNoPlayerNearby { get; set; } = false;
    public int PlayerRadius { get; set; } = 64;

    public void Sanitize()
    {
        PlayerRadius = Math.Clamp(PlayerRadius, 8, 512);
    }
}

public class WeatherTolerance
{
    public double ColdBelowC { get; set; } = -2;
    public double HotAboveC { get; set; } = 30;
}

/// <summary>
/// Dirt comes from droppings near the animal (if a droppings mod such as Natural Fertilizer is installed)
/// and from overcrowding. Dirty surroundings slowly raise the animal's filth level, which makes it
/// more likely to get sick. Chances are per in-game day.
/// </summary>
public class HygieneSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Blocks that count as droppings (wildcards allowed). If the variant starts with a number
    /// (e.g. "dung-3a"), it is taken as the number of droppings in the block.
    /// </summary>
    public string[] DroppingBlockCodes { get; set; } =
    {
        "naturalfertilizer:dung-*",
        "naturalfertilizer:smallpoop-*",
        "naturalfertilizer:chickenpoop-*",
    };

    /// <summary>Horizontal distance (blocks) searched for droppings, muck and rot around the animal.</summary>
    public int DroppingScanRadius { get; set; } = 3;
    /// <summary>Dirt added per dropping. 1.0 dirt is the worst possible surroundings.</summary>
    public double DirtPerDropping { get; set; } = 0.05;
    /// <summary>Dirt added per level of muck (a muck block has 1-4 levels).</summary>
    public double DirtPerMuckLevel { get; set; } = 0.03;
    /// <summary>Dirt added per rot item lying around (loose or piled on the ground).</summary>
    public double DirtPerRotItem { get; set; } = 0.01;

    /// <summary>
    /// Daily chance that a kept animal adds a level of muck to the ground next to it.
    /// Wild animals never do. 0 turns muck off.
    /// </summary>
    // Tuned so an uncleaned pen of 10 sheep turns dangerous after roughly two weeks, not one.
    public double MuckChancePerDay { get; set; } = 0.15;
    /// <summary>Each crowding animal above the limit raises the muck chance by this fraction.</summary>
    public double MuckCrowdingBonus { get; set; } = 0.15;
    /// <summary>
    /// Animals of at least this generation count as kept (player-placed ones always do). Only kept
    /// animals make muck and can die of thirst, weather or disease.
    /// </summary>
    public int MuckMinGeneration { get; set; } = 1;

    /// <summary>Distance (blocks) in which other livestock count as crowding.</summary>
    public int CrowdingRadius { get; set; } = 4;
    /// <summary>This many other animals nearby are fine; each one above it adds dirt.</summary>
    public int CrowdingFreeAnimals { get; set; } = 6;
    public double DirtPerExtraAnimal { get; set; } = 0.1;

    /// <summary>How quickly an animal gets dirty in dirtier surroundings, in in-game hours.</summary>
    public double FilthAdaptHours { get; set; } = 24;
    /// <summary>How slowly an animal gets clean on its own in cleaner surroundings, in in-game hours.</summary>
    public double FilthCleanHours { get; set; } = 96;

    /// <summary>
    /// Species that keep themselves clean (chickens take dust baths): in clean surroundings they
    /// get clean within SelfCleaningHours and cannot be groomed. Dirty surroundings still soil them.
    /// </summary>
    public string[] SelfCleaningSpecies { get; set; } = { "chicken" };
    /// <summary>Without DustBathing: how quickly they get clean on their own, in in-game hours.</summary>
    public double SelfCleaningHours { get; set; } = 12;

    /// <summary>
    /// Self-cleaning species walk to dry sand nearby and take a dust bath there, which gets them
    /// clean. Sand out in the rain is mud and won't do. Without a bath for UnbathedDays they get
    /// scruffy (filth rises to UnbathedFilth). Off: they get clean on their own (SelfCleaningHours).
    /// </summary>
    public bool DustBathing { get; set; } = true;
    /// <summary>Plain, layered and wavy sand of every rock (wavy sand is also just called "Andesite sand" and so on).</summary>
    public string[] DustBathBlockCodes { get; set; } = { "game:sand-*", "game:sandwavy-*" };
    public int DustBathRadius { get; set; } = 10;
    /// <summary>They go for a bath once this dirty, or anyway after DustBathEveryHours.</summary>
    public double DustBathAboveFilth { get; set; } = 0.1;
    public double DustBathEveryHours { get; set; } = 20;
    public double UnbathedDays { get; set; } = 2;
    public double UnbathedFilth { get; set; } = 0.5;
    public float DustBathSeconds { get; set; } = 12;

    /// <summary>Hitting livestock with a shovel does no damage, so muck can be cleaned up around them.</summary>
    public bool ShovelsHarmless { get; set; } = true;

    /// <summary>Filth removed by one grooming (sneak + hold right click with dry grass).</summary>
    public double GroomFilthReduction { get; set; } = 0.25;
    /// <summary>Chance that a grooming uses up one dry grass.</summary>
    public double GroomItemUseChance { get; set; } = 0.5;

    /// <summary>Daily chance to fall sick at 100% filth (scales with filth squared).</summary>
    public double SicknessChancePerDay { get; set; } = 0.25;
    /// <summary>Old animals get sick this many times more easily.</summary>
    public double OldAgeSicknessMultiplier { get; set; } = 2;

    /// <summary>Distance (blocks) in which a sick animal can infect healthy animals of its species.</summary>
    public int ContagionRadius { get; set; } = 3;
    // Per sick-healthy pair: in a dense flock a sick animal has many neighbours, so keep it low.
    public double ContagionChancePerDay { get; set; } = 0.1;

    /// <summary>Daily chance to recover in perfectly clean surroundings (scales down with filth).</summary>
    public double RecoveryChancePerDay { get; set; } = 0.35;
    /// <summary>After recovering, the animal cannot get sick again for this many days.</summary>
    public double ImmunityDays { get; set; } = 6;

    /// <summary>
    /// Health lost per in-game day while sick, for an animal with a sheep's 17 health; others lose
    /// as much of their own (a hen with 2.5 about 0.4). Sick animals also stop regenerating.
    /// </summary>
    public double SickDamagePerDay { get; set; } = 3;

    /// <summary>
    /// A sick animal whose health drops to this fraction of its maximum lies down and stays down
    /// until it recovers or dies (0.3 = 5 of a sheep's 17 HP). 0 turns this off.
    /// </summary>
    public double CollapseHealthFraction { get; set; } = 0.3;

    public void Sanitize()
    {
        DroppingScanRadius = Math.Clamp(DroppingScanRadius, 0, 8);
        CrowdingRadius = Math.Clamp(CrowdingRadius, 0, 16);
        ContagionRadius = Math.Clamp(ContagionRadius, 0, 16);
        if (FilthAdaptHours < 1) FilthAdaptHours = 1;
        if (FilthCleanHours < 1) FilthCleanHours = 1;
        if (SelfCleaningHours < 1) SelfCleaningHours = 1;
        SelfCleaningSpecies ??= Array.Empty<string>();
        DustBathBlockCodes ??= Array.Empty<string>();
        // The old default missed wavy sand; a list the player changed is kept.
        if (DustBathBlockCodes is ["game:sand-*"]) DustBathBlockCodes = new[] { "game:sand-*", "game:sandwavy-*" };
        DustBathRadius = Math.Clamp(DustBathRadius, 1, 24);
        DustBathAboveFilth = Math.Clamp(DustBathAboveFilth, 0, 1);
        if (DustBathEveryHours < 1) DustBathEveryHours = 1;
        if (UnbathedDays < 0.1) UnbathedDays = 0.1;
        UnbathedFilth = Math.Clamp(UnbathedFilth, 0, 1);
        DustBathSeconds = Math.Clamp(DustBathSeconds, 1, 60);
        GroomFilthReduction = Math.Clamp(GroomFilthReduction, 0, 1);
        GroomItemUseChance = Math.Clamp(GroomItemUseChance, 0, 1);
        SicknessChancePerDay = Math.Clamp(SicknessChancePerDay, 0, 1);
        ContagionChancePerDay = Math.Clamp(ContagionChancePerDay, 0, 1);
        RecoveryChancePerDay = Math.Clamp(RecoveryChancePerDay, 0, 1);
        if (OldAgeSicknessMultiplier < 0) OldAgeSicknessMultiplier = 0;
        if (SickDamagePerDay < 0) SickDamagePerDay = 0;
        if (ImmunityDays < 0) ImmunityDays = 0;
        CollapseHealthFraction = Math.Clamp(CollapseHealthFraction, 0, 1);
        MuckChancePerDay = Math.Clamp(MuckChancePerDay, 0, 1);
        if (MuckCrowdingBonus < 0) MuckCrowdingBonus = 0;
        DroppingBlockCodes ??= Array.Empty<string>();
    }
}

public class SpeciesAging
{
    public double LifespanYearsMin { get; set; }
    public double LifespanYearsMax { get; set; }
}
