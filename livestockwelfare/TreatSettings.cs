using System;
using System.Linq;

namespace livestockwelfare;

/// <summary>
/// Treats: animals that follow a player holding food they eat, and take it from the hand (sneak +
/// hold right click). Chickens by default, so they can be led into the coop with a handful of grain.
/// </summary>
public class TreatSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>Animals that follow food and take it from the hand (wildcards).</summary>
    public string[] AnimalCodes { get; set; } = { "game:chicken-*" };
    /// <summary>
    /// Kept animals (not wild ones) follow a player holding their ground food, so they can be led from
    /// pen to pen and fed where it is set down: grain for chickens, a hay bale (or a dry grass bundle)
    /// for sheep, goats and cattle, vegetables for pigs (set down on the ground, they eat them from there).
    /// They don't take it from the hand.
    /// </summary>
    public LureFood[] LureFoods { get; set; } =
    {
        new() { AnimalCodes = new[] { "game:chicken-*" }, FoodCodes = new[] { "game:grain-*" }, TameFoodCodes = new[] { "game:grain-*" } },
        new()
        {
            AnimalCodes = new[] { "game:goat-*", "game:sheep-*", "tradlivestock:sheep-*", "tradlivestock:cow-*", "bovinae:*", "tamablesfotsa:*bovinae*" },
            FoodCodes = new[] { "livestockwelfare:haybale-*", "livestockwelfare:drygrassbundle", "feverstonewilds:drygrassbundle" },
            TameFoodCodes = new[] { "livestockwelfare:drygrassbundle", "feverstonewilds:drygrassbundle" },
        },
        new()
        {
            AnimalCodes = new[] { "game:pig-*", "tradlivestock:pig-*", "cervinae:*", "tamablesfotsa:*cervini*" },
            FoodCodes = new[] { "game:vegetable-*" },
            TameFoodCodes = new[] { "game:vegetable-*" },
        },
        // Riding animals: a wild horse is tamed by hand before it can be broken in (RidingSettings).
        new()
        {
            AnimalCodes = new[] { "feverstonewilds:horse-*", "feverstonewilds:taminghorse-*", "feverstonewilds:bison-*", "equusferus:*" },
            FoodCodes = new[] { "livestockwelfare:haybale-*", "game:vegetable-carrot","livestockwelfare:drygrassbundle", "feverstonewilds:drygrassbundle" },
            TameFoodCodes = new[] { "game:vegetable-carrot", "game:fruit-redapple", "game:fruit-yellowapple", "game:fruit-pinkapple", "livestockwelfare:drygrassbundle", "feverstonewilds:drygrassbundle" },
        },
    };
    /// <summary>
    /// Taming wild animals (those in LureFoods): crouch near one with its food in hand (LureFood.TameFoodCodes)
    /// and it stops running away; stay crouched and still, and after a while it comes to take the food
    /// from the hand. Fed like that once a day, it stays around the spot and trusts the player more.
    /// </summary>
    public bool Taming { get; set; } = true;
    /// <summary>Seconds (on average) a crouching player must wait before the animal comes to eat.</summary>
    public double TamePatienceSeconds { get; set; } = 10;
    /// <summary>Daily feedings that make it one generation tamer (generation 1: no longer runs away; 2: can be roped).</summary>
    public int TameFeedingsPerGeneration { get; set; } = 3;
    /// <summary>Taming by hand goes up to this generation.</summary>
    public int TameMaxGeneration { get; set; } = 2;
    /// <summary>Once fed by hand, the animal stays within this many blocks of the spot until tame.</summary>
    public int TameHomeRadius { get; set; } = 16;
    /// <summary>
    /// Whether animals walk after a player holding their food (LureFoods, treats). Off, they still
    /// eat from the hand, troughs and food set down on the ground, and wild ones can still be tamed.
    /// </summary>
    public bool FollowHeldFood { get; set; } = true;
    /// <summary>
    /// Seconds the food must be held before they come, so food scrolled past in the hotbar doesn't
    /// draw them in.
    /// </summary>
    public double FollowAfterSeconds { get; set; } = 2;
    /// <summary>Distance (blocks) from which they notice the food in a player's hand.</summary>
    public int FollowRadius { get; set; } = 10;
    /// <summary>How close (blocks) they come to the player, from the edge of their body.</summary>
    public double FollowDistance { get; set; } = 2;

    /// <summary>After a treat from the hand, the animal takes the next one only after this many in-game hours.</summary>
    public double HandFeedCooldownHours { get; set; } = 1;

    // Plain dry grass grooms (sneak + hold right click), which got in the way of feeding by hand:
    // configs written before 0.19 lure with it, so it becomes the dry grass bundle there too.
    static readonly string[] Bundles = { "livestockwelfare:drygrassbundle", "feverstonewilds:drygrassbundle" };

    static string[] BundleInsteadOfGrass(string[] codes) =>
        !codes.Contains("game:drygrass") ? codes
        : codes.Where(c => c != "game:drygrass").Concat(Bundles.Where(b => !codes.Contains(b))).ToArray();

    // The vegetable pile is no longer made (0.19): vegetables set down on the ground feed the animals
    // instead, so older configs lure with the vegetables themselves.
    const string PilePrefix = "livestockwelfare:vegetablepile-";

    static string VegetableInsteadOfPile(string code) =>
        code.StartsWith(PilePrefix) ? "game:vegetable-" + code.Substring(PilePrefix.Length).Split('-')[0]
        // The same for scattered grain: grain set down on the ground feeds the hens.
        : code.StartsWith(ScatteredPrefix) ? "game:grain-" + code.Substring(ScatteredPrefix.Length).Split('-')[0]
        : code;

    const string ScatteredPrefix = "livestockwelfare:scatteredgrain-";

    public void Sanitize()
    {
        AnimalCodes ??= Array.Empty<string>();
        LureFoods = (LureFoods ?? Array.Empty<LureFood>()).Where(lure => lure != null).ToArray();
        foreach (var lure in LureFoods)
        {
            lure.AnimalCodes ??= Array.Empty<string>();
            lure.FoodCodes ??= Array.Empty<string>();
            lure.TameFoodCodes ??= Array.Empty<string>();
            lure.FoodCodes = BundleInsteadOfGrass(lure.FoodCodes);
            lure.TameFoodCodes = BundleInsteadOfGrass(lure.TameFoodCodes);
            lure.FoodCodes = lure.FoodCodes.Select(VegetableInsteadOfPile).Distinct().ToArray();
        }
        FollowRadius = Math.Clamp(FollowRadius, 0, 32);
        // 1.5 was the default before 0.19, when big animals walked right into the player.
        if (FollowDistance == 1.5) FollowDistance = 2;
        FollowDistance = Math.Clamp(FollowDistance, 0.5, 8);
        FollowAfterSeconds = Math.Clamp(FollowAfterSeconds, 0, 30);
        if (HandFeedCooldownHours < 0) HandFeedCooldownHours = 0;
        TamePatienceSeconds = Math.Clamp(TamePatienceSeconds, 0, 600);
        TameFeedingsPerGeneration = Math.Clamp(TameFeedingsPerGeneration, 1, 100);
        TameMaxGeneration = Math.Clamp(TameMaxGeneration, 0, 10);
        TameHomeRadius = Math.Clamp(TameHomeRadius, 4, 64);
    }
}

/// <summary>Kept animals (wildcards) and the ground foods (item or block wildcards) that lure them.</summary>
public class LureFood
{
    public string[] AnimalCodes { get; set; } = Array.Empty<string>();
    public string[] FoodCodes { get; set; } = Array.Empty<string>();
    /// <summary>Food a wild one of these takes from the hand to be tamed (see TreatSettings.Taming).</summary>
    public string[] TameFoodCodes { get; set; } = Array.Empty<string>();
}
