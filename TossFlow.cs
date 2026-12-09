using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using Sts2Loc;
using Sts2PotionToss.Ui;

namespace Sts2PotionToss;

/// <summary>
/// One toss, from the Toss button to the game's own UsePotionAction.
///
/// It mirrors NPotionHolder.UsePotion / TargetNode (decompile 0.107.1) with two changes:
///   * targeting is started while <see cref="Aiming"/> is set, which makes the target manager ask
///     TossRules instead of its own side check (see TargetPatch);
///   * a wrong-side target gets an "are you sure?" first.
/// Then it calls PotionModel.EnqueueManualUse(target), exactly like Use, so the action, the
/// co-op sync and the potion's own effect code are all the game's.
/// </summary>
internal static class TossFlow
{
    /// <summary>The potion being aimed right now, or null. Only ever set on the local machine.</summary>
    internal static PotionModel? Aiming { get; private set; }

    private static MethodInfo? _shouldCancel;

    internal static bool Resolve(out string? error)
    {
        _shouldCancel = AccessTools.Method(typeof(NPotionHolder), "ShouldCancelTargeting");
        if (_shouldCancel is null) { error = "NPotionHolder.ShouldCancelTargeting not found"; return false; }
        error = null;
        return true;
    }

    internal static async Task Run(NPotionHolder holder)
    {
        var potion = holder.Potion?.Model;
        if (potion is null) return;

        // 0.3.0: Toss is now the only way to use a potion, so it must cover drinking it yourself.
        // Singleplayer outside combat has nothing on screen to aim at yourself (the clickable
        // player portraits only exist in co-op), so decide here instead of with the arrow.
        if (!TossRules.InCombat && !IsMultiplayer)
        {
            bool canDrink = potion.Usage == PotionUsage.AnyTime &&
                            TossRules.Classify(potion, potion.Owner.Creature) == TossRules.Kind.Normal;
            bool canSell = Selling.CanSellHere(potion);
            if (canDrink && !canSell) { Enqueue(holder, potion, potion.Owner.Creature, TossRules.Kind.Normal); return; }
            if (canDrink && canSell)
            {
                int choice = await Confirm.Choose(L.F("What do you want to do with {0}?", PotionName(potion)), "",
                                                  L.T("DRINK"), L.F("SELL FOR {0} GOLD", Selling.PriceOf(potion)));
                if (choice == 0) Enqueue(holder, potion, potion.Owner.Creature, TossRules.Kind.Normal);
                else if (choice == 1) { holder.DisableUntilPotionRemoved(); Selling.RequestSale(potion); }
                return;
            }
            if (!canSell) return;
            // Only selling is possible: fall through to the arrow, where the shopkeeper is the target.
        }

        Node? node;
        try
        {
            RunManager.Instance.HoveredModelTracker.OnLocalPotionSelected(potion);
            node = await Aim(holder, potion);
        }
        finally
        {
            Aiming = null;
            RunManager.Instance.HoveredModelTracker.OnLocalPotionDeselected();
        }
        if (node is null) return;

        // Tossed at the shopkeeper: a sale (spec, section 3). Every sale shows its price first.
        if (node is NMerchantButton)
        {
            if (!Selling.CanSellHere(potion)) return;
            int price = Selling.PriceOf(potion);
            if (ModMenuPage.AskBeforeSelling &&
                !await Confirm.Ask(L.F("Sell {0} for {1} gold?", PotionName(potion), price),
                                   L.T("The shopkeeper buys it and the gold is yours. The potion is gone."),
                                   L.T("SELL")))
                return;
            holder.DisableUntilPotionRemoved();
            Selling.RequestSale(potion);
            return;
        }

        var target = node switch
        {
            NCreature c => c.Entity,
            NMultiplayerPlayerState p => p.Player.Creature,
            _ => null,
        };
        if (target is null) return;

        var kind = TossRules.Classify(potion, target);
        if (kind == TossRules.Kind.NotAllowed) return;

        // 0.2.1: a "loses all its Block" toss at an
        // enemy with no Block does nothing, which looks broken. Say so before the potion is spent.
        if (ModMenuPage.AskBeforeRiskyToss && kind == TossRules.Kind.EnemyVersion &&
            EnemyVersions.For(potion.Id.Entry).Effect == EnemyVersions.Effect.LoseAllBlock && target.Block <= 0 &&
            !await Confirm.Ask(Heading(potion, target),
                               L.T("It has no Block right now, so this would do nothing and use up the potion."),
                               L.T("TOSS ANYWAY")))
            return;

        if (ModMenuPage.AskBeforeRiskyToss && TossRules.NeedsConfirm(potion, kind) &&
            !await Confirm.Ask(Heading(potion, target), Warning(potion, target, kind), L.T("TOSS")))
        {
            Main.Logger.Info($"Toss of {potion.Id.Entry} at {target.LogName} cancelled.");
            return;
        }

        Enqueue(holder, potion, target, kind);
    }

