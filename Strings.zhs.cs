namespace Sts2Loc;

/// <summary>Simplified Chinese (zhs) text for Sts2PotionToss. Keys are the exact English passed to L.T / L.F.</summary>
internal static partial class L
{
    private static readonly Dictionary<string, string> Zhs = new()
    {
        // The potion menu's Use button, and the confirm buttons
        ["Toss"] = "投掷",
        ["TOSS"] = "投掷",
        ["TOSS ANYWAY"] = "仍然投掷",
        ["CANCEL"] = "取消",

        // Drinking or selling outside combat
        ["What do you want to do with {0}?"] = "要如何处理{0}？",
        ["DRINK"] = "饮用",
        ["SELL FOR {0} GOLD"] = "以{0}金币出售",
        ["Sell {0} for {1} gold?"] = "以{1}金币出售{0}？",
        ["The shopkeeper buys it and the gold is yours. The potion is gone."] = "商人会买下它，金币归你，药水则会消失。",
        ["SELL"] = "出售",

        // "Are you sure?" before a wrong-side toss
        ["Toss {0} at {1}?"] = "向{1}投掷{0}？",
        ["yourself"] = "你自己",
        ["your partner"] = "你的盟友",
        ["It has no Block right now, so this would do nothing and use up the potion."] =
            "它现在没有格挡，这样做不会有任何效果，还会白白用掉这瓶药水。",
        ["This helps {0}: it gets the full effect of the potion, just as you would."] =
            "这会帮助{0}：它会像你一样获得这瓶药水的全部效果。",
        ["This helps {0}. {1}"] = "这会帮助{0}。{1}",
        ["This hurts your side: it hits every player, the same way it would hit every enemy."] =
            "这会伤害你方：它会像作用于所有敌人那样作用于所有玩家。",
        ["This hurts you: you get the full effect of the potion."] = "这会伤害你：你会承受这瓶药水的全部效果。",
        ["This hurts {0}: they get the full effect of the potion."] = "这会伤害{0}：对方会承受这瓶药水的全部效果。",
        [" This one can kill outright."] = "这瓶药水可能直接致死。",

        // What a player-only potion does to an enemy
        ["It will gain {0} Strength."] = "它将获得{0}点力量。",
        ["It will gain {0} Block."] = "它将获得{0}点格挡。",
        ["It will heal {0} HP."] = "它将回复{0}点生命。",
        ["It will heal {0}% of its Max HP."] = "它将回复最大生命值的{0}%。",
        ["It will lose all its Block."] = "它将失去所有格挡。",
        ["It will gain {0} to {1} Strength (random)."] = "它将随机获得{0}到{1}点力量。",
        ["It will gain or lose {0} to {1} Strength (random)."] = "它将随机获得或失去{0}到{1}点力量。",
        ["It will gain {0} Strength and {1} Block."] = "它将获得{0}点力量和{1}点格挡。",

        // SSMM: settings and Control Panel
        ["Ask before a risky toss"] =
            "有风险的投掷前先确认",
        ["Checks with you before a toss that helps an enemy, hurts a player or does nothing."] =
            "投掷会帮助敌人、伤害玩家或毫无效果时，先向你确认。",
        ["Ask before selling"] =
            "出售前先确认",
        ["Shows the price before the shopkeeper takes the potion."] =
            "商人收走药水前先显示价格。",
    };
}
