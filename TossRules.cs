using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;

namespace Sts2PotionToss;

/// <summary>
/// Who a potion can be tossed at, and what that toss does.
///
/// THIS IS THE CO-OP CONTRACT. Classify runs on every machine: in the targeting UI (what you may
/// aim at), in PotionModel.IsValidTarget (what UsePotionAction.ExecuteAction accepts on every
/// peer) and in the OnUse intercept (what the toss does). It depends only on the potion, its
/// owner and the target, never on local UI state, so every peer accepts and resolves a toss the
/// same way. A toss travels as the game's own UsePotionAction with the target attached.
/// The settings it checks are the host's (HostRules).
/// </summary>
internal static class TossRules
{
    internal enum Kind
    {
        NotAllowed,
        /// <summary>The potion's own target: exactly like Use.</summary>
        Normal,
        /// <summary>A player buff that works on any creature, thrown at an enemy: its own code runs.</summary>
        LiteralHelpsEnemy,
        /// <summary>A single-enemy potion thrown at a player: its own code runs.</summary>
        LiteralHurtsPlayer,
        /// <summary>An all-enemies potion thrown at a player: hits every creature on the players' side.</summary>
        AllOnPlayerSide,
        /// <summary>An all-enemies potion thrown at an enemy: its own code (every enemy).</summary>
        AllOnEnemySide,
        /// <summary>A self-only potion thrown at another player: it works as if they drank it.</summary>
        PartnerDrinks,
        /// <summary>A character-specific self-only potion thrown at a player of another character.</summary>
        PartnerFallbackBlock,
        /// <summary>Fairy in a Bottle thrown at another player: it moves into their belt.</summary>
        FairyToPartner,
        /// <summary>A player-only potion thrown at an enemy: its enemy version from <see cref="EnemyVersions"/>.</summary>
        EnemyVersion,
    }

    /// <summary>Player potions whose effect works on any creature (spec group A).</summary>
    private static readonly HashSet<string> ActsOnAnyCreature = new(StringComparer.Ordinal)
    {
        "BLOCK_POTION", "BLOOD_POTION", "DEXTERITY_POTION", "FLEX_POTION", "FRUIT_JUICE", "FYSH_OIL",
        "GHOST_IN_A_JAR", "HEART_OF_IRON", "LIQUID_BRONZE", "LUCKY_TONIC", "MAZALETHS_GIFT",
        "REGEN_POTION", "SHIP_IN_A_BOTTLE", "SPEED_POTION", "STRENGTH_POTION", "FORTIFIER",
    };

    /// <summary>Self-only potions that only work for one character (spec: otherwise 10 Block).</summary>
    private static readonly Dictionary<string, string> CharacterOnly = new(StringComparer.Ordinal)
    {
        ["BONE_BREW"] = "NECROBINDER",
        ["POT_OF_GHOULS"] = "NECROBINDER",
        ["STAR_POTION"] = "REGENT",
        ["FOCUS_POTION"] = "DEFECT",
        ["POTION_OF_CAPACITY"] = "DEFECT",
        ["ESSENCE_OF_DARKNESS"] = "DEFECT",
        ["CUNNING_POTION"] = "SILENT",
    };

    /// <summary>Enemy potions that get a stronger warning when thrown at a player.</summary>
    internal static readonly HashSet<string> CanKill = new(StringComparer.Ordinal) { "POTION_OF_DOOM" };

    [ThreadStatic] private static bool _askingVanilla;

    /// <summary>
    /// Set during a targetless PotionModel.EnqueueManualUse, i.e. a plain Use with no target
    /// picked. That method asks IsValidTarget(Owner.Creature) to decide whether to aim the potion
    /// at its drinker; widening that answer would turn a normal Explosive Ampoule into a hit on
    /// your own side. Tosses always pass an explicit target, so they never set this.
    /// </summary>
    [ThreadStatic] private static bool _vanillaUse;

    [HarmonyPatch(typeof(PotionModel), nameof(PotionModel.EnqueueManualUse))]
    private static class EnqueueGuard
    {
        [HarmonyPrefix]
        private static void Prefix(Creature? target) => _vanillaUse = target is null;

        [HarmonyFinalizer]
        private static Exception? Finalizer(Exception? __exception)
        {
            _vanillaUse = false;
            return __exception;
        }
    }