    private static bool IsMultiplayer => RunManager.Instance?.NetService?.Type.IsMultiplayer() ?? false;

    /// <summary>The same as the popup's own UsePotion: disable the slot while the action is queued.</summary>
    private static void Enqueue(NPotionHolder holder, PotionModel potion, Creature target, TossRules.Kind kind)
    {
        void DisableHolder() => holder.DisableUntilPotionRemoved();
        potion.BeforeUse += DisableHolder;
        try
        {
            Main.Logger.Info($"Tossing {potion.Id.Entry} at {target.LogName} ({kind}).");
            potion.EnqueueManualUse(target);
        }
        finally
        {
            potion.BeforeUse -= DisableHolder;
        }
    }

    private static async Task<Node?> Aim(NPotionHolder holder, PotionModel potion)
    {
        var manager = NTargetManager.Instance;
        var start = holder.GlobalPosition + Vector2.Right * holder.Size.X * 0.5f + Vector2.Down * 50f;
        bool controller = NControllerManager.Instance?.IsUsingDirectionalNavigation ?? false;

        Aiming = potion;
        // Any single-target type passes StartTargeting's own guard; TargetPatch replaces the
        // type-based side check while Aiming is set.
        manager.StartTargeting(TargetType.AnyEnemy, start,
            controller ? TargetMode.Controller : TargetMode.ClickMouseToTarget,
            () => (bool)(_shouldCancel?.Invoke(holder, null) ?? false), null);

        // Controller: every potion now goes through the arrow (0.3.0), so start it somewhere
        // sensible: on your own character in a fight, or the first player portrait outside one.
        if (controller)
        {
            try
            {
                if (TossRules.InCombat)
                    NCombatRoom.Instance?.GetCreatureNode(potion.Owner.Creature)?.Hitbox.TryGrabFocus();
                else
                    NRun.Instance?.GlobalUi.MultiplayerPlayerContainer.FirstPlayerState?.Hitbox.TryGrabFocus();
            }
            catch (Exception ex) { Main.Logger.Warn($"Could not place the controller cursor: {ex.Message}"); }
        }

        var node = await manager.SelectionFinished();
        NCombatRoom.Instance?.EnableControllerNavigation();
        return node;
    }

    private static string PotionName(PotionModel potion)
    {
        try { return potion.Title.GetFormattedText(); }
        catch { return potion.Id.Entry; }
    }

    private static string TargetName(PotionModel potion, Creature target)
    {
        if (target == potion.Owner.Creature) return L.T("yourself");
        if (target.Player is { } player)
        {
            try { return PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, player.NetId); }
            catch { return L.T("your partner"); }
        }
        return target.Name;
    }

    private static string Heading(PotionModel potion, Creature target) =>
        L.F("Toss {0} at {1}?", PotionName(potion), TargetName(potion, target));

    private static string Warning(PotionModel potion, Creature target, TossRules.Kind kind)
    {
        string who = TargetName(potion, target);
        switch (kind)
        {
            case TossRules.Kind.LiteralHelpsEnemy:
                return L.F("This helps {0}: it gets the full effect of the potion, just as you would.", who);
            case TossRules.Kind.EnemyVersion:
                return L.F("This helps {0}. {1}", who, EnemyVersions.Describe(potion.Id.Entry));
            case TossRules.Kind.AllOnPlayerSide:
                return L.T("This hurts your side: it hits every player, the same way it would hit every enemy.");
        }

        string text = target == potion.Owner.Creature
            ? L.T("This hurts you: you get the full effect of the potion.")
            : L.F("This hurts {0}: they get the full effect of the potion.", who);
        if (TossRules.CanKill.Contains(potion.Id.Entry))
            text += L.T(" This one can kill outright.");
        return text;
    }

    // ------------------------------------------------------------------ targeting

    /// <summary>
    /// While a toss is being aimed, the target manager's side check defers to TossRules. That's
    /// what lets the arrow land on a partner, yourself or an enemy, but only where a toss is
    /// actually allowed.
    /// </summary>
    [HarmonyPatch(typeof(NTargetManager), "AllowedToTargetCreature")]
    private static class TargetPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature creature, ref bool __result)
        {
            if (Aiming is not { } potion) return true;
            try
            {
                // A creature is only a target when the potion is usable right now. In a shop,
                // Toss may be enabled just so a combat-only potion can be sold.
                bool usableNow = TossRules.InCombat || potion.Usage == PotionUsage.AnyTime ||
                                 potion is MegaCrit.Sts2.Core.Models.Potions.FairyInABottle;
                __result = usableNow &&
                           TossRules.Classify(potion, creature) != TossRules.Kind.NotAllowed &&
                           (TossRules.InCombat || creature.IsPlayer);
            }
            catch (Exception ex)
            {
                Main.Logger.Warn($"Toss targeting check failed: {ex.Message}");
                __result = false;
            }
            return false;
        }
    }
}
