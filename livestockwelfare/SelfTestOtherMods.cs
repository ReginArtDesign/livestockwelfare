using System;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace livestockwelfare;

/// <summary>
/// Development aid, like SelfTest (LW_SELFTEST=1): checks that the patches in patches/othermods
/// reached the other mods' animals that are installed, and that the config knows their species.
/// Logs "[lwselftest] othermods" lines; a mod that is not installed is only noted.
/// </summary>
public class SelfTestOtherMods : ModSystem
{
    // Entity code to check, its species, and whether it is a baby (nursing instead of thirst).
    static readonly (string Code, string Species, bool Baby)[] Animals =
    {
        ("teapotsgiantboar:giantboar-giant-01-female", "giantboar", false),
        ("teapotsgiantboar:tame-giantboar-giant-01-male", "giantboar", false),
        ("teapotsgiantboar:giantboar-baby-female", "giantboar", true),
        ("teapotsgiantboar:tame-giantboar-baby-male", "giantboar", true),
        ("teapotsgreatbighorn:greathorn-01-female", "greathorn", false),
        ("teapotsgreatbighorn:tame-greathorn-04-male", "greathorn", false),
        ("teapotsgreatbighorn:greathorn-baby-female", "greathorn", true),
        ("teapotsgreatbighorn:tame-greathorn-baby-male", "greathorn", true),
        ("teapotsgiantredriver:giantredriver-female", "giantredriver", false),
        ("teapotsgiantredriver:tame-giantredriver-male", "giantredriver", false),
        ("teapotsgiantredriver:giantredriver-baby-female", "giantredriver", true),
        ("teapotsgiantredriver:tame-giantredriver-baby-male", "giantredriver", true),
        ("tradlivestock:cow-adult-female", "cow", false),
        ("tradlivestock:cow-baby-male", "cow", true),
        ("tradlivestock:pig-domestic-adult-female", "pig", false),
        ("tradlivestock:pig-domestic-baby-male", "pig", true),
        ("tradlivestock:sheep-adult-male", "sheep", false),
        ("tradlivestock:sheep-baby-female", "sheep", true),
        ("bovinae:bovinae-adult-female-bosprimigeniusprimigenius", "cattle", false),
        ("bovinae:bovinae-adult-male-synceruscaffer", "capebuffalo", false),
        ("bovinae:bovinae-adult-female-tragelaphusstrepsiceros", "antelope", false),
        ("bovinae:bovinae-adult-female-bostaurustaurus-tamed", "cattle", false),
        ("bovinae:bovinae-adult-male-bubalusbubalis-semitamed", "waterbuffalo", false),
        ("bovinae:bovinae-baby-female-bostaurustaurus", "cattle", true),
        ("tamablesfotsa:tame-bovinae-bovinae-adult-female-bosprimigeniusprimigenius", "cattle", false),
        ("elephantidae:elephantidae-adult-female-mammuthusprimigenius", "mammoth", false),
        ("elephantidae:elephantidae-adult-male-loxodontaafricana-tamed", "elephant", false),
        ("elephantidae:elephantidae-adult-female-elephasmaximus-semitamed", "elephant", false),
        ("elephantidae:elephantidae-baby-male-mammuthusprimigenius", "mammoth", true),
        ("cervinae:cervidae-cervini-adult-female-megalocerosgiganteus", "giantdeer", false),
        ("cervinae:cervidae-cervini-adult-male-megalocerosgiganteus-semitamed", "giantdeer", false),
        ("cervinae:cervidae-cervini-baby-female-megalocerosgiganteus", "giantdeer", true),
        ("caninae:caninae-canina-adult-female-canis-lupus", "wolf", false),
        ("caninae:caninae-canina-adult-male-canis-aureus", "jackal", false),
        ("caninae:caninae-canina-adult-female-canis-familiaris-semitamed", "wolf", false),
        ("caninae:caninae-canina-baby-male-canis-lupus", "wolf", true),
        ("caninae:caninae-vulpini-adult-female-vulpes-lagopus", "arcticfox", false),
        ("caninae:caninae-vulpini-adult-male-vulpes-zerda", "desertfox", false),
        ("caninae:caninae-vulpini-baby-female-vulpes-vulpes", "fox", true),
        ("caninae:caninae-cerdocyonina-adult-female-chrysocyon-brachyurus", "smallcanid", false),
        ("caninae:caninae-urocyonini-adult-male-urocyon-cinereoargenteus", "fox", false),
        ("felinae:felinae-adult-female-lynxlynx", "lynx", false),
        ("felinae:felinae-adult-male-caracalcaracal", "caracal", false),
        ("felinae:felinae-baby-female-lynxlynx", "lynx", true),
        ("pantherinae:pantherinae-panthera-adult-female-leo-normal", "bigcat", false),
        ("pantherinae:pantherinae-panthera-adult-male-spelaea-normal", "cavelion", false),
        ("pantherinae:pantherinae-panthera-baby-female-uncia-normal", "snowleopard", true),
        ("pantherinae:pantherinae-neofelis-adult-female-nebulosa-normal", "cloudedleopard", false),
        ("tamablesfotsa:tame-pantherinae-pantherinae-panthera-adult-female-leo-normal", "bigcat", false),
        ("machairodontinae:machairodontinae-adult-female-smilodon-fatalis", "sabertooth", false),
        ("machairodontinae:machairodontinae-baby-male-homotherium-serum", "sabertooth", true),
        ("viverridae:viverridae-adult-female-genettagenetta", "civet", false),
        ("viverridae:nandiniidae-baby-male-nandiniabinotata", "civet", true),
        ("manidae:manidae-adult-female-gigantea", "pangolin", false),
        ("manidae:manidae-baby-male-javanica", "pangolin", true),
        ("dinornithidae:dinornithidae-adult-female-dinornisrobustus", "giantmoa", false),
        ("dinornithidae:dinornithidae-baby-male-dinornisrobustus", "giantmoa", true),
        ("dinornithidae:emeidae-adult-male-pachyorniselephantopus", "moa", false),
        ("dinornithidae:megalapterygidae-baby-female-megalapteryxdidinus", "moa", true),
        ("dinornithidae:aptornithidae-adult-female-aptornisdefossor", "adzebill", false),
        ("dinornithidae:apterygidae-adult-male-apteryxhaastii", "kiwi", false),
        ("dinornithidae:anatidae-adult-female-anasaucklandica", "duck", false),
        ("dinornithidae:anatidae-adult-male-cnemiorniscalcitrans", "goose", false),
        ("dinornithidae:rallidae-baby-female-porphyriohochstetteri", "rail", true),
        ("dinornithidae:strigopidae-adult-female-strigopshabroptila", "kakapo", false),
        ("tamablesfotsa:tame-dinornithidae-dinornithidae-adult-female-dinornisrobustus", "giantmoa", false),
        ("game:tameddeer-elk-male-adult", "elk", false),
        ("game:semitameddeer-albinoelk-female-adult", "elk", false),
        ("game:deer-elk-baby-female", "elk", true),
        ("feverstonewilds:horse-tamed-female-shire", "horse", false),
        ("feverstonewilds:horse-wild-male-donkey", "donkey", false),
        ("feverstonewilds:taminghorse-wild-female-quarter", "horse", false),
        ("feverstonewilds:foal-tamed-arabian", "horse", true),
        ("feverstonewilds:foal-wild-donkey", "donkey", true),
        ("feverstonewilds:bison-tamed-female", "bison", false),
        ("feverstonewilds:bison-calf-wild", "bison", true),
        // Equus Ferus: yearlings and juveniles are weaned (thirst, no nursing) but do not age yet.
        ("equusferus:horse-adult-female-ferus", "horse", false),
        ("equusferus:horse-juvenile-male-ferus", "horse", false),
        ("equusferus:horse-yearling-female-ferus", "horse", false),
        ("equusferus:horse-baby-male-ferus", "horse", true),
        ("equusferus:unhandledhorse-adult-female-ferus", "horse", false),
    };

