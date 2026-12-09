using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Sts2Loc;

namespace Sts2PotionToss;

/// <summary>
/// The enemy version of every potion that only makes sense for a player. Edit the table, rebuild.
/// </summary>
internal static class EnemyVersions
{
    internal enum Effect { Strength, Block, Heal, HealPercent, LoseAllBlock, RandomStrength, GainOrLoseStrength, StrengthAndBlock }

    internal readonly record struct Version(Effect Effect, int A = 0, int B = 0);

    private static readonly Dictionary<string, Version> Table = new(StringComparer.Ordinal)
    {
        ["ATTACK_POTION"] = new(Effect.Strength, 2),
        ["COLORLESS_POTION"] = new(Effect.Strength, 2),
        ["POWER_POTION"] = new(Effect.RandomStrength, 1, 3),
        ["SKILL_POTION"] = new(Effect.Block, 10),
        ["COSMIC_CONCOCTION"] = new(Effect.Strength, 3),
        ["OROBIC_ACID"] = new(Effect.StrengthAndBlock, 2, 8),
        ["CUNNING_POTION"] = new(Effect.Strength, 2),
        ["POT_OF_GHOULS"] = new(Effect.Heal, 10),
        ["LIQUID_MEMORIES"] = new(Effect.Block, 10),
        ["DROPLET_OF_PRECOGNITION"] = new(Effect.Block, 10),
        ["STABLE_SERUM"] = new(Effect.Block, 10),
        ["TOUCH_OF_INSANITY"] = new(Effect.Strength, 1),
        ["ENERGY_POTION"] = new(Effect.Strength, 2),
        ["CURE_ALL"] = new(Effect.Strength, 1),
        ["RADIANT_TINCTURE"] = new(Effect.Strength, 2),
        ["SWIFT_POTION"] = new(Effect.Strength, 1),
        ["CLARITY"] = new(Effect.Strength, 1),
        ["GAMBLERS_BREW"] = new(Effect.GainOrLoseStrength, 1, 3),
        ["SNECKO_OIL"] = new(Effect.GainOrLoseStrength, 1, 3),
        ["DISTILLED_CHAOS"] = new(Effect.GainOrLoseStrength, 1, 3),
        ["ASHWATER"] = new(Effect.LoseAllBlock),
        ["GLOWWATER_POTION"] = new(Effect.LoseAllBlock),
        ["BLESSING_OF_THE_FORGE"] = new(Effect.Strength, 2),
        ["BOTTLED_POTENTIAL"] = new(Effect.Block, 10),
        ["FAIRY_IN_A_BOTTLE"] = new(Effect.HealPercent, 30),
        ["ENTROPIC_BREW"] = new(Effect.Heal, 5),
        ["POTION_OF_CAPACITY"] = new(Effect.Heal, 5),
        ["SOLDIERS_STEW"] = new(Effect.Heal, 5),
        ["DUPLICATOR"] = new(Effect.Heal, 5),
        ["ESSENCE_OF_DARKNESS"] = new(Effect.Heal, 5),
        ["GIGANTIFICATION_POTION"] = new(Effect.Strength, 2),
        ["FOCUS_POTION"] = new(Effect.Strength, 2),
        ["STAR_POTION"] = new(Effect.Strength, 1),
        ["BONE_BREW"] = new(Effect.Block, 15),
        ["KINGS_COURAGE"] = new(Effect.Strength, 2),
    };

    /// <summary>Spec: anything not in the list heals the enemy 5 HP (rarely worth it).</summary>
    internal static Version For(string id)
    {
        var v = Table.TryGetValue(id, out var listed) ? listed : new Version(Effect.Heal, 5);
        return v with { A = Scale(v.A), B = Scale(v.B) };
    }

    /// <summary>The host's "Enemy version amount", rounded, and never down to nothing.</summary>
    private static int Scale(int amount) =>
        amount == 0 ? 0 : Math.Max(1, (amount * HostRules.Current.EnemyVersionPercent + 50) / 100);

