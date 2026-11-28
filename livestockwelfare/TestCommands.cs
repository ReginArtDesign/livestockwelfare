using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace livestockwelfare;

/// <summary>
/// The /lwtest command (players with the controlserver privilege, e.g. the host in single player):
/// sets up test animals and changes their needs at once, so the mod can be checked without waiting
/// for in-game days. Works for every species our patches reach, other mods' animals included.
/// </summary>
public class TestCommands : ModSystem
{
    // WatchedAttributes of our behaviours (kept in sync with their private constants).
    const string FilthAttr = "lwFilth";
    const string SickAttr = "lwSick";
    const string ThirstAttr = "lwThirst";
    const string StressAttr = "lwWeatherStress";
    const string NourishedAttr = "lwNourished";
    const string BirthAttr = "lwBirthTotalDays";
    const string LifespanAttr = "lwLifespanYears";

    const float Radius = 10;

    ICoreServerAPI sapi = null!;

    public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi = api;
        var parsers = api.ChatCommands.Parsers;
        api.ChatCommands.Create("lwtest")
            .WithDescription("Livestock Welfare test tools: spawn test animals and change the needs of animals near you")
            .RequiresPrivilege(Privilege.controlserver)
            .RequiresPlayer()
            .BeginSubCommand("spawn")
                .WithDescription("Spawns a female, a male, a baby by its mother, an orphan baby and a water barrel. Without a species, lists the species.")
                .WithArgs(parsers.OptionalWord("species"))
                .HandleWith(Spawn)
            .EndSubCommand()
            .BeginSubCommand("info")
                .WithDescription("Lists the animals near you with their sex and needs")
                .HandleWith(Info)
            .EndSubCommand()
            .BeginSubCommand("set")
                .WithDescription("Changes the animals near you: dirty|thirsty|stress|hungry|sweaty 0..1, steam [0|1], sick, serious, old [1..3], age <years>, clear")
                .WithArgs(parsers.Word("what"), parsers.OptionalDouble("value", 1))
                .HandleWith(Set)
            .EndSubCommand();
    }

    // Species -> entity types our age patch reached, with whether they are babies.
    Dictionary<string, List<(EntityProperties Type, bool Baby)>> SpeciesTypes()
    {
        var result = new Dictionary<string, List<(EntityProperties, bool)>>();
        foreach (var type in sapi.World.EntityTypes)
        {
            var age = type.Server?.BehaviorsAsJsonObj?.FirstOrDefault(b => b["code"].AsString() == EntityBehaviorLivestockAge.Code);
            string? species = age?["species"].AsString();
            if (string.IsNullOrEmpty(species)) continue;
            if (!result.TryGetValue(species!, out var list)) result[species!] = list = new();
            list.Add((type, age!["baby"].AsBool()));
        }
        return result;
    }

    // Prefers tame variants (other mods keep wild and tame animals apart) and the first variant.
    // The sex can also be in the middle of the code (FotSA: bovinae-adult-female-bostaurustaurus).
    // With a "like" type, prefers the variant sharing the most code parts with it (same breed as the mother).
    static EntityProperties? Pick(List<(EntityProperties Type, bool Baby)> types, bool baby, string sex, EntityProperties? like = null)
    {
        var likeParts = like?.Code.Path.Split('-') ?? Array.Empty<string>();
        // Tamables: FOTSA removes its tame copies within seconds when they have no owner, so skip them.
        return types.Where(t => t.Baby == baby && t.Type.Code.Path.Split('-').Contains(sex) && t.Type.Code.Domain != "tamablesfotsa")
            .OrderByDescending(t => t.Type.Code.Path.Split('-').Count(likeParts.Contains))
            // Equus Ferus yearlings and juveniles count as young too: the suckling foal is the baby.
            .ThenByDescending(t => baby && t.Type.Server?.BehaviorsAsJsonObj?.Any(b => b?["code"].AsString() == EntityBehaviorLivestockNursing.Code) == true)
            .ThenByDescending(t => t.Type.Code.Path.StartsWith("tame-") || t.Type.Code.Path.EndsWith("-tamed"))
            .Select(t => t.Type).FirstOrDefault();
    }

    TextCommandResult Spawn(TextCommandCallingArgs args)
    {
        var all = SpeciesTypes();
        // "mod:species" picks one mod's animals when several share a species (tradlivestock:sheep).
        string arg = args[0] as string ?? "";
        string? domain = arg.Contains(':') ? arg[..arg.IndexOf(':')] : null;
        string species = domain != null ? arg[(arg.IndexOf(':') + 1)..] : arg;
        if (!all.TryGetValue(species, out var types)
            || (domain != null && (types = types.Where(t => t.Type.Code.Domain == domain).ToList()).Count == 0))
        {
            return TextCommandResult.Success("Species: " + string.Join(", ", all.Keys.OrderBy(k => k))
                + ". Use /lwtest spawn <species>, or <mod>:<species> for one mod's animals (e.g. tradlivestock:sheep).");
        }

        // Chickens are called hen and rooster.
        var female = Pick(types, false, "female") ?? Pick(types, false, "hen");
        if (female == null) return TextCommandResult.Error("No adult female found for " + species);
        var male = Pick(types, false, "male", female) ?? Pick(types, false, "rooster", female);
        var baby = Pick(types, true, "female", female) ?? Pick(types, true, "male", female) ?? types.FirstOrDefault(t => t.Baby).Type;

        var player = args.Caller.Entity;
        var origin = player.Pos.XYZ;
        // In front of the player.
        double yaw = player.Pos.Yaw;
        var ahead = new Vec3d(-Math.Sin(yaw), 0, -Math.Cos(yaw));
        var side = new Vec3d(ahead.Z, 0, -ahead.X);
        Vec3d At(double forward, double right) => origin.AddCopy(ahead.X * forward + side.X * right, 0, ahead.Z * forward + side.Z * right);

        var spawned = new List<string>();
        var mother = SpawnAt(female, At(4, 0));
        spawned.Add("female " + mother.Code.Path);
        if (male != null) spawned.Add("male " + SpawnAt(male, At(4, 3)).Code.Path);
        if (baby != null)
        {
            spawned.Add("baby " + SpawnAt(baby, At(4, -1)).Code.Path);
            var orphan = SpawnAt(baby, At(-12, 0));
            orphan.WatchedAttributes.SetBool(EntityBehaviorLivestockNursing.OrphanAttr, true);
            spawned.Add("orphan behind you");
        }

        var barrelPos = At(2, 5).AsBlockPos;
        if (PlaceWaterBarrel(barrelPos, 50)) spawned.Add("water barrel");

        return TextCommandResult.Success("Spawned " + string.Join(", ", spawned));
    }

    Entity SpawnAt(EntityProperties type, Vec3d pos)
    {
        var e = sapi.World.ClassRegistry.CreateEntity(type);
        e.Pos.SetPos(pos.X, pos.Y, pos.Z);
        e.Pos.Yaw = (float)sapi.World.Rand.NextDouble() * GameMath.TWOPI;
        // Like animals placed by a player, so they count as kept livestock.
        e.Attributes.SetString("origin", "playerplaced");
        sapi.World.SpawnEntity(e);
        return e;
    }

    bool PlaceWaterBarrel(BlockPos pos, int litres)
    {
        var accessor = sapi.World.BlockAccessor;
        var barrelBlock = sapi.World.GetBlock(new AssetLocation("game:barrel"));
        var water = sapi.World.GetItem(new AssetLocation("game:waterportion"));
        if (barrelBlock == null || water == null || accessor.GetBlock(pos).Replaceable < 6000) return false;
        accessor.SetBlock(barrelBlock.Id, pos);
        if (accessor.GetBlockEntity(pos) is not Vintagestory.GameContent.BlockEntityBarrel barrel) return false;
        barrel.Inventory[1].Itemstack = new ItemStack(water, litres * 100);
        barrel.MarkDirty(true);
        return true;
    }

    IEnumerable<Entity> Nearby(TextCommandCallingArgs args) =>
        sapi.World.GetEntitiesAround(args.Caller.Entity.Pos.XYZ, Radius, Radius, e => e.Alive && e.HasBehavior<EntityBehaviorLivestockAge>());

    static string Sex(Entity e)
    {
        string path = e.Code.Path;
        if (path.EndsWith("-female") || path.EndsWith("-hen")) return "female";
        if (path.EndsWith("-male") || path.EndsWith("-rooster")) return "male";
        return "?";
    }

    TextCommandResult Info(TextCommandCallingArgs args)
    {
        var sb = new StringBuilder();
        foreach (var e in Nearby(args).OrderBy(e => e.Pos.DistanceTo(args.Caller.Entity.Pos)))
        {
            var attrs = e.WatchedAttributes;
            var age = e.GetBehavior<EntityBehaviorLivestockAge>();
            sb.AppendFormat("{0} ({1}{2}): age {3}, dirt {4:0.00}{5}, thirst {6:0.00}, stress {7:0.00}",
                e.Code.Path, Sex(e), age?.IsBaby == true ? ", baby" : "", age?.FormatAge() ?? "?",
                attrs.GetFloat(FilthAttr), attrs.GetBool(SickAttr) ? ", SICK" : "", attrs.GetFloat(ThirstAttr), attrs.GetFloat(StressAttr));
            if (e.GetBehavior<EntityBehaviorLivestockNursing>() is { } nursing) sb.AppendFormat(", fed {0:0.00}", nursing.Nourished);
            sb.Append(LivestockUtil.IsKept(e) ? ", kept" : ", wild");
            // The AI tasks running now, to see what keeps an animal from moving.
            var tasks = e.GetBehavior<Vintagestory.GameContent.EntityBehaviorTaskAI>()?.TaskManager?.ActiveTasksBySlot?
                .Where(t => t != null).Select(t => !string.IsNullOrEmpty(t.Id) ? t.Id : t.GetType().Name).ToArray();
            sb.Append(", ai [").Append(tasks == null ? "-" : string.Join(", ", tasks)).Append(']').AppendLine();
        }
        return TextCommandResult.Success(sb.Length > 0 ? sb.ToString().TrimEnd() : "No animals with Livestock Welfare needs within " + Radius + " blocks.");
    }

    // Life fraction where greying stage 1..AgeStages starts (see EntityBehaviorLivestockAge.AgeLookStage).
    static double OldStageFraction(double oldFraction, double stage)
    {
        int n = (int)GameMath.Clamp(Math.Round(stage), 1, DirtTextures.AgeStages);
        return oldFraction + (1 - oldFraction) / DirtTextures.AgeStages * (n - 1);
    }

    TextCommandResult Set(TextCommandCallingArgs args)
    {
        string what = ((string)args[0]).ToLowerInvariant();
        float value = (float)GameMath.Clamp((double)args[1], 0, 1);
        double days = sapi.World.Calendar.TotalDays;
        int daysPerYear = sapi.World.Calendar.DaysPerYear;
        double oldFraction = livestockwelfareModSystem.Config?.OldAgeFraction ?? 0.75;

        Action<Entity>? change = what switch
        {
            "dirty" => e => e.WatchedAttributes.SetFloat(FilthAttr, value),
            "thirsty" => e => e.WatchedAttributes.SetFloat(ThirstAttr, value),
            "stress" => e => e.WatchedAttributes.SetFloat(StressAttr, value),
            "hungry" => e => { if (e.HasBehavior<EntityBehaviorLivestockNursing>()) e.WatchedAttributes.SetFloat(NourishedAttr, 1 - value); },
            // Even one that just recovered and would be immune for a few days.
            "sick" => e =>
            {
                e.WatchedAttributes.RemoveAttribute("lwImmuneUntilDays");
                e.GetBehavior<EntityBehaviorLivestockHygiene>()?.Infect();
            },
            // Seriously sick at once (kept animals only; a wild one goes back to mild at its next update).
            "serious" => e =>
            {
                e.WatchedAttributes.RemoveAttribute("lwImmuneUntilDays");
                e.GetBehavior<EntityBehaviorLivestockHygiene>()?.Infect();
                if (!e.WatchedAttributes.GetBool(SickAttr)) return;
                e.WatchedAttributes.SetDouble("lwSickSinceDays", days - 10);
                e.WatchedAttributes.SetBool("lwSickSerious", true);
            },
            // Riding animals only: drops of sweat, steam in the cold.
            "sweaty" => e => { if (e.HasBehavior<EntityBehaviorLivestockRiding>()) e.WatchedAttributes.SetFloat("lwSweat", value); },
            // Steam off a sweaty one whatever the weather (0 turns it off again).
            "steam" => e => { if (e.HasBehavior<EntityBehaviorLivestockRiding>()) e.WatchedAttributes.SetBool(EntityBehaviorLivestockRiding.SteamTestAttr, value > 0); },
            // Just past the start of old age, or of the given greying stage (old 1, old 2, old 3).
            "old" => e => e.WatchedAttributes.SetDouble(BirthAttr, days - (e.WatchedAttributes.GetDouble(LifespanAttr, 3) * OldStageFraction(oldFraction, (double)args[1]) + 0.02) * daysPerYear),
            "age" => e => e.WatchedAttributes.SetDouble(BirthAttr, days - (double)args[1] * daysPerYear),
            "clear" => e =>
            {
                e.WatchedAttributes.SetFloat(FilthAttr, 0);
                e.WatchedAttributes.SetBool(SickAttr, false);
                e.WatchedAttributes.SetFloat(ThirstAttr, 0);
                e.WatchedAttributes.SetFloat(StressAttr, 0);
                if (e.HasBehavior<EntityBehaviorLivestockRiding>())
                {
                    e.WatchedAttributes.SetFloat("lwSweat", 0);
                    e.WatchedAttributes.RemoveAttribute(EntityBehaviorLivestockRiding.SteamTestAttr);
                }
                if (e.HasBehavior<EntityBehaviorLivestockNursing>()) e.WatchedAttributes.SetFloat(NourishedAttr, 1);
            },
            _ => null
        };
        if (change == null) return TextCommandResult.Error("Unknown: " + what + ". Use dirty, thirsty, stress, hungry, sweaty, steam, sick, serious, old, age, clear.");

        int count = 0;
        foreach (var e in Nearby(args)) { change(e); count++; }
        return TextCommandResult.Success($"{what}: changed {count} animals within {Radius} blocks.");
    }
}
