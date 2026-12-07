using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.Services;
using Core.SimRacing.Race;
using Core.Theme;

namespace Core.Views;

internal static class ChangelogDialog
{
    private const double TitleSize = 28, NotesScale = 1.18, DialogWidth = 896, DialogHeight = 560, SideWidth = 180, TagWidth = 72, Side = 21, Gutter = 8, ShownDetails = 3;
    private const int ListedReleases = 20, FilterFrom = 6;

    private sealed record Release(ReleaseInfo Info, ReleaseNoteSet Notes);

    public static Task Show(MainWindow window, UpdateService updates, Version? since, bool justUpdated)
    {
        if (justUpdated) updates.MarkSeen();
        string app = AppIdentity.Name;
        var installed = updates.Installed;

        var mark = new BrandMark { Trimmed = true, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        mark.SetResourceReference(BrandMark.ForegroundProperty, "LogoFg");
        mark.SetResourceReference(BrandMark.AccentProperty, "LogoAccent");
        Grid.SetRowSpan(mark, 2);
        var title = new TextBlock { Text = justUpdated ? $"What's new in {app}" : $"{app} release notes", Style = Ui.Res<Style>("H2"), FontSize = TitleSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetColumn(title, 1);
        string running = justUpdated ? "You're now running version " : "You're running version ";
        var subtitle = new TextBlock { Text = running + VersionText(installed, null), Style = Ui.Res<Style>("Muted"), Margin = new Thickness(0, 2, 0, 0) };
        Grid.SetColumn(subtitle, 1);
        Grid.SetRow(subtitle, 1);
        var close = Ui.IconButton("I.X", "Close", () => window.CloseModal(false));
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(0, -4, -8, 0);
        Grid.SetColumn(close, 2);
        Grid.SetRowSpan(close, 2);

        Run? fromRun = null;
        var versions = new TextBlock { Style = Ui.Res<Style>("Body"), VerticalAlignment = VerticalAlignment.Center };
        if (justUpdated && since is { } from)
        {
            versions.Inlines.Add(fromRun = Colored(VersionText(from, null), "TextMuted"));
            versions.Inlines.Add(new InlineUIContainer(Glyph("I.ArrowRight", "TextFaint", 13, new Thickness(8, 0, 8, 0))) { BaselineAlignment = BaselineAlignment.Center });
        }
        var to = Colored(VersionText(installed, null), "AccentText");
        to.FontWeight = FontWeights.SemiBold;
        versions.Inlines.Add(to);
        var releaseCount = Colored("", "TextFaint");
        versions.Inlines.Add(releaseCount);
        var date = new TextBlock { Style = Ui.Res<Style>("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(date, Dock.Right);
        var versionRow = new DockPanel { Margin = new Thickness(0, 14, 0, 14), Children = { date, versions } };
        Grid.SetRow(versionRow, 2);
        Grid.SetColumnSpan(versionRow, 3);

        var head = new Grid { Margin = new Thickness(Side, 20, Side, 0) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (int i = 0; i < 3; i++) head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.Children.Add(mark);
        head.Children.Add(title);
        head.Children.Add(subtitle);
        head.Children.Add(close);
        head.Children.Add(versionRow);
        var header = Lined(head, top: false);
        DockPanel.SetDock(header, Dock.Top);

        string page = UpdateService.ReleasesPage;
        var github = Ui.LabeledButton("I.External", "Full release notes", () => Ui.OpenUrl(page));
        github.ToolTip = page;
        var go = new Button { Content = $"Continue to {app}", Style = Ui.Res<Style>("PrimaryButton"), IsDefault = true };
        go.Click += (_, _) => window.CloseModal(false);
        DockPanel.SetDock(go, Dock.Right);
        var footerRow = new DockPanel { Margin = new Thickness(Side, 14, Side, 16), LastChildFill = false, Children = { go, github } };
        var footer = Lined(footerRow, top: true);
        DockPanel.SetDock(footer, Dock.Bottom);

        var content = Notes(updates, since, justUpdated, (all, fresh) =>
        {
            if (all.FirstOrDefault(r => r.Version == installed)?.Published is { } at) date.Text = "Released " + Dates.Date(at.ToLocalTime());
            to.Text = VersionText(installed, all);
            subtitle.Text = running + VersionText(installed, all);
            if (fromRun is not null && since is { } previous) fromRun.Text = VersionText(previous, all);
            if (justUpdated && fresh > 1) releaseCount.Text = "  ·  " + RaceFormat.Count(fresh, "release");
        }, url => { page = url; github.ToolTip = url; });

        var card = new Tile
        {
            Style = Ui.Res<Style>("LiftedCard"),
            Width = DialogWidth,
            Height = Math.Min(DialogHeight, Ui.DialogMaxHeight(window.ModalRoom)),
            MaxHeight = Ui.DialogMaxHeight(window.ModalRoom),
            Padding = new Thickness(0),
            Child = new DockPanel { Children = { header, footer, content } },
        };
        System.Windows.Automation.AutomationProperties.SetName(card, title.Text);

        var shown = window.ShowModal(card);
        go.Focus();
        return shown;
    }

    internal static FrameworkElement Notes(UpdateService updates, Version? since, bool justUpdated, Action<List<ReleaseInfo>, int>? loaded = null, Action<string>? pageChanged = null)
    {
        string app = AppIdentity.Name;
        var installed = updates.Installed;
        var body = new StackPanel { Margin = new Thickness(Side - 8, 0, Side - Gutter, 12) };
        body.LayoutTransform = new ScaleTransform(NotesScale, NotesScale);
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, Gutter, 0), Focusable = false };
        var content = new DockPanel { Margin = new Thickness(Side, 0, 0, 0) };
        content.Children.Add(scroll);

        async Task Load()
        {
            body.Children.Clear();
            body.Children.Add(Loading());
            List<ReleaseInfo> all;
            try { all = await updates.ReleasesUpToInstalledAsync(since); }
            catch (Exception ex)
            {
                body.Children.Clear();
                bool offline = ex is HttpRequestException or TaskCanceledException;
                body.Children.Add(State(offline ? "Couldn't reach GitHub" : "Couldn't load the release notes",
                    offline ? "The notes can't load without a connection." : ex.Message, ("Try again", () => _ = Load())));
                return;
            }
            var mine = all.FirstOrDefault(r => r.Version == installed);
            var picked = UpdateService.Between(all, justUpdated ? since ?? PreviousOf(installed, all) : null, installed)
                .Select(r => new Release(r, ReleaseNotes.For(r.Notes, AppIdentity.Kind))).ToList();
            if (picked.Any(r => r.Notes.Count > 0)) picked = picked.Where(r => r.Notes.Count > 0).ToList();
            var fresh = picked.Where(r => r.Notes.Count > 0).Select(r => r.Info.Version).ToHashSet();
            loaded?.Invoke(all, fresh.Count);
            pageChanged?.Invoke(picked.Count == 1 ? picked[0].Info.PageUrl : UpdateService.ListPageFor(picked.FirstOrDefault()?.Info ?? all.FirstOrDefault()));
            body.Children.Clear();
            if (mine is null && justUpdated)
            {
                body.Children.Add(State($"No notes for {VersionText(installed, all)} yet", "This version's release notes aren't on GitHub. They show here once they're published."));
                return;
            }
            if (picked.Count == 0 || picked.All(r => r.Notes.Count == 0))
            {
                body.Children.Add(State($"Nothing changed in {app}", "The notes for this update only list changes for the other apps."));
                return;
            }
            var list = UpdateService.Between(all, null, installed)
                .Select(r => new Release(r, ReleaseNotes.For(r.Notes, AppIdentity.Kind)))
                .Where(r => r.Notes.Count > 0).Take(ListedReleases).ToList();
            if (list.Count == 0) list = picked;
            ShowList(list, justUpdated ? fresh : new HashSet<Version>());
        }

        void ShowList(List<Release> list, HashSet<Version> fresh)
        {
            int selected = 0;
            int filter = 0;
            var rows = new List<(Button Button, Border Stripe)>();
            var side = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            for (int i = 0; i < list.Count; i++)
            {
                if (fresh.Count > 0 && i == fresh.Count && i < list.Count)
                {
                    var before = new TextBlock { Text = "Before your update", Style = Ui.Res<Style>("Caption"), Margin = new Thickness(10, 12, 0, 4) };
                    before.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
                    side.Children.Add(before);
                }
                var r = list[i];
                var row = VersionRow(r, fresh.Contains(r.Info.Version));
                int at = i;
                row.Button.Click += (_, _) => Pick(at);
                rows.Add(row);
                side.Children.Add(row.Button);
            }
            var sideScroll = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Width = SideWidth };
            var sideFrame = Hairline.Frame(new Border { Child = sideScroll, Margin = new Thickness(0, 14, 0, 14) }, Sides.Right);
            sideFrame.SetResourceReference(Border.BorderBrushProperty, "Line");
            if (list.Count < 2) sideFrame.Visibility = Visibility.Collapsed;
            content.Children.Insert(0, sideFrame);
            content.PreviewKeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Down or Key.Up) || list.Count < 2) return;
                int next = selected + (e.Key == Key.Down ? 1 : -1);
                if (next < 0 || next >= list.Count) return;
                Pick(next);
                rows[next].Button.Focus();
                e.Handled = true;
            };

            void Pick(int index)
            {
                selected = index;
                filter = 0;
                for (int i = 0; i < rows.Count; i++) Mark(rows[i], i == index);
                Draw();
                scroll.ScrollToTop();
            }

            void Draw()
            {
                var r = list[selected];
                pageChanged?.Invoke(r.Info.PageUrl);
                body.Children.Clear();
                var headRow = new TextBlock { Style = Ui.Res<Style>("H2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 2) };
                headRow.Inlines.Add(new Run("Version " + r.Info.Tag.TrimStart('v', 'V')));
                if (r.Info.Published is { } at)
                {
                    var when = Colored("   " + Dates.Date(at.ToLocalTime()), "TextFaint");
                    when.FontSize = 13;
                    when.FontWeight = FontWeights.Normal;
                    headRow.Inlines.Add(when);
                }
                body.Children.Add(headRow);
                if (ShownTitle(r) is { } name) body.Children.Add(Rich(name, "TextMuted"));
                var kinds = Order.Where(k => r.Notes.CountOf(k) > 0).ToList();
                if (r.Notes.Count > FilterFrom && kinds.Count > 1)
                {
                    var options = new List<string> { "All " + r.Notes.Count };
                    options.AddRange(kinds.Select(k => KindLabel(k) + " " + r.Notes.CountOf(k)));
                    var seg = Ui.Segmented(options, filter, i => { filter = i; Draw(); }, "changelog-filter");
                    seg.HorizontalAlignment = HorizontalAlignment.Left;
                    seg.Margin = new Thickness(0, 10, 0, 0);
                    seg.LayoutTransform = new ScaleTransform(1 / NotesScale, 1 / NotesScale);
                    body.Children.Add(seg);
                }
                var shown = Order.SelectMany(k => r.Notes.Of(k)).Where(n => filter == 0 || n.Kind == kinds[filter - 1]);
                var items = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                foreach (var note in shown) items.Children.Add(NoteRow(note));
                body.Children.Add(items);
                Motion.FadeIn(body);
            }

            Pick(0);
        }
        _ = Load();
        return content;
    }

    private static string VersionText(Version version, List<ReleaseInfo>? known) =>
        known?.FirstOrDefault(r => r.Version == version)?.Tag.TrimStart('v', 'V') ?? UpdateService.Tag(version).TrimStart('v');

    private static Version? PreviousOf(Version installed, List<ReleaseInfo> all) =>
        all.Where(r => r.Version < installed).Select(r => (Version?)r.Version).FirstOrDefault();

    private static string? ShownTitle(Release release) => release.Notes.HasOtherApps ? null : release.Info.Title;

    private static readonly ChangeKind[] Order = { ChangeKind.Important, ChangeKind.New, ChangeKind.Improved, ChangeKind.Fixed };

    private static string KindLabel(ChangeKind kind) => kind switch
    {
        ChangeKind.Important => "Check",
        ChangeKind.New => "New",
        ChangeKind.Improved => "Improved",
        _ => "Fixed",
    };

    private static (string Soft, string Deep) KindBrushes(ChangeKind kind) => kind switch
    {
        ChangeKind.Important => ("WarnSoft", "WarnDeep"),
        ChangeKind.New => ("AccentSoft", "AccentText"),
        ChangeKind.Improved => ("SurfaceAlt", "Text"),
        _ => ("SurfaceAlt", "TextMuted"),
    };

    private static (Button Button, Border Stripe) VersionRow(Release release, bool fresh)
    {
        var version = new TextBlock { Text = release.Info.Tag.TrimStart('v', 'V'), Style = Ui.Res<Style>("Body"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        version.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
        var top = new DockPanel { LastChildFill = false };
        top.Children.Add(version);
        if (fresh)
        {
            var chip = Ui.Chip("New", "AccentSoft", "AccentText");
            DockPanel.SetDock(chip, Dock.Right);
            top.Children.Add(chip);
        }
        var lines = new StackPanel { Children = { top } };
        if (release.Info.Published is { } at)
        {
            var when = new TextBlock { Text = Dates.Date(at.ToLocalTime()), Style = Ui.Res<Style>("Caption") };
            when.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            lines.Children.Add(when);
        }
        var stripe = new Border { IsHitTestVisible = false };
        lines.Margin = new Thickness(10, 7, 8, 7);
        var face = new Grid { Children = { stripe, lines } };
        var button = new Button { Style = Ui.Res<Style>("QuietButton"), Content = face, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0), Margin = new Thickness(0, 0, 0, 2) };
        Controls.ClickGuard.SetAllowRepeat(button, true);
        System.Windows.Automation.AutomationProperties.SetName(button, "Version " + version.Text);
        return (button, stripe);
    }

    private static void Mark((Button Button, Border Stripe) row, bool on)
    {
        if (on)
        {
            Ui.Picked(row.Stripe, true);
        }
        else
        {
            Ui.Picked(row.Stripe, false);
        }
    }

    private static FrameworkElement NoteRow(NoteEntry note)
    {
        var (soft, deep) = KindBrushes(note.Kind);
        var tag = Ui.Chip(KindLabel(note.Kind), soft, deep);
        tag.Width = TagWidth;
        tag.VerticalAlignment = VerticalAlignment.Top;
        tag.LayoutTransform = new ScaleTransform(1 / NotesScale, 1 / NotesScale);
        ((TextBlock)tag.Child).HorizontalAlignment = HorizontalAlignment.Center;
        var text = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
        string? title = note.Kind == ChangeKind.Important ? Join(note.Change ?? "Changed", note.Area) : note.Name ?? (note.Area.Length > 0 ? note.Area : null);
        if (title is not null)
        {
            var head = new TextBlock { Style = Ui.Res<Style>("Body"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            foreach (var run in Runs(title, "Heading")) head.Inlines.Add(run);
            head.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
            if (note.Beta) head.Inlines.Add(Where("Beta"));
            if (note.Name is not null && note.Area.Length > 0 && note.Kind != ChangeKind.Important) head.Inlines.Add(Where(note.Area));
            text.Children.Add(head);
        }
        if (note.Intro is { } intro) text.Children.Add(Rich(intro, "TextMuted"));
        if (note.Text.Length > 0) text.Children.Add(Rich(note.Text, title is null ? "Text" : "TextMuted"));
        if (note.Details.Count > 0) text.Children.Add(Details(note.Details));
        Grid.SetColumn(text, 1);
        var row = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(tag);
        row.Children.Add(text);
        var frame = Hairline.Frame(new Border { Child = row, Padding = new Thickness(0, 9, 0, 9) }, Sides.Bottom);
        frame.SetResourceReference(Border.BorderBrushProperty, "Line");
        return frame;
    }

    private static string Join(string change, string area) => area.Length > 0 ? change + " · " + area : change;

    private static FrameworkElement Details(IReadOnlyList<string> details)
    {
        var list = new StackPanel();
        void Add(string detail)
        {
            var line = Rich(detail, "TextMuted", "Caption");
            line.Margin = new Thickness(0, 1, 0, 1);
            list.Children.Add(line);
        }
        foreach (var detail in details.Take((int)ShownDetails)) Add(detail);
        var frame = Hairline.Frame(new Border { Child = list, Padding = new Thickness(12, 0, 0, 0), Margin = new Thickness(0, 5, 0, 0) }, Sides.Left);
        frame.SetResourceReference(Border.BorderBrushProperty, "Line");
        if (details.Count <= ShownDetails) return frame;
        var more = new Button { Style = Ui.Res<Style>("QuietButton"), Content = $"Show {details.Count - (int)ShownDetails} more", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(-6, 2, 0, 0) };
        more.SetResourceReference(Control.ForegroundProperty, "AccentText");
        var stack = new StackPanel { Children = { frame, more } };
        more.Click += (_, _) =>
        {
            foreach (var detail in details.Skip((int)ShownDetails)) Add(detail);
            stack.Children.Remove(more);
        };
        return stack;
    }

    private static TextBlock Rich(string text, string brush, string style = "Body")
    {
        var block = new TextBlock { Style = Ui.Res<Style>(style), TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        foreach (var run in Runs(text, brush == "TextMuted" ? "Text" : brush)) block.Inlines.Add(run);
        return block;
    }

    private static IEnumerable<Run> Runs(string text, string boldBrush)
    {
        foreach (var (part, bold) in ReleaseNotes.Runs(text))
        {
            var run = new Run(part);
            if (bold)
            {
                run.FontWeight = FontWeights.SemiBold;
                run.SetResourceReference(TextElement.ForegroundProperty, boldBrush);
            }
            yield return run;
        }
    }

    private static Run Where(string area)
    {
        var run = Colored("   " + area, "TextFaint");
        run.FontSize = 12;
        run.FontWeight = FontWeights.SemiBold;
        return run;
    }

    private static Run Colored(string text, string brush)
    {
        var run = new Run(text);
        run.SetResourceReference(TextElement.ForegroundProperty, brush);
        return run;
    }

    private static Icon Glyph(string icon, string brush, double size, Thickness margin)
    {
        var glyph = new Icon { Data = Ui.Res<Geometry>(icon), Width = size, Height = size, Margin = margin };
        glyph.SetResourceReference(Control.ForegroundProperty, brush);
        return glyph;
    }

    private static Border Lined(FrameworkElement child, bool top)
    {
        var border = Hairline.Frame(new Border { Child = child, Margin = top ? new Thickness(0) : new Thickness(Side, 0, Side, 0) }, top ? Sides.Top : Sides.Bottom);
        if (!top) child.Margin = new Thickness(0, child.Margin.Top, 0, child.Margin.Bottom);
        border.SetResourceReference(Border.BorderBrushProperty, "Line");
        return border;
    }

    private static FrameworkElement Loading()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 14) };
        row.Children.Add(new LoadingSpinner(18) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = "Loading the release notes…", Style = Ui.Res<Style>("Muted"), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private static FrameworkElement State(string head, string text, (string Label, Action Run)? action = null)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 16, 0, 14) };
        stack.Children.Add(new TextBlock { Text = head, Style = Ui.Res<Style>("H3"), TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = text, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        if (action is { } a)
        {
            var button = new Button { Content = a.Label, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            button.Click += (_, _) => a.Run();
            stack.Children.Add(button);
        }
        return stack;
    }
}