    /// <summary>Only "loses all its Block" helps you; everything else gets the confirm.</summary>
    internal static bool HelpsEnemy(string id) => For(id).Effect != Effect.LoseAllBlock;

    /// <summary>Plain-English line for the confirm, e.g. "It will gain 2 Strength."</summary>
    internal static string Describe(string id)
    {
        var v = For(id);
        return v.Effect switch
        {
            Effect.Strength => L.F("It will gain {0} Strength.", v.A),
            Effect.Block => L.F("It will gain {0} Block.", v.A),
            Effect.Heal => L.F("It will heal {0} HP.", v.A),
            Effect.HealPercent => L.F("It will heal {0}% of its Max HP.", v.A),
            Effect.LoseAllBlock => L.T("It will lose all its Block."),
            Effect.RandomStrength => L.F("It will gain {0} to {1} Strength (random).", v.A, v.B),
            Effect.GainOrLoseStrength => L.F("It will gain or lose {0} to {1} Strength (random).", v.A, v.B),
            Effect.StrengthAndBlock => L.F("It will gain {0} Strength and {1} Block.", v.A, v.B),
            _ => "",
        };
    }

    internal static async Task Apply(PlayerChoiceContext ctx, PotionModel potion, Creature target)
    {
        var v = For(potion.Id.Entry);
        var source = potion.Owner.Creature;
        // Shared run RNG: every peer runs this inside the same action, so they draw the same number.
        var rng = potion.Owner.RunState.Rng.Niche;

        switch (v.Effect)
        {
            case Effect.Strength:
                await PowerCmd.Apply<StrengthPower>(ctx, target, v.A, source, null);
                break;
            case Effect.Block:
                await CreatureCmd.GainBlock(target, v.A, ValueProp.Unpowered, null);
                break;
            case Effect.Heal:
                await CreatureCmd.Heal(target, v.A);
                break;
            case Effect.HealPercent:
                await CreatureCmd.Heal(target, Math.Max(target.MaxHp * v.A / 100m, 1m));
                break;
            case Effect.LoseAllBlock:
                if (target.Block > 0) await CreatureCmd.LoseBlock(ctx, target, target.Block, source);
                break;
            case Effect.RandomStrength:
                await PowerCmd.Apply<StrengthPower>(ctx, target, rng.NextInt(v.A, v.B + 1), source, null);
                break;
            case Effect.GainOrLoseStrength:
            {
                int amount = rng.NextInt(v.A, v.B + 1) * (rng.NextInt(0, 2) == 0 ? 1 : -1);
                await PowerCmd.Apply<StrengthPower>(ctx, target, amount, source, null);
                break;
            }
            case Effect.StrengthAndBlock:
                await PowerCmd.Apply<StrengthPower>(ctx, target, v.A, source, null);
                await CreatureCmd.GainBlock(target, v.B, ValueProp.Unpowered, null);
                break;
        }
    }
}

/// <summary>
/// Runs a toss's effect in place of the potion's own OnUse when the toss needs one.
/// Each potion class overrides OnUse, so every override is patched with
/// the same prefix. The surrounding PotionModel.OnUseWrapper still runs as normal (the potion
/// leaves the belt, relic hooks fire, history is recorded), on every machine, inside the game's
/// UsePotionAction.
/// </summary>
[HarmonyPatch]
internal static class OnUseIntercept
{
    private static MethodInfo? _onUse;

