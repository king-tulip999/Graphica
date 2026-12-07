using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Core.Config;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;

namespace Core.Views.Pages;

internal sealed partial class WidgetCreatorWindow
{
    private const int HistoryShown = 25, TextLength = 120;
    private const double GalleryTile = 186, GalleryImageW = 166, GalleryImageH = 78;
    private bool _gridShown;

    private Button HistoryButton()
    {
        var b = Ui.LabeledButton("I.Clock", "History", () => { }, "GhostButton");
        b.ToolTip = "Every change you made here; pick one to go back to it";
        b.Margin = new Thickness(6, 0, 0, 0);
        b.Click += (_, _) => OpenHistory(b);
        return b;
    }

    private static ContextMenu MenuAt(FrameworkElement anchor, double width = 240)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MinWidth = width };
        Ui.DropBelow(menu);
        return menu;
    }

    private static MenuItem Item(ContextMenu menu, string header, Action pick, bool on = false, bool muted = false, string? tip = null)
    {
        var item = new MenuItem { Header = header, IsCheckable = on, IsChecked = on, ToolTip = tip };
        if (muted) item.SetResourceReference(ForegroundProperty, "TextMuted");
        item.Click += (_, _) => pick();
        menu.Items.Add(item);
        return item;
    }

    private void OpenHistory(FrameworkElement anchor)
    {
        var menu = MenuAt(anchor, 260);
        int shown = 0;
        for (int j = 0; j < _redoStack.Count && shown < HistoryShown; j++)
        {
            var before = j == _redoStack.Count - 1 ? _w : _redoStack[j + 1];
            string what = CreatorHistory.Describe(before, _redoStack[j]);
            if (what == "No change") continue;
            int steps = _redoStack.Count - j;
            Item(menu, what, () => Step(steps, false), muted: true, tip: "Undone; pick it to redo up to here");
            shown++;
        }
        if (_undoStack.Count == 0) Item(menu, "No changes yet", () => { }, on: true);
        shown = 0;
        bool first = true;
        for (int k = _undoStack.Count - 1; k >= 0 && shown < HistoryShown; k--)
        {
            var after = k == _undoStack.Count - 1 ? _w : _undoStack[k + 1];
            string what = CreatorHistory.Describe(_undoStack[k], after);
            if (what == "No change" && !first) continue;
            int steps = _undoStack.Count - 1 - k;
            Item(menu, what == "No change" ? "Now" : what, () => Step(steps, true), on: first);
            first = false;
            shown++;
        }
        if (_undoStack.Count > 0)
        {
            int all = _undoStack.Count;
            Item(menu, "When you opened it", () => Step(all, true), tip: "Undoes every change in the list");
        }
        menu.IsOpen = true;
    }

    private void Step(int steps, bool back)
    {
        for (int i = 0; i < steps; i++)
        {
            var from = back ? _undoStack : _redoStack;
            var to = back ? _redoStack : _undoStack;
            if (from.Count == 0) break;
            to.Add(_w.Copy());
            _w = from[^1];
            from.RemoveAt(from.Count - 1);
        }
        Restored();
    }

    private Button ShareButton()
    {
        var b = Ui.LabeledButton("I.Copy", "Share", () => { }, "GhostButton");
        b.ToolTip = "Share codes and widget files";
        b.Click += (_, _) =>
        {
            var menu = MenuAt(b, 230);
            Item(menu, "Copy a share code", Share, tip: "Copy a code for this widget that others can open");
            Item(menu, "Open a share code…", () => _ = OpenShared());
            menu.Items.Add(new Separator());
            Item(menu, "Export to a file…", ExportFile, tip: "Save this widget as a .vwidget file to send to others");
            Item(menu, "Import a file…", ImportFile, tip: "Open a .vwidget file; it replaces what's in the creator now");
            menu.IsOpen = true;
        };
        return b;
    }

    private bool HasPictures() => (_w.Parts ?? new()).Any(p => p.Kind == "el.image" && p.Options.Any(o => o.Key.StartsWith(CreatorFields.FileKey, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(o.Value)));

    private void ExportFile()
    {
        if (!External.Allowed("save dialog")) return;
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Export widget", Filter = CreatorWidgetFile.Filter, FileName = CreatorWidgetFile.FileName(_w), DefaultExt = CreatorWidgetFile.Extension, AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, CreatorWidgetFile.Write(_w));
            string note = HasPictures() ? "Pictures aren't inside the file; send them along." : Path.GetFileName(dialog.FileName);
            _app.Notify("Widget exported", note, NoticeKind.Success);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _app.Notify("Couldn't export the widget", ex.Message, NoticeKind.Error, important: true);
        }
    }

    private void ImportFile()
    {
        if (!External.Allowed("open dialog")) return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Import widget", Filter = CreatorWidgetFile.Filter + "|All files (*.*)|*.*", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        HudWidgetConfig? read = null;
        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length <= 4 * 1024 * 1024) read = CreatorWidgetFile.Read(File.ReadAllText(dialog.FileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _app.Notify("Couldn't import the widget", ex.Message, NoticeKind.Error, important: true);
            return;
        }
        if (read is null)
        {
            _app.Notify("That isn't a widget file", "Widget files come from Share, Export to a file in the widget creator.", NoticeKind.Warning);
            return;
        }
        UseShared(read);
        _app.Notify("Widget imported", "Undo brings back what was here before.", NoticeKind.Success);
    }

    private void UseShared(HudWidgetConfig shared)
    {
        Remember();
        _w.Name = shared.Name;
        _w.W = shared.W;
        _w.H = shared.H;
        _w.Background = shared.Background;
        _w.Opacity = shared.Opacity;
        _w.Font = shared.Font;
        _w.Fill = shared.Fill;
        _w.Pages = shared.Pages;
        _w.PaintColors = shared.PaintColors;
        _w.PaintName = shared.PaintName;
        _w.Parts = shared.Parts;
        _part = null;
        _name.Text = _w.Name ?? "";
        SetEditPage(0);
        Edited();
    }

    private FrameworkElement GridControls()
    {
        var sizes = CreatorGrid.Sizes.Select(s => new Choice(s.ToString(System.Globalization.CultureInfo.InvariantCulture), s == 0 ? "No snapping" : $"Snap to {s} px"));
        var snap = Ui.Combo(sizes, _grid.ToString(System.Globalization.CultureInfo.InvariantCulture), c =>
        {
            _grid = CreatorGrid.Known(int.Parse(c.Id!, System.Globalization.CultureInfo.InvariantCulture));
            S.CreatorGrid = _grid;
            _app.Save();
            SyncGridTick();
            Draw();
        }, 140);
        snap.ToolTip = "Parts snap to this grid while you drag them; hold Alt to place freely";
        snap.Margin = new Thickness(8, 0, 0, 0);
        _gridTick.Content = "Show grid";
        _gridTick.IsChecked = _gridShown;
        _gridTick.Margin = new Thickness(10, 0, 0, 0);
        _gridTick.VerticalAlignment = VerticalAlignment.Center;
        _gridTick.Click += (_, _) =>
        {
            _gridShown = _gridTick.IsChecked == true;
            S.CreatorGridShown = _gridShown;
            _app.Save();
            Draw();
        };
        SyncGridTick();
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { snap, _gridTick } };
    }

    private readonly CheckBox _gridTick = new();

    private void SyncGridTick()
    {
        _gridTick.IsEnabled = _grid > 0;
        _gridTick.ToolTip = _grid > 0 ? "Lines over the preview at the snap size" : "Pick a snap size first";
    }

    private void PickWithGroup(HudWidgetConfig part)
    {
        _picks.Clear();
        foreach (var id in CreatorGroups.Members(_w.Parts ?? new(), part))
            if (id != part.Id && _w.Parts!.First(p => p.Id == id) is var member && Here(member)) _picks.Add(id);
        _picks.Add(part.Id);
    }

    private void GroupPicked()
    {
        var picked = Selection();
        if (picked.Count < 2) return;
        Change(() => CreatorGroups.Join(picked));
    }

    private void UngroupPicked()
    {
        var picked = Selection();
        if (picked.All(p => p.Group is null)) return;
        Change(() => CreatorGroups.Leave(_w.Parts!, picked));
    }

    private void MirrorInPlace(List<HudWidgetConfig> parts)
    {
        var free = parts.Where(p => !p.Locked).ToList();
        if (free.Count == 0) return;
        double axis = (free.Min(p => p.X) + free.Max(p => p.X + p.W)) / 2;
        Change(() =>
        {
            foreach (var p in free)
            {
                if (free.Count == 1) CreatorMirror.FlipLook(p);
                else CreatorMirror.Flip(p, axis);
            }
        });
    }

    private void MirroredCopy(IReadOnlyCollection<HudWidgetConfig> source)
    {
        var parts = _w.Parts ??= new();
        if (parts.Count >= HudWidgetConfig.MaxParts)
        {
            _app.Notify("Widget is full", $"A widget holds up to {HudWidgetConfig.MaxParts} parts.", NoticeKind.Info);
            return;
        }
        Remember();
        var copies = new List<HudWidgetConfig>();
        foreach (var from in source.Take(HudWidgetConfig.MaxParts - parts.Count))
        {
            var copy = from.Copy();
            copy.Id = HudWidgetConfig.NewId(copy.Kind);
            copy.Locked = false;
            CreatorMirror.Flip(copy, 0.5);
            copies.Add(copy);
        }
        CreatorGroups.Renumber(copies);
        parts.AddRange(copies);
        _picks.Clear();
        _picks.AddRange(copies.Select(c => c.Id));
        Edited();
    }

    private FrameworkElement MirrorButtons(List<HudWidgetConfig> parts)
    {
        bool single = parts.Count == 1;
        var flip = Ui.LabeledButton("I.Mirror", "Mirror", () => MirrorInPlace(parts));
        flip.ToolTip = single ? "Flips its look left to right: alignment, fill direction, slant and gauge angles" : "Flips the picked parts left to right, looks included";
        flip.IsEnabled = parts.Any(p => !p.Locked);
        flip.Margin = new Thickness(0, 0, Ui.ButtonGap, Ui.ButtonGap);
        var copy = Ui.LabeledButton("I.Mirror", "Mirrored copy", () => MirroredCopy(parts));
        copy.ToolTip = "A flipped copy on the other side of the widget";
        copy.Margin = new Thickness(0, 0, Ui.ButtonGap, Ui.ButtonGap);
        return new WrapPanel { Margin = new Thickness(0, 4, 0, 0), Children = { flip, copy } };
    }

    private FrameworkElement GroupNote(HudWidgetConfig part)
    {
        var parts = _w.Parts ?? new();
        int n = CreatorGroups.Number(parts, part.Group);
        var note = Ui.Text($"In group {n}: clicks in the preview pick the whole group", "Caption");
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 0, 0, 4);
        var pick = Ui.LabeledButton("I.Group", "Pick the group", () =>
        {
            PickWithGroup(part);
            Inspect();
            DrawFrames();
        });
        pick.Margin = new Thickness(0, 0, Ui.ButtonGap, 0);
        var leave = Ui.LabeledButton("I.X", "Leave the group", () => Change(() =>
        {
            part.Group = null;
            CreatorGroups.Tidy(parts);
        }));
        var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 4) };
        panel.Children.Add(note);
        panel.Children.Add(new WrapPanel { Children = { pick, leave } });
        return panel;
    }

    private void InsertValueButton(TextBox words)
    {
        var insert = Ui.LabeledButton("I.Plus", "Insert a value", () => { });
        insert.ToolTip = "Adds a live value at the cursor; add :1 after its name for one decimal, like {fuel:1}";
        insert.HorizontalAlignment = HorizontalAlignment.Right;
        insert.Margin = new Thickness(0, 0, 0, 4);
        var choices = CreatorText.Words.Select(w => new HudChoice(w.Id, w.Label, null, "Words"))
            .Concat(HudElements.Sources.Where(s => !CreatorText.Words.Any(w => string.Equals(w.Id, s.Id, StringComparison.OrdinalIgnoreCase))).Select(s => new HudChoice(s.Id, s.Label, null, s.Group)))
            .ToList();
        insert.Click += (_, _) => GroupedPicker.Open(insert, choices, "", choice =>
        {
            string token = "{" + choice.Id + "}";
            if (words.Text.Length + token.Length > words.MaxLength)
            {
                _app.Notify("The text is full", $"Text holds up to {words.MaxLength} letters.", NoticeKind.Info);
                return;
            }
            Remember();
            int at = Math.Clamp(words.CaretIndex, 0, words.Text.Length);
            words.Text = words.Text.Insert(at, token);
            words.CaretIndex = at + token.Length;
            words.Focus();
        });
        _inspector.Children.Add(insert);
    }

    private async Task OpenGallery()
    {
        var wrap = new WrapPanel();
        CustomTemplates.Template? chosen = null;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var template in CustomTemplates.All)
        {
            var image = new Image { Width = GalleryImageW, Height = GalleryImageH, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
            if (Host is { } host)
            {
                try
                {
                    var made = template.Make();
                    made.Id = "gallery-" + template.Id;
                    float scale = (float)(Math.Min(GalleryImageW / made.W, GalleryImageH / made.H) * dpi);
                    host.RenderPreview(made, _race.Race, _tilePainter, scale, ref _tileBitmap);
                    image.Source = Frozen(_tileBitmap!, dpi);
                }
                catch (Exception ex) { App.LogError(ex); }
            }
            var name = TextFit.TipWhenTrimmed(new TextBlock { Text = template.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 2) });
            name.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
            var about = TextFit.TipWhenTrimmed(new TextBlock { Text = template.Description, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Height = 46, TextTrimming = TextTrimming.WordEllipsis });
            about.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            var b = new Button
            {
                Style = Ui.Res<Style>("SoftButton"), Width = GalleryTile, Padding = new Thickness(10), Margin = new Thickness(0, 0, 8, 8),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
                Content = new StackPanel { Children = { image, name, about } }, ToolTip = template.Description,
            };
            System.Windows.Automation.AutomationProperties.SetName(b, "Start from " + template.Name);
            var t = template;
            b.Click += (_, _) =>
            {
                chosen = t;
                CloseModal(true);
            };
            wrap.Children.Add(b);
        }
        var scroll = new ScrollViewer { Content = wrap, MaxHeight = Math.Max(240, ModalRoom - 200), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => CloseModal(false);
        string note = (_w.Parts?.Count ?? 0) > 0 ? "Picking one replaces the parts in the creator now; Undo brings them back." : "Pick one to start from.";
        if (!await ShowModal(Ui.Dialog(this, "Templates", note, scroll, new StackPanel { Children = { cancel } }, width: GalleryTile * 3 + 24 + 64)) || chosen is null) return;
        Replace(chosen.Make());
    }
}
