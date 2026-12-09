using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes;
using Sts2Loc;

namespace Sts2PotionToss.Ui;

/// <summary>
/// The "are you sure?" before a toss that helps an enemy or hurts a player (spec: literal, with a
/// confirm). A plain composed Control on its own CanvasLayer, the same approach as the Rejoin
/// panels: a mod can't add to the game's modal stack (NModalContainer hard-casts to
/// IScreenContext). Text sizes are fixed because the game's labels shrink to fit their box.
/// </summary>
internal static class Confirm
{
    private const string LayerName = "Sts2PotionTossConfirm";

    internal static Task<bool> Ask(string heading, string body, string? confirmLabel = null)
    {
        var done = new TaskCompletionSource<bool>();
        var host = (Node?)NRun.Instance ?? NGame.Instance;
        if (host is null) { done.SetResult(false); return done.Task; }

        if (host.GetNodeOrNull(LayerName) is { } old) { old.GetParent()?.RemoveChild(old); old.QueueFree(); }

        var layer = new CanvasLayer { Layer = 85, Name = LayerName };
        var root = new Control { AnchorRight = 1f, AnchorBottom = 1f, MouseFilter = Control.MouseFilterEnum.Stop };
        layer.AddChild(root);
        root.AddChild(new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.7f),
            AnchorRight = 1f, AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });

        var frame = new Control
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -460f, OffsetRight = 460f, OffsetTop = -190f, OffsetBottom = 190f,
        };
        root.AddChild(frame);
        frame.AddChild(Chrome.Panel());

        var column = new VBoxContainer
        {
            AnchorRight = 1f, AnchorBottom = 1f,
            OffsetLeft = 32f, OffsetTop = 26f, OffsetRight = -32f, OffsetBottom = -26f,
        };
        frame.AddChild(column);

        var title = Chrome.Heading(heading);
        FixSize(title, 40);
        column.AddChild(title);
        var text = Chrome.Body(body);
        FixSize(text, 28);
        column.AddChild(text);

        var buttons = new HBoxContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd | Control.SizeFlags.Expand,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        };
        buttons.AddThemeConstantOverride("separation", 40);
        column.AddChild(buttons);

        void Finish(bool yes)
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.GetParent()?.RemoveChild(layer);
                layer.QueueFree();
            }
            done.TrySetResult(yes);
        }

        buttons.AddChild(Chrome.Button(L.T("CANCEL"), () => Finish(false)));
        buttons.AddChild(Chrome.Button(confirmLabel ?? L.T("TOSS"), () => Finish(true), primary: true));

        host.AddChild(layer);
        return done.Task;
    }

    /// <summary>
    /// A choice between named options (e.g. "Drink" / "Sell for 25 gold"), plus Cancel.
    /// Returns the option's index, or -1 for Cancel. Built on Ask's layout.
    /// </summary>
    internal static async Task<int> Choose(string heading, string body, params string[] options)
    {
        int picked = -1;
        var done = new TaskCompletionSource<int>();
        var host = (Node?)NRun.Instance ?? NGame.Instance;
        if (host is null) return -1;
        if (host.GetNodeOrNull(LayerName) is { } old) { old.GetParent()?.RemoveChild(old); old.QueueFree(); }

        var layer = new CanvasLayer { Layer = 85, Name = LayerName };
        var root = new Control { AnchorRight = 1f, AnchorBottom = 1f, MouseFilter = Control.MouseFilterEnum.Stop };
        layer.AddChild(root);
        root.AddChild(new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.7f),
            AnchorRight = 1f, AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var frame = new Control
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -460f, OffsetRight = 460f, OffsetTop = -160f, OffsetBottom = 160f,
        };
        root.AddChild(frame);
        frame.AddChild(Chrome.Panel());
        var column = new VBoxContainer
        {
            AnchorRight = 1f, AnchorBottom = 1f,
            OffsetLeft = 32f, OffsetTop = 26f, OffsetRight = -32f, OffsetBottom = -26f,
        };
        frame.AddChild(column);
        var title = Chrome.Heading(heading);
        FixSize(title, 38);
        column.AddChild(title);
        if (!string.IsNullOrEmpty(body))
        {
            var text = Chrome.Body(body);
            FixSize(text, 28);
            column.AddChild(text);
        }
        var buttons = new HBoxContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd | Control.SizeFlags.Expand,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        };
        buttons.AddThemeConstantOverride("separation", 32);
        column.AddChild(buttons);

        void Finish(int index)
        {
            if (GodotObject.IsInstanceValid(layer)) { layer.GetParent()?.RemoveChild(layer); layer.QueueFree(); }
            done.TrySetResult(index);
        }

        buttons.AddChild(Chrome.Button(L.T("CANCEL"), () => Finish(-1)));
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            buttons.AddChild(Chrome.Button(options[i], () => Finish(index), primary: i == 0));
        }
        host.AddChild(layer);
        picked = await done.Task;
        return picked;
    }

    private static void FixSize(Control label, int size)
    {
        switch (label)
        {
            case MegaRichTextLabel rich:
                rich.AutoSizeEnabled = false;
                rich.MinFontSize = size;
                rich.MaxFontSize = size;
                foreach (var name in new[] { "normal_font_size", "bold_font_size", "italics_font_size",
                                             "bold_italics_font_size", "mono_font_size" })
                    rich.AddThemeFontSizeOverride(name, size);
                break;
            case MegaLabel mega:
                mega.AutoSizeEnabled = false;
                mega.MinFontSize = size;
                mega.MaxFontSize = size;
                mega.AddThemeFontSizeOverride("font_size", size);
                break;
            case Label plain:
                if (plain.LabelSettings is { } settings) settings.FontSize = size;
                break;
        }
    }
}
