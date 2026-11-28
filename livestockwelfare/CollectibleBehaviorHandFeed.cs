using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Common.Entities;

namespace livestockwelfare;

/// <summary>
/// Added in code to food and liquid containers: sneak + hold right click on a hungry lamb, kid or
/// piglet that cannot suckle feeds it by hand (see EntityBehaviorLivestockNursing.HandFeed). The baby
/// stands still and eats while the player holds the food out. Animals that take treats (chickens, see
/// TreatSettings) take a bit of their food the same way, and a sick animal its medicine
/// (LivestockMedicine, also added to herbs that aren't food). Anywhere else the item works as usual
/// (eating, drinking, milking).
/// </summary>
public class CollectibleBehaviorHandFeed : CollectibleBehavior
{
    public const string Code = "livestockwelfare.handfeed";

    const float FeedSeconds = 1.5f;
    // The player holds the item out, like vanilla does for most "use on something" actions.
    const string PlayerAnimation = "interactstatic";
    const string BabyAnimation = "eat";

    public CollectibleBehaviorHandFeed(CollectibleObject collObj) : base(collObj) { }

    // The animal that would eat this from the hand now, or null.
    static Entity? Target(ItemSlot slot, EntityAgent byEntity, EntitySelection? entitySel)
    {
        if (!byEntity.Controls.ShiftKey || entitySel?.Entity is not { } entity) return null;
        // Medicine for a sick animal comes first: a herb or potion isn't its food anyway.
        if (LivestockMedicine.WouldTake(entity, slot.Itemstack)) return entity;
        if (entity.GetBehavior<EntityBehaviorLivestockNursing>() is { } nursing)
        {
            return nursing.WantsHandFeeding && nursing.CanHandFeedWith(slot.Itemstack) ? entity : null;
        }
        return LivestockTreats.TakesFromHand(entity) && LivestockTreats.Eats(entity, slot.Itemstack) && LivestockTreats.Refusal(entity) == null ? entity : null;
    }

    // Fed by hand at all: an orphaned baby, an animal that takes treats, or medicine for any animal that falls sick.
    static bool HandFed(ItemSlot slot, EntitySelection? entitySel) =>
        entitySel?.Entity is { } entity && (entity.HasBehavior<EntityBehaviorLivestockNursing>() || LivestockTreats.TakesFromHand(entity)
            || LivestockMedicine.CanTreat(entity) && LivestockMedicine.IsRemedy(slot.Itemstack, out _));

    // Food it would eat, but not now: the reason (a lang key).
    static string? Refusal(ItemSlot slot, EntitySelection? entitySel)
    {
        if (entitySel?.Entity is not { } entity) return null;
        // Medicine it doesn't need now (not sick), unless it is also food it eats by hand: then the food's reason.
        if (LivestockMedicine.Refusal(entity, slot.Itemstack) is { } medicineReason && !IsHandFood(slot, entity)) return medicineReason;
        return FoodRefusal(slot, entity);
    }

    static bool IsHandFood(ItemSlot slot, Entity entity) =>
        entity.GetBehavior<EntityBehaviorLivestockNursing>() is { } baby
            ? baby.CanHandFeedWith(slot.Itemstack)
            : LivestockTreats.TakesFromHand(entity) && LivestockTreats.Eats(entity, slot.Itemstack);

    static string? FoodRefusal(ItemSlot slot, Entity entity)
    {
        if (entity.GetBehavior<EntityBehaviorLivestockNursing>() is { } baby)
        {
            return baby.CanHandFeedWith(slot.Itemstack) ? baby.HandFeedRefusal : null;
        }
        return LivestockTreats.TakesFromHand(entity) && LivestockTreats.Eats(entity, slot.Itemstack) ? LivestockTreats.Refusal(entity) : null;
    }

    // The animal stands still and eats while being fed (server side).
    static void KeepEating(EntityAgent byEntity, EntitySelection entitySel)
    {
        if (byEntity.World.Side == EnumAppSide.Server)
        {
            entitySel.Entity.GetBehavior<EntityBehaviorLivestockHygiene>()?.HoldStill(1, BabyAnimation);
        }
    }

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handHandling, ref EnumHandling handling)
    {
        if (!firstEvent)
        {
            // The right button still held after a feeding: without this the click falls through to
            // the animal, and Pet AI opens its command window for a tamed one.
            if (byEntity.Controls.ShiftKey && (Target(slot, byEntity, entitySel) != null || Refusal(slot, entitySel) != null))
            {
                handHandling = EnumHandHandling.PreventDefaultAction;
                handling = EnumHandling.PreventSubsequent;
            }
            return;
        }
        if (Target(slot, byEntity, entitySel) == null)
        {
            // Food it would eat, but not now: say why, instead of the player eating it.
            if (byEntity.Controls.ShiftKey && Refusal(slot, entitySel) is { } reason)
            {
                handHandling = EnumHandHandling.PreventDefaultAction;
                handling = EnumHandling.PreventSubsequent;
                (byEntity.World.Api as ICoreClientAPI)?.TriggerIngameError(this, "handfeed", Lang.Get(reason));
            }
            return;
        }

        // PreventDefaultAction (not PreventDefault): it is what stops a liquid container from being
        // drunk from instead.
        handHandling = EnumHandHandling.PreventDefaultAction;
        handling = EnumHandling.PreventSubsequent;
        KeepEating(byEntity, entitySel);
    }

    public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandling handling)
    {
        if (!byEntity.Controls.ShiftKey || !HandFed(slot, entitySel))
        {
            return true;
        }

        handling = EnumHandling.PreventSubsequent;
        if (Target(slot, byEntity, entitySel) == null) return false;
        KeepEating(byEntity, entitySel);
        return secondsUsed < FeedSeconds;
    }

    public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandling handling)
    {
        if (!byEntity.Controls.ShiftKey || !HandFed(slot, entitySel)) return;

        handling = EnumHandling.PreventSubsequent;
        if (byEntity.World.Side != EnumAppSide.Server) return;
        if (secondsUsed < FeedSeconds - 0.1f) return;
        if (Target(slot, byEntity, entitySel) is not { } entity) return;
        if (LivestockMedicine.WouldTake(entity, slot.Itemstack)) LivestockMedicine.Give(entity, slot, byEntity);
        else if (entity.GetBehavior<EntityBehaviorLivestockNursing>() is { } nursing) nursing.HandFeed(slot, byEntity);
        else LivestockTreats.HandFeed(entity, slot, byEntity);
    }

    // Food would otherwise show the player eating it.
    public override string GetHeldTpUseAnimation(ItemSlot activeHotbarSlot, Entity forEntity, ref EnumHandling bhHandling)
    {
        if (forEntity is EntityPlayer player && Target(activeHotbarSlot, player, player.Player?.CurrentEntitySelection) != null)
        {
            bhHandling = EnumHandling.PreventDefault;
            return PlayerAnimation;
        }
        return base.GetHeldTpUseAnimation(activeHotbarSlot, forEntity, ref bhHandling);
    }
}
