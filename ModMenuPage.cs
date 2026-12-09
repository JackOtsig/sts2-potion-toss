using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ModMenu;
using Sts2Loc;

namespace Sts2PotionToss;

/// <summary>
/// Potion Toss in SSMM. The questions are each player's own. Everything else changes the game, so
/// the rest of the mod reads it from <see cref="HostRules"/> and never from here.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    [Category("Questions")]
    [DisplayName("Ask before a risky toss")]
    [Description("Checks with you before a toss that helps an enemy, hurts a player or does nothing.")]
    public static bool AskBeforeRiskyToss { get; set; } = true;

    [Category("Questions")]
    [DisplayName("Ask before selling")]
    [Description("Shows the price before the shopkeeper takes the potion.")]
    public static bool AskBeforeSelling { get; set; } = true;

    [Category("Tossing at players")]
    [DisplayName("Pass on Fairy in a Bottle")]
    [Description("Toss it at another player with a free potion slot, and it moves to their belt.")]
    [Setting(HostDecides = true, Applies = Applies.NextRun)]
    public static bool PassFairy { get; set; } = true;

    [Category("Tossing at players")]
    [DisplayName("Harmful potions can hit players")]
    [Description("Lets you aim Fire, Weak, Poison and other enemy potions at yourself or another player.")]
    [Setting(HostDecides = true, Applies = Applies.NextRun)]
    public static bool HarmPlayers { get; set; } = true;

    [Category("Tossing at enemies")]
    [DisplayName("Player potions can hit enemies")]
    [Description("Lets you aim Strength, Block, Energy and other player potions at an enemy.")]
    [Setting(HostDecides = true, Applies = Applies.NextRun)]
    public static bool PlayerPotionsAtEnemies { get; set; } = true;

    [Category("Tossing at enemies")]
    [DisplayName("Enemy version amount (%)")]
    [Description("Potions like Energy Potion have a simple enemy version, such as 2 Strength. This changes how much they get.")]
    [Range(50, 300), Setting(Step = 50, HostDecides = true, Applies = Applies.NextRun)]
    public static int EnemyVersionPercent { get; set; } = 100;

    [Category("Selling")]
    [DisplayName("Sell potions to the shopkeeper")]
    [Description("Foul Potion can always be thrown at the shopkeeper.")]
    [Setting(HostDecides = true, Applies = Applies.NextRun)]
    public static bool SellPotions { get; set; } = true;

    [Category("Selling")]
    [DisplayName("Selling price (% of the shop's price)")]
    [Description("A few potions sell for a little more or less than this.")]
    [Range(10, 75), Setting(Step = 5, HostDecides = true, Applies = Applies.NextRun)]
    public static int SellPercent { get; set; } = 50;

    internal static string Translate(string english) => L.T(english);
}
