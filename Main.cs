using System.Reflection;
using HarmonyLib;
using StsLogger = MegaCrit.Sts2.Core.Logging.Logger;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace Sts2PotionToss;

/// <summary>
/// Potion Toss: toss any potion at anyone.
///
/// 0.2.0: Toss button and any-target arrow, self-only potions drunk by a
/// partner (their choice), the "as written" wrong-side tosses with an "are you sure?", all-enemies
/// potions hitting the whole side of whoever they're thrown at, enemy versions, and selling to the
/// shopkeeper. A toss is the game's own UsePotionAction (effects swapped in by OnUseIntercept on
/// every machine); a sale is the mod's own synced GameAction. affects_gameplay is true, so the
/// join gate makes everyone run the same version.
///
/// 0.3.0: the potion menu's Use button IS Toss (no third button).
/// 0.5.0: settings for what can be tossed and sold, and for how much. The host's apply (HostRules).
/// </summary>
[ModInitializer(nameof(Initialize))]
public static class Main
{
    public const string ModId = "Sts2PotionToss";
    public const string Version = "0.5.0";
    public const string VerifiedAgainstGameVersion = "0.111.1";

    public static StsLogger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        try
        {
            foreach (var (ok, error) in new[]
                     {
                         Check(TossFlow.Resolve),
                         Check(Patches.TossButton.Resolve),
                         Check(OnUseIntercept.Resolve),
                         Check(HostRules.Resolve),
                     })
            {
                if (ok) continue;
                Logger.Error($"{ModId} {Version} disabled: {error}. " +
                             $"Verified against game {VerifiedAgainstGameVersion}.");
                return;
            }

            new Harmony(ModId).PatchAll(Assembly.GetExecutingAssembly());
            Logger.Info($"{ModId} {Version} initialised. Use is now Toss in the potion menu.");
        }
        catch (Exception ex)
        {
            Logger.Error($"{ModId} failed to initialise: {ex}");
        }
    }

    private delegate bool Resolver(out string? error);

    private static (bool ok, string? error) Check(Resolver resolver)
    {
        bool ok = resolver(out string? error);
        return (ok, error);
    }
}
