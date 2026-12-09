using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Potions;
using Sts2Loc;

namespace Sts2PotionToss.Patches;

/// <summary>
/// The potion menu's Use button becomes Toss (0.3.0).
///
/// HISTORY. 0.1.0 to 0.2.1 added Toss as a THIRD button next to Use and Discard, which
/// was too many. Now there are two: Toss, working on any enemy, ally or yourself, and Discard,
/// unchanged. Use itself is
/// relabelled "Toss" and its click goes into TossFlow instead of NPotionHolder.UsePotion.
/// Drinking a potion yourself is now Toss, then click yourself.
///
/// HOW. NPotionPopup.OnUseButtonPressed is the only way the game uses a potion from the belt
/// (decompile 0.107.1: its sole caller is %UseButton's Released signal), so one prefix on it
/// covers every use. The label is set after _Ready (which sets POTION_POPUP.drink/throw), and the
/// button is also enabled in the two cases vanilla never enables Use: selling in a shop, and
/// passing on Fairy in a Bottle (automatic, so vanilla's Use is always off).
///
/// Foul Potion keeps its vanilla button and behaviour (spec).
/// </summary>
[HarmonyPatch(typeof(NPotionPopup), "_Ready")]
internal static class TossButton
{
    private static AccessTools.FieldRef<NPotionPopup, NPotionPopupButton>? _use;
    private static AccessTools.FieldRef<NPotionPopup, NPotionHolder>? _holder;

    internal static bool Resolve(out string? error)
    {
        try
        {
            _use = AccessTools.FieldRefAccess<NPotionPopup, NPotionPopupButton>("_useButton");
            _holder = AccessTools.FieldRefAccess<NPotionPopup, NPotionHolder>("_holder");
        }
        catch (Exception ex) { error = $"NPotionPopup fields not found ({ex.Message})"; return false; }
        foreach (var name in new[] { "RefreshButtons", "OnUseButtonPressed" })
        {
            if (AccessTools.Method(typeof(NPotionPopup), name) is null)
            {
                error = $"NPotionPopup.{name} not found";
                return false;
            }
        }
        error = null;
        return true;
    }

    private static bool Applies(NPotionPopup popup, out NPotionHolder? holder)
    {
        holder = _holder?.Invoke(popup);
        var potion = holder?.Potion?.Model;
        return potion is not null && TossRules.OffersToss(potion);
    }

    /// <summary>Relabel Use as Toss once the popup has set its own label.</summary>
    [HarmonyPostfix]
    private static void Relabel(NPotionPopup __instance)
    {
        try
        {
            if (!Applies(__instance, out _)) return;
            if (_use!(__instance)?.GetNodeOrNull<MegaLabel>("Label") is { } label)
            {
                string toss = L.T("Toss");
                try { label.SetTextAutoSize(toss); } catch { label.Text = toss; }
            }
            Sync(__instance);
        }
        catch (Exception ex)
        {
            // Must never break the stock potion menu.
            Main.Logger.Error($"Could not turn Use into Toss (potion menu unaffected): {ex}");
        }
    }

    /// <summary>Use's click now starts a toss.</summary>
    [HarmonyPatch(typeof(NPotionPopup), "OnUseButtonPressed")]
    private static class UsePressed
    {
        [HarmonyPrefix]
        private static bool Prefix(NPotionPopup __instance)
        {
            try
            {
                if (!Applies(__instance, out var holder)) return true;     // Foul Potion: vanilla
                __instance.Remove();
                TaskHelper.RunSafely(TossFlow.Run(holder!));
                return false;
            }
            catch (Exception ex)
            {
                Main.Logger.Error($"Toss failed to start, using the game's Use instead: {ex}");
                return true;
            }
        }
    }

    /// <summary>Re-apply the extra cases whenever the popup re-checks its buttons.</summary>
    [HarmonyPatch(typeof(NPotionPopup), "RefreshButtons")]
    private static class RefreshPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NPotionPopup __instance) => Sync(__instance);
    }

    /// <summary>
    /// Vanilla decides when Use is enabled. Toss is also enabled when the potion can be sold here
    /// (a shop, out of combat) or is Fairy in a Bottle and its owner can still give it away.
    /// </summary>
    private static void Sync(NPotionPopup popup)
    {
        try
        {
            if (!Applies(popup, out var holder)) return;
            var use = _use?.Invoke(popup);
            var potion = holder?.Potion?.Model;
            if (use is null || potion is null || use.IsEnabled || potion.IsQueued) return;

            bool extra = Selling.CanSellHere(potion) ||
                         (potion is FairyInABottle && HostRules.Current is { PassFairy: true } or { PlayerPotionsAtEnemies: true } &&
                          potion.Owner is { CanUseOrRemovePotions: true } owner && !owner.Creature.IsDead);
            if (extra) use.Enable();
        }
        catch (Exception ex) { Main.Logger.Warn($"Could not update the Toss button: {ex.Message}"); }
    }
}
