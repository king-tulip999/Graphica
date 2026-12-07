using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;

namespace Core.Views.Pages;

internal static class PaintPickDialog
{
    public static readonly string[] Keys = { HudStyle.FillKey, HudStyle.FromKey, HudStyle.ToKey, HudStyle.BorderKey, HudStyle.BorderColorKey, HudStyle.PaintKey };

    public static async Task<(string Label, List<System.Drawing.Color> Colors)?> Ask(IModalHost modal, AppServices app)
    {
        var list = new StackPanel();
        list.Children.Add(Ui.Text("Looking for your paints…", "Caption"));
        var scroll = new ScrollViewer { Content = list, MaxHeight = 340, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => modal.CloseModal(false);
        string? chosen = null, label = null;
        var task = modal.ShowModal(Ui.Dialog(modal, "Colors from your paint", "Your car's paint files in iRacing, and the ones Graphica saved.", scroll, new StackPanel { Children = { cancel } }, width: 460));
        List<PaintColors.Choice> found;
        try { found = await Task.Run(PaintColors.Find); }
        catch (Exception ex)
        {
            App.LogError(ex);
            found = new();
        }
        list.Children.Clear();
        if (found.Count == 0) list.Children.Add(Ui.EmptyState("I.Palette", "No paints found", "Paint files are car_<your id>.tga in Documents\\iRacing\\paint. Drive once so your id is known."));
        foreach (var paint in found)
        {
            string tag = paint.Current ? "Your last car" : paint.FromGraphica ? "Graphica" : "";
            var name = TextFit.TipWhenTrimmed(new TextBlock { Text = paint.Label, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var line = new DockPanel();
            if (tag.Length > 0)
            {
                var small = Ui.Text(tag, "Caption");
                small.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(small, Dock.Right);
                line.Children.Add(small);
            }
            line.Children.Add(name);
            var b = new Button { Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, Ui.InlineGap), ToolTip = paint.Path };
            var pick = paint;
            b.Click += (_, _) =>
            {
                chosen = pick.Path;
                label = pick.Label;
                modal.CloseModal(true);
            };
            list.Children.Add(b);
        }
        if (!await task || chosen is null) return null;
        List<System.Drawing.Color> colors;
        try { colors = await Task.Run(() => PaintColors.Of(chosen)); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            app.Notify("Couldn't read the paint", ex.Message, NoticeKind.Warning);
            return null;
        }
        if (colors.Count == 0)
        {
            app.Notify("Couldn't read the paint", "The file isn't a paint picture this can read.", NoticeKind.Warning);
            return null;
        }
        return (label ?? "", colors);
    }

    public static List<KeyValuePair<string, string>> Saved(HudWidgetConfig w) => w.Options.Where(o => Keys.Contains(o.Key, StringComparer.OrdinalIgnoreCase)).ToList();

    public static void Restore(HudWidgetConfig w, List<KeyValuePair<string, string>> saved)
    {
        foreach (var key in Keys) w.Options.Remove(key);
        foreach (var (key, value) in saved) w.Options[key] = value;
    }

    public static void Apply(HudWidgetConfig w, List<System.Drawing.Color> colors, string label)
    {
        var (from, to) = HudStyle.PaintGradient(colors[0], colors.Count > 1 ? colors[1] : colors[0]);
        w.Options[HudStyle.FillKey] = HudStyle.Gradient;
        w.Options[HudStyle.FromKey] = PaintColors.Hex(from);
        w.Options[HudStyle.ToKey] = PaintColors.Hex(to);
        w.Options[HudStyle.BorderColorKey] = PaintColors.Hex(colors.Count > 2 ? colors[2] : colors[0]);
        if (HudStyle.Of(w).Border is HudBorder.Default or HudBorder.None) w.Options[HudStyle.BorderKey] = HudStyle.Key(HudBorder.Stripe);
        if (label.Length > 0) w.Options[HudStyle.PaintKey] = label;
    }
}