    // Entity types that share a patched file but must not get the needs: only the elk calves of
    // vanilla deer-baby.json do (patches/elk.json).
    static readonly string[] Untouched = { "game:deer-whitetail-baby-male", "game:deer-fallow-baby-female" };

    // Equus Ferus wild horses inherit from the patched ferus.json but roam the world: they get only
    // hygiene, which brings the taming by food set down on the ground (patches/othermods/equusferus.json).
    static readonly string[] OnlyHygiene = { "equusferus:wildhorse-adult-female-ferus", "equusferus:wildhorse-baby-male-ferus" };

    // Behaviors an entity type must not have: Equus Ferus foals suckle instead of drinking, and
    // weaned young horses no longer suckle.
    static readonly (string Code, string Behavior)[] Unwanted =
    {
        ("equusferus:horse-baby-male-ferus", "livestockwelfare.thirst"),
        ("equusferus:horse-yearling-female-ferus", "livestockwelfare.nursing"),
        ("equusferus:horse-adult-female-ferus", "livestockwelfare.nursing"),
    };

    // Riding animals (patches/riding.json) and whether Feed or Fallow should let them graze
    // (patches/othermods/feedorfallow-horses.json; vanilla elk get it from Feed or Fallow itself).
    static readonly (string Code, bool Grazes)[] Riders =
    {
        ("game:tameddeer-elk-male-adult", true),
        ("game:semitameddeer-elk-female-adult", true),
        ("feverstonewilds:horse-tamed-female-shire", true),
        ("feverstonewilds:horse-wild-male-donkey", true),
        ("feverstonewilds:taminghorse-wild-female-quarter", true),
        ("feverstonewilds:bison-tamed-male", true),
        ("equusferus:horse-adult-female-ferus", true),
        ("equusferus:unhandledhorse-adult-male-ferus", true),
        ("equusferus:wildhorse-adult-female-ferus", true),
    };