    internal static bool InCombat => CombatManager.Instance is { IsInProgress: true };

    internal static Kind Classify(PotionModel potion, Creature? target)
    {
        if (target is null || !target.IsAlive || potion.Owner?.Creature is not { } owner) return Kind.NotAllowed;

        // Foul Potion keeps its vanilla behaviour everywhere (spec).
        if (potion is FoulPotion) return VanillaValid(potion, target) ? Kind.Normal : Kind.NotAllowed;

        bool isEnemy = !target.IsPlayer && target.Side != owner.Side;
        bool isOtherPlayer = target.IsPlayer && target != owner;
        string id = potion.Id.Entry;
        var rules = HostRules.Current;

        // Fairy in a Bottle is automatic, so the game never lets you use it on anyone.
        if (potion is FairyInABottle)
        {
            if (isOtherPlayer) return rules.PassFairy && target.Player!.HasOpenPotionSlots ? Kind.FairyToPartner : Kind.NotAllowed;
            return isEnemy && rules.PlayerPotionsAtEnemies ? Kind.EnemyVersion : Kind.NotAllowed;
        }

        switch (potion.TargetType)
        {
            case TargetType.AllEnemies:
                // It hits every creature on the target's side.
                if (isEnemy) return Kind.AllOnEnemySide;
                return target.IsPlayer && rules.HarmPlayers ? Kind.AllOnPlayerSide : Kind.NotAllowed;

            case TargetType.AnyEnemy:
                if (VanillaValid(potion, target)) return Kind.Normal;
                return target.IsPlayer && rules.HarmPlayers ? Kind.LiteralHurtsPlayer : Kind.NotAllowed;

            case TargetType.AnyPlayer:
                if (VanillaValid(potion, target)) return Kind.Normal;
                if (!isEnemy || !rules.PlayerPotionsAtEnemies) return Kind.NotAllowed;
                return ActsOnAnyCreature.Contains(id) ? Kind.LiteralHelpsEnemy : Kind.EnemyVersion;

            case TargetType.Self:
                if (target == owner) return Kind.Normal;
                if (isEnemy) return rules.PlayerPotionsAtEnemies ? Kind.EnemyVersion : Kind.NotAllowed;
                if (isOtherPlayer)
                {
                    return CharacterOnly.TryGetValue(id, out var character) &&
                           !string.Equals(target.Player!.Character.Id.Entry, character, StringComparison.Ordinal)
                        ? Kind.PartnerFallbackBlock
                        : Kind.PartnerDrinks;
                }
                return Kind.NotAllowed;

            default:
                return VanillaValid(potion, target) ? Kind.Normal : Kind.NotAllowed;
        }
    }

    /// <summary>Does this toss help an enemy or hurt a player? Those ask "are you sure?" first.</summary>
    internal static bool NeedsConfirm(PotionModel potion, Kind kind) => kind switch
    {
        Kind.LiteralHelpsEnemy or Kind.LiteralHurtsPlayer or Kind.AllOnPlayerSide => true,
        Kind.EnemyVersion => EnemyVersions.HelpsEnemy(potion.Id.Entry),
        _ => false,
    };

    /// <summary>Toss is offered on every potion except Foul Potion (spec).</summary>
    internal static bool OffersToss(PotionModel potion) => potion is not FoulPotion;

    private static bool VanillaValid(PotionModel potion, Creature target)
    {
        _askingVanilla = true;
        try { return potion.IsValidTarget(target); }
        finally { _askingVanilla = false; }
    }

    /// <summary>
    /// Accept a toss target wherever the game checks one. Only widens the answer, and only for an
    /// explicit, living target the rules allow, so vanilla Use (which never sends such a target)
    /// behaves exactly as before.
    /// </summary>
    [HarmonyPatch(typeof(PotionModel), nameof(PotionModel.IsValidTarget))]
    private static class IsValidTargetPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PotionModel __instance, Creature? target, ref bool __result)
        {
            if (__result || _askingVanilla || _vanillaUse || target is null) return;
            try
            {
                if (Classify(__instance, target) != Kind.NotAllowed) __result = true;
            }
            catch (Exception ex)
            {
                Main.Logger.Warn($"Toss target check failed, using the game's answer: {ex.Message}");
            }
        }
    }
}
