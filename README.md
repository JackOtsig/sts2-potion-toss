# Potion Toss

A mod for Slay the Spire 2. [Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3821982161).

The potion menu keeps two buttons: **Toss** and Discard. Toss replaces Use and lets you aim the potion at anyone: yourself, your partner, any enemy, or the shopkeeper. To drink a potion yourself, toss it at yourself.

## What a toss does

- **At yourself, or the potion's usual target**, it does what Use did.
- **At your partner**, a potion you'd normally drink yourself works as if they drank it. Card potions put the cards in their hand, and they make the choice.
- **At an enemy**, a buff works on the enemy (Strength, Block, Regen and so on). Potions that only make sense for a player, like Energy or Attack Potion, have a simple enemy version instead, usually a bit of Strength or Block. Ashwater and Glowwater strip the enemy's Block, so those are worth throwing.
- **At a player**, an enemy potion does exactly what it says to them. Fire Potion hits, Weak weakens.
- **All-enemies potions** (Explosive Ampoule, Shackling, Binding) hit everyone on the side of whoever you throw them at.
- **At the shopkeeper**, you sell it. Prices are half what the shop charges, with a few exceptions, and you see the price before you confirm.

Anything that helps an enemy or hurts a player asks "are you sure?" first. Potion of Doom adds a warning that it can kill outright.

## Good to know

- Fairy in a Bottle can be passed to your partner if they have a free slot.
- Foul Potion is left exactly as it is.
- You can toss wherever you could use the potion. Selling works in any shop.
- Playing solo outside a fight, there's nothing on screen to aim at yourself, so Toss just drinks it. In a shop you choose between drinking and selling.
- Tossing at yourself, your partner, the usual enemies and the shopkeeper has had weeks of co-op play. Tosses that help an enemy or hurt a player have barely been used, so that's where a bug is most likely. If you find one, please leave a comment.
- The mod's own text is in English or Simplified Chinese, following the game's language setting (Traditional Chinese too).

## Settings

You can change these with [SSMM (Slay the Spire Mod Menu)](https://steamcommunity.com/sharedfiles/filedetails/?id=3852639375). Without it, the mod works as described above.

- Whether harmful potions can hit players.
- Whether player potions can hit enemies, and how strong the enemy versions are (50% to 300%).
- Whether Fairy in a Bottle can be passed on.
- Whether you can sell potions, and for how much (10% to 75% of the shop's price).
- Whether you're asked before a risky toss or a sale. Everyone chooses this for themselves.

In co-op, the host's settings are used for the rest. Changes count from the next time a run is started or continued.

It's meant to stay cooperative. You can toss anything at anyone, but there's never a reason to do it against your partner.

**Co-op:** this mod changes gameplay, so everyone in the lobby needs the same version of it or the game won't let them join.

![](docs/image.png)

![](docs/01-ssmm-toss-ask.png)

![](docs/02-ssmm-toss-ask-warning.png)

## Building

You need the .NET 9 SDK. Run `dotnet build -c Release`. It uses your installed copy of the game if it finds one, and public reference assemblies if it doesn't. The mod is `bin/Release/net9.0/Sts2PotionToss.dll` plus `Sts2PotionToss.json`.

Built for game version 0.111.1. Some code comments mention `docs/`, `research/` and `tools/` files from my own workspace. They aren't in this repo and you don't need them to build.

## License

The code in this repo is under the [MIT license](LICENSE). This is an unofficial fan mod. Slay the Spire 2 belongs to Mega Crit, and none of the game's files are included.

## 简体中文

药水菜单保留两个按钮：“投掷”和“丢弃”。投掷取代了使用，可以把药水扔向任何人：自己、队友、任意敌人，或者商人。想自己喝，就扔向自己。

- **扔向队友：**效果如同队友自己喝下。
- **扔向敌人：**增益效果作用于敌人（力量、格挡、再生等）。只对玩家有意义的药水（如能量药水、攻击药水）会改为简单的敌方版本。灰水和发光水会清除敌人的格挡。
- **扔向玩家：**针对敌人的药水会照常对玩家生效。
- **作用于所有敌人的药水**会作用于目标所在一方的所有人。
- **扔向商人：**出售药水，价格大约是商店售价的一半，确认前会显示价格。

任何帮助敌人或伤害玩家的投掷都会先让你确认。这类投掷用得较少，遇到问题请留言。

安装 [SSMM（Slay the Spire Mod Menu）](https://steamcommunity.com/sharedfiles/filedetails/?id=3852639375)后可以调整设置：有害药水能否投向玩家、玩家药水能否投向敌人及敌方版本的数值、能否转交瓶中精灵、能否出售药水及出售价格，以及投掷或出售前是否确认。多人游戏中，除确认提示外均以房主的设置为准，更改会在下次开始或继续游戏时生效。不安装 SSMM 也可以正常使用本模组。

多人游戏中，所有玩家都需要安装相同版本的本模组，否则无法加入。

本模组的界面文字支持简体中文和繁體中文，跟随游戏的语言设置。