    // Small animals that get the lighter set: no dirt and sickness (patches/othermods/fotsa-predators.json).
    static readonly string[] LightSpecies = { "fox", "arcticfox", "desertfox", "smallcanid", "civet", "pangolin", "kiwi", "duck", "goose", "rail", "kakapo" };
    // Birds hatch from eggs: their chicks have no mother to suckle from (patches/othermods/fotsa-birds.json).
    // Vanilla elk calves too: tamed elk don't breed, so a calf is a wild one raised by hand (patches/elk.json).
    static readonly string[] HatchedSpecies = { "giantmoa", "moa", "adzebill", "kiwi", "duck", "goose", "rail", "kakapo", "elk" };

    ICoreServerAPI sapi = null!;

    public override bool ShouldLoad(EnumAppSide forSide) =>
        forSide == EnumAppSide.Server && Environment.GetEnvironmentVariable("LW_SELFTEST") == "1";

    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi = api;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, Check);
    }

    void Check()
    {
        var config = livestockwelfareModSystem.Config;
        foreach (var (code, species, baby) in Animals)
        {
            var type = sapi.World.GetEntityType(new AssetLocation(code));
            if (type == null)
            {
                sapi.Logger.Notification("[lwselftest] othermods {0}: not installed", code);
                continue;
            }

            string[] wanted = baby
                ? new[] { "livestockwelfare.age", "livestockwelfare.hygiene", "livestockwelfare.shelter", "livestockwelfare.nursing" }
                : new[] { "livestockwelfare.age", "livestockwelfare.hygiene", "livestockwelfare.shelter", "livestockwelfare.thirst" };
            if (LightSpecies.Contains(species)) wanted = wanted.Where(w => w != "livestockwelfare.hygiene").ToArray();
            if (HatchedSpecies.Contains(species)) wanted = wanted.Where(w => w != "livestockwelfare.nursing").ToArray();
            var server = Codes(type.Server);
            var client = Codes(type.Client);
            // A child entity type (semitamed elk, taminghorse) whose own file was patched too must
            // not end up with its parent's copy as well.
            var missing = wanted.Where(w => !server.Contains(w) || !client.Contains(w))
                .Concat(wanted.Where(w => server.Count(c => c == w) > 1 || client.Count(c => c == w) > 1).Select(w => w + " twice")).ToArray();
            bool speciesOk = server.Length > 0 && type.Server!.BehaviorsAsJsonObj
                .Where(b => b?["code"].AsString()?.StartsWith("livestockwelfare.") == true)
                .All(b => b["species"].AsString() == species || b["code"].AsString() is "livestockwelfare.mouth" or EntityBehaviorLivestockRiding.Code);
            bool configOk = config?.Species.ContainsKey(species) == true && config.Weather.Species.ContainsKey(species)
                && config.Thirst.LitresPerFullDrink.ContainsKey(species);

            sapi.Logger.Notification("[lwselftest] othermods {0}: missing [{1}], species {2}, config {3} — {4}",
                code, string.Join(", ", missing), speciesOk ? "ok" : "WRONG", configOk ? "ok" : "MISSING",
                missing.Length == 0 && speciesOk && configOk ? "OK" : "FAILED");
        }
        foreach (var code in Untouched)
        {
            var loc = new AssetLocation(code);
            if (loc.Domain != "game" && !sapi.ModLoader.IsModEnabled(loc.Domain))
            {
                sapi.Logger.Notification("[lwselftest] othermods {0}: not installed", code);
                continue;
            }
            var type = sapi.World.GetEntityType(loc);
            // Riding is no need: a wild horse gets it so it can't be ridden before it is tamed.
            var ours = type == null ? null : Codes(type.Server).Concat(Codes(type.Client))
                .Where(c => c?.StartsWith("livestockwelfare.") == true && c != EntityBehaviorLivestockRiding.Code).ToArray();
            sapi.Logger.Notification("[lwselftest] othermods {0}: {1}", code,
                ours == null ? "not found — FAILED" : ours.Length == 0 ? "no needs — OK" : "has [" + string.Join(", ", ours) + "] — FAILED");
        }
        foreach (var code in OnlyHygiene)
        {
            var loc = new AssetLocation(code);
            if (!sapi.ModLoader.IsModEnabled(loc.Domain)) continue; // noted above
            var type = sapi.World.GetEntityType(loc);
            var ours = type == null ? null : Codes(type.Server).Concat(Codes(type.Client))
                .Where(c => c?.StartsWith("livestockwelfare.") == true && c != EntityBehaviorLivestockRiding.Code).Distinct().ToArray();
            sapi.Logger.Notification("[lwselftest] othermods {0}: [{1}] — {2}", code, ours == null ? "not found" : string.Join(", ", ours),
                ours is [EntityBehaviorLivestockHygiene.Code] ? "OK" : "FAILED");
        }
        foreach (var (code, behavior) in Unwanted)
        {
            var type = sapi.World.GetEntityType(new AssetLocation(code));
            if (type == null) continue; // mod not installed: already noted above
            bool has = Codes(type.Server).Contains(behavior) || Codes(type.Client).Contains(behavior);
            sapi.Logger.Notification("[lwselftest] othermods {0}: without {1} — {2}", code, behavior, has ? "FAILED" : "OK");
        }
        bool feedOrFallow = sapi.ModLoader.IsModEnabled("feedorfallow");
        foreach (var (code, grazes) in Riders)
        {
            var type = sapi.World.GetEntityType(new AssetLocation(code));
            if (type == null) continue; // mod not installed: already noted above
            bool riding = Codes(type.Server).Contains(EntityBehaviorLivestockRiding.Code) && Codes(type.Client).Contains(EntityBehaviorLivestockRiding.Code);
            bool rideable = Codes(type.Server).Contains("rideable") || Codes(type.Server).Contains("jaunt:rideable");
            bool grazing = !grazes || !feedOrFallow || Codes(type.Server).Contains("feedorfallow");
            sapi.Logger.Notification("[lwselftest] othermods riding {0}: riding {1}, rideable {2}, grazing {3} — {4}", code,
                riding, rideable, feedOrFallow ? grazing.ToString() : "no Feed or Fallow", riding && grazing ? "OK" : "FAILED");
        }
        DumpVanillaLivestock();
    }

    // Disabled behaviors ("enabled": false after *ByType) leave empty slots at the end of the array.
    static string[] Codes(EntitySidedProperties? side) =>
        side?.BehaviorsAsJsonObj?.Where(b => b != null).Select(b => b["code"].AsString()).ToArray() ?? Array.Empty<string>();

    // The server behaviors and AI tasks of vanilla livestock after all mods' patches, to spot
    // other mods whose index-based patches ("/server/behaviors/10/...") landed on the wrong one.
    void DumpVanillaLivestock()
    {
        foreach (var code in new[] { "game:sheep-bighorn-adult-female", "game:goat-nubian-adult-female", "game:pig-eurasian-adult-female", "game:chicken-hen" })
        {
            var type = sapi.World.GetEntityType(new AssetLocation(code));
            if (type?.Server?.BehaviorsAsJsonObj is not { } behaviors)
            {
                sapi.Logger.Notification("[lwselftest] vanilla {0}: not found", code);
                continue;
            }
            sapi.Logger.Notification("[lwselftest] vanilla {0} behaviors: {1}", code,
                string.Join(", ", behaviors.Select((b, i) => i + "=" + b["code"].AsString())));
            foreach (var taskai in behaviors.Where(b => b["code"].AsString() == "taskai"))
            {
                sapi.Logger.Notification("[lwselftest] vanilla {0} aitasks: {1}", code,
                    string.Join(", ", taskai["aitasks"].AsArray().Select((t, i) =>
                        i + "=" + t["code"].AsString() + "@" + t["priority"].AsFloat())));
            }
        }
    }
}
