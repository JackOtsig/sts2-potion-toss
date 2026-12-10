using Godot;
using MegaCrit.Sts2.Core.Nodes;
using Sts2Loc;
using Sts2Ui;

namespace Sts2PotionToss.Ui;

/// <summary>
/// The "are you sure?" before a toss that helps an enemy or hurts a player, and the drink-or-sell choice. Built on the
/// shared dialog (src/Shared/Ui.cs) on its own CanvasLayer: a mod can't add to the game's modal stack
/// (NModalContainer hard-casts to IScreenContext).
/// </summary>
internal static class Confirm
{
    private static global::Sts2Ui.Ui.Dialog? _open;

    /// <summary>Cancel or one action. True if the player confirmed.</summary>
    internal static async Task<bool> Ask(string heading, string body, string? confirmLabel = null) =>
        await Choose(heading, body, confirmLabel ?? L.T("Toss")) == 0;

    /// <summary>A choice between named options (e.g. "Drink" / "Sell for 25 gold") plus Cancel. The option's index, or -1.</summary>
    internal static Task<int> Choose(string heading, string body, params string[] options)
    {
        var done = new TaskCompletionSource<int>();
        var host = (Node?)NRun.Instance ?? NGame.Instance;
        if (host is null) { done.SetResult(-1); return done.Task; }

        _open?.Close();
        var dialog = _open = new global::Sts2Ui.Ui.Dialog(host, heading, body, width: 760);
        void Finish(int index) { dialog.Close(); done.TrySetResult(index); }
        dialog.Add(L.T("Cancel"), () => Finish(-1), Kind.Cancel);
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            dialog.Add(options[i], () => Finish(index), i == options.Length - 1 ? Kind.Primary : Kind.Normal);
        }
        return done.Task;
    }
}
