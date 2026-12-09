using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace Sts2PotionToss;

/// <summary>
/// The settings that change what happens in the game, fixed when a run is started or continued.
///
/// CO-OP: every machine works out each toss and sale by itself, so all of them need the same
/// values. The host's are used. They're added to the end of the three messages a player can enter
/// a run with: a new run, a continued run, and a rejoin. That way they arrive before anything can
/// be tossed, and no new message type is needed.
///
/// Room Filter and Co-op Rejoin add their own block to two of these messages. Low priority on both
/// ends puts this block last whatever order the mods loaded in, so each mod reads its own.
/// </summary>
internal sealed record HostRules(
    bool PassFairy, bool HarmPlayers,
    bool PlayerPotionsAtEnemies, int EnemyVersionPercent,
    bool SellPotions, int SellPercent)
{
    /// <summary>"PTR1": marks the block.</summary>
    private const int Magic = 0x31525450;

    private static readonly HostRules Defaults = new(true, true, true, 100, true, 50);

    internal static HostRules Current { get; private set; } = Defaults;

    internal static bool Resolve(out string? error)
    {
        error = AccessTools.Method(typeof(StartRunLobby), "BeginRunForAllPlayers") is null
            ? "StartRunLobby.BeginRunForAllPlayers not found" : null;
        return error is null;
    }

    private static void UseOwn()
    {
        Current = new HostRules(
            ModMenuPage.PassFairy, ModMenuPage.HarmPlayers,
            ModMenuPage.PlayerPotionsAtEnemies, ModMenuPage.EnemyVersionPercent,
            ModMenuPage.SellPotions, ModMenuPage.SellPercent);
        Main.Logger.Info($"Using this player's settings: {Current}");
    }

    private void Write(PacketWriter writer)
    {
        writer.WriteInt(Magic);
        writer.WriteBool(PassFairy);
        writer.WriteBool(HarmPlayers);
        writer.WriteBool(PlayerPotionsAtEnemies);
        writer.WriteInt(EnemyVersionPercent);
        writer.WriteBool(SellPotions);
        writer.WriteInt(SellPercent);
    }

    private static void Read(PacketReader reader)
    {
        Current = Defaults;
        try
        {
            if (reader.ReadInt() != Magic)
            {
                Main.Logger.Warn("The host sent no Potion Toss settings. Using the defaults.");
                return;
            }
            Current = new HostRules(
                reader.ReadBool(), reader.ReadBool(),
                reader.ReadBool(), reader.ReadInt(),
                reader.ReadBool(), reader.ReadInt());
            Main.Logger.Info($"Using the host's settings: {Current}");
        }
        catch (Exception ex)
        {
            Main.Logger.Warn($"Could not read the host's Potion Toss settings. Using the defaults: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------ solo, and hosting

    [HarmonyPatch]
    private static class SoloRun
    {
        private static IEnumerable<MethodBase> TargetMethods() =>
        [
            AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer)),
            AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer)),
        ];

        [HarmonyPrefix]
        private static void Prefix() => UseOwn();
    }

    /// <summary>Only the host gets here, right before it sends LobbyBeginRunMessage.</summary>
    [HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
    private static class HostNewRun
    {
        [HarmonyPrefix]
        private static void Prefix() => UseOwn();
    }

    /// <summary>A joining client builds this lobby too, after it has read the host's settings.</summary>
    [HarmonyPatch(typeof(LoadRunLobby), MethodType.Constructor,
        typeof(INetGameService), typeof(ILoadRunLobbyListener), typeof(SerializableRun))]
    private static class HostContinuedRun
    {
        [HarmonyPrefix]
        private static void Prefix(INetGameService netService)
        {
            if (netService.Type == NetGameType.Host) UseOwn();
        }
    }

    // ------------------------------------------------------------------ the three messages

    private static IEnumerable<MethodBase> Carriers(string method) =>
        new[] { typeof(LobbyBeginRunMessage), typeof(ClientLoadJoinResponseMessage), typeof(ClientRejoinResponseMessage) }
            .Select(type => (MethodBase)AccessTools.Method(type, method));

    [HarmonyPatch]
    private static class Send
    {
        private static IEnumerable<MethodBase> TargetMethods() => Carriers("Serialize");

        [HarmonyPostfix, HarmonyPriority(Priority.Low)]
        private static void Postfix(PacketWriter writer) => Current.Write(writer);
    }

    [HarmonyPatch]
    private static class Receive
    {
        private static IEnumerable<MethodBase> TargetMethods() => Carriers("Deserialize");

        [HarmonyPostfix, HarmonyPriority(Priority.Low)]
        private static void Postfix(PacketReader reader) => Read(reader);
    }
}
