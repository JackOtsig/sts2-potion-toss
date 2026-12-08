using System.ComponentModel;
using Sts2Loc;

namespace Sts2PotionToss;

/// <summary>
/// Potion Toss in SSMM. Both settings only change what this player is asked.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    [DisplayName("Ask before a risky toss")]
    [Description("Checks with you before a toss that helps an enemy, hurts a player or does nothing.")]
    public static bool AskBeforeRiskyToss { get; set; } = true;

    [DisplayName("Ask before selling")]
    [Description("Shows the price before the shopkeeper takes the potion.")]
    public static bool AskBeforeSelling { get; set; } = true;

    internal static string Translate(string english) => L.T(english);
}