    private static IEnumerable<MethodBase> TargetMethods() =>
        typeof(PotionModel).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(PotionModel)) && !t.IsAbstract)
            .Select(t => AccessTools.DeclaredMethod(t, "OnUse"))
            .Where(m => m is not null)
            .Cast<MethodBase>();

    internal static bool Resolve(out string? error)
    {
        _onUse = AccessTools.Method(typeof(PotionModel), "OnUse");
        error = _onUse is null ? "PotionModel.OnUse not found" : null;
        return _onUse is not null;
    }

    // Positional (__0, __1) rather than by name: this prefix goes on ~60 overrides, and binding by
    // parameter name would fail the whole patch if a single override named them differently.
    [HarmonyPrefix]
    private static bool Prefix(PotionModel __instance, PlayerChoiceContext __0, Creature? __1, ref Task __result)
    {
        var choiceContext = __0;
        var target = __1;
        TossRules.Kind kind;
        try { kind = TossRules.Classify(__instance, target); }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not classify {__instance.Id.Entry}; running it normally: {ex.Message}");
            return true;
        }

        switch (kind)
        {
            case TossRules.Kind.EnemyVersion:
            case TossRules.Kind.AllOnPlayerSide:
            case TossRules.Kind.PartnerDrinks:
            case TossRules.Kind.PartnerFallbackBlock:
            case TossRules.Kind.FairyToPartner:
                Main.Logger.Info($"Toss: {__instance.Id.Entry} at {target!.LogName} -> {kind}.");
                __result = Run(kind, __instance, choiceContext, target!);
                return false;
            default:
                return true;     // Normal, the literal tosses and all-enemies-at-an-enemy: the potion's own code
        }
    }

    private static async Task Run(TossRules.Kind kind, PotionModel potion, PlayerChoiceContext ctx, Creature target)
    {
        switch (kind)
        {
            case TossRules.Kind.EnemyVersion:
                await EnemyVersions.Apply(ctx, potion, target);
                break;

            case TossRules.Kind.AllOnPlayerSide:
                await AllOnPlayerSide(ctx, potion, target);
                break;

            case TossRules.Kind.PartnerFallbackBlock:
                await CreatureCmd.GainBlock(target, 10, ValueProp.Unpowered, null);
                break;

            case TossRules.Kind.FairyToPartner:
            {
                var fairy = ModelDb.GetById<PotionModel>(potion.Id).ToMutable();
                var result = await PotionCmd.TryToProcure(fairy, target.Player!);
                if (result is not null && !result.success)
                    Main.Logger.Warn($"Partner couldn't take the Fairy ({result.failureReason}); it is lost.");
                break;
            }

            case TossRules.Kind.PartnerDrinks:
            {
                // A copy owned by the partner, never put in a belt. The potion's own code decides
                // whose hand and whose choice screen from its owner, so the partner gets both, and
                // the choice syncs like any other (GameActionPlayerChoiceContext resumes the action
                // once the thrower's machine receives the partner's pick).
                var copy = ModelDb.GetById<PotionModel>(potion.Id).ToMutable();
                copy.Owner = target.Player!;
                var task = (Task?)_onUse!.Invoke(copy, new object?[] { ctx, target });
                if (task is not null) await task;
                break;
            }
        }
    }

    /// <summary>
    /// An all-enemies potion thrown at a player hits every creature on
    /// the players' side. Mirrors each potion's own OnUse (decompile 0.107.1) with that side.
    /// </summary>
    private static async Task AllOnPlayerSide(PlayerChoiceContext ctx, PotionModel potion, Creature target)
    {
        var side = target.CombatState?.GetCreaturesOnSide(target.Side).Where(c => c.IsHittable).ToList()
                   ?? new List<Creature> { target };
        var source = potion.Owner.Creature;

        switch (potion.Id.Entry)
        {
            case "EXPLOSIVE_AMPOULE":
                await CreatureCmd.Damage(ctx, side, potion.DynamicVars.Damage.BaseValue,
                                         potion.DynamicVars.Damage.Props, source);
                break;
            case "POTION_OF_BINDING":
                await PowerCmd.Apply<WeakPower>(ctx, side, potion.DynamicVars["WeakPower"].IntValue, source, null);
                await PowerCmd.Apply<VulnerablePower>(ctx, side, potion.DynamicVars["VulnerablePower"].IntValue, source, null);
                break;
            case "SHACKLING_POTION":
                await PowerCmd.Apply<ShacklingPotionPower>(ctx, side, potion.DynamicVars.Strength.IntValue, source, null);
                break;
            default:
                Main.Logger.Warn($"No all-players version for {potion.Id.Entry}; nothing happens.");
                break;
        }
    }
}
