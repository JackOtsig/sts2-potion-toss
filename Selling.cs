using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2PotionToss;

/// <summary>
/// Selling a potion by tossing it at the shopkeeper (spec, section 3).
///
/// WHY ITS OWN ACTION: the game's UsePotionAction can't say "aimed at the merchant" for most
/// potions. With no target, out of combat, ExecuteAction aims it at the drinker instead (only
/// Foul Potion has the TargetedNoCreature type that avoids this). So a sale is a mod GameAction,
/// enqueued through ActionQueueSynchronizer.RequestEnqueue exactly like Co-op Reward Trading's
/// swap: the host orders it and every peer removes the potion and pays the gold identically.
/// Mod action types are found by reflection (ActionTypes.Initialize), and the Sts2PotionToss
/// prefix keeps the short type name unique, which the wire-ID sort depends on.
/// </summary>
internal static class Selling
{
    /// <summary>Half the shop price by rarity (spec). Shop: Common 50, Uncommon 75, Rare 100.</summary>
    private static int Baseline(PotionRarity rarity) => rarity switch
    {
        PotionRarity.Common => 25,
        PotionRarity.Uncommon => 37,
        PotionRarity.Rare => 50,
        PotionRarity.Event => 37,
        PotionRarity.Token => 10,
        _ => 25,
    };

    /// <summary>The hand tweaks from the spec. Always below what the shop charges.</summary>
    private static readonly Dictionary<string, int> Tweaks = new(StringComparer.Ordinal)
    {
        ["FAIRY_IN_A_BOTTLE"] = 75,
        ["FRUIT_JUICE"] = 60,
        ["ENTROPIC_BREW"] = 60,
        ["POTION_OF_CAPACITY"] = 45,
        ["BLESSING_OF_THE_FORGE"] = 45,
        ["SWIFT_POTION"] = 20,
        ["SPEED_POTION"] = 20,
        ["FIRE_POTION"] = 20,
        ["POTION_OF_DOOM"] = 20,
    };

    /// <summary>MerchantPotionEntry's prices, before its 5% either way.</summary>
    private static int ShopPrice(PotionRarity rarity) => rarity switch
    {
        PotionRarity.Rare => 100,
        PotionRarity.Uncommon => 75,
        _ => 50,
    };

    /// <summary>
    /// The prices above are for the default of 50%, and move with the host's setting. The limit of
    /// 75% also covers the tweaked ones, so a higher setting can't make buying and reselling pay.
    /// </summary>
    internal static int PriceOf(PotionModel potion)
    {
        int price = Tweaks.TryGetValue(potion.Id.Entry, out int tweaked) ? tweaked : Baseline(potion.Rarity);
        return Math.Min(price * HostRules.Current.SellPercent / 50, ShopPrice(potion.Rarity) * 75 / 100);
    }

    /// <summary>In a shop, out of combat, with the shopkeeper on screen (the same test Foul Potion uses).</summary>
    internal static bool CanSellHere(PotionModel potion)
    {
        if (!HostRules.Current.SellPotions || potion is FoulPotion || TossRules.InCombat) return false;
        var owner = potion.Owner;
        if (owner is null || owner.Creature.IsDead || !owner.CanUseOrRemovePotions) return false;
        var room = owner.RunState.CurrentRoom;
        return room is MerchantRoom && FoulPotion.GetFoulPotionMerchantTarget(room).button != null;
    }

    internal static void RequestSale(PotionModel potion)
    {
        var owner = potion.Owner;
        int slot = owner.GetPotionSlotIndex(potion);
        if (slot < 0) return;
        Main.Logger.Info($"Selling {potion.Id.Entry} from slot {slot} for {PriceOf(potion)} gold.");
        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(
            new Sts2PotionTossSellAction(owner, slot, potion.Id.Entry));
    }
}

public class Sts2PotionTossSellAction : GameAction
{
    private readonly Player _seller;
    private readonly int _slot;
    private readonly string _potionId;

    public override ulong OwnerId => _seller.NetId;

    /// <summary>Selling only happens in a shop, out of combat.</summary>
    public override GameActionType ActionType => GameActionType.NonCombat;

    public Sts2PotionTossSellAction(Player seller, int slot, string potionId)
    {
        _seller = seller;
        _slot = slot;
        _potionId = potionId;
    }

    protected override async Task ExecuteAction()
    {
        try
        {
            // Re-check on every peer: the belt is part of the synced state, so this agrees everywhere.
            var potion = _seller.GetPotionAtSlotIndex(_slot);
            if (potion is null || potion.Id.Entry != _potionId)
            {
                Main.Logger.Warn($"Sale dropped: slot {_slot} no longer holds {_potionId}.");
                return;
            }

            int price = Selling.PriceOf(potion);
            await PotionCmd.Discard(potion);
            await PlayerCmd.GainGold(price, _seller);
            Main.Logger.Info($"Sold {_potionId} for {price} gold.");
        }
        catch (Exception ex)
        {
            // A throw in here would stall the action queue for everyone.
            Main.Logger.Error($"Sale failed: {ex}");
        }
    }

    public override INetAction ToNetAction() => new NetSts2PotionTossSellAction
    {
        slot = _slot,
        potionId = _potionId,
    };

    public override string ToString() => $"Sts2PotionTossSellAction {_potionId}@{_slot} ({_seller.NetId})";
}

public struct NetSts2PotionTossSellAction : INetAction, IPacketSerializable
{
    public int slot;
    public string potionId;

    public GameAction ToGameAction(Player player) => new Sts2PotionTossSellAction(player, slot, potionId);

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(slot);
        writer.WriteString(potionId ?? "");
    }

    public void Deserialize(PacketReader reader)
    {
        slot = reader.ReadInt();
        potionId = reader.ReadString();
    }

    public override string ToString() => $"NetSts2PotionTossSellAction {potionId}@{slot}";
}
