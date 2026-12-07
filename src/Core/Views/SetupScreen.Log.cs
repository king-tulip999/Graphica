using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Core.SimRacing.Race;

namespace Core.Views;

internal sealed partial class SetupScreen
{
    private static int LogKeep => AppIdentity.IsVelocita ? 6 : 10;
    private const double LogTextSize = 12.5;
    private readonly List<string> _logShown = new();
    private readonly Queue<string> _logQueue = new();
    private readonly DispatcherTimer _logTimer = new() { Interval = TimeSpan.FromMilliseconds(530) };
    private StackPanel? _logLines;
    private FrameworkElement? _cursor;

    private void StartLog()
    {
        _logQueue.Enqueue(AppIdentity.Name + " setup");
        _logQueue.Enqueue(_firstRun ? "first start" : "settings loaded");
        if (AppIdentity.IsVelocita) _logQueue.Enqueue(RaceFormat.Count(PageOptions().Count(o => o.On()), "page") + " on");
        if (AppIdentity.IsTecnica && _app.IsAdmin) _logQueue.Enqueue("running as administrator");
        _logQueue.Enqueue("ready");
        _logTimer.Tick += (_, _) => LogTick();
        Loaded += (_, _) => _logTimer.Start();
        Unloaded += (_, _) => _logTimer.Stop();
    }

    private void LogTick()
    {
        if (_cursor is not null) _cursor.Opacity = _cursor.Opacity > 0.5 ? 0 : 1;
        if (_logQueue.Count > 0 && _logLines is not null) ShowLogLine(_logQueue.Dequeue());
    }

    private void Log(string line)
    {
        if (_logQueue.Count == 0 && _logLines is not null) ShowLogLine(line);
        else _logQueue.Enqueue(line);
    }

    private void ShowLogLine(string line)
    {
        _logShown.Add(line);
        if (_logShown.Count > LogKeep) _logShown.RemoveAt(0);
        if (_logLines is null) return;
        var row = LogRow(line);
        TerminalFx.SetTypes(row, true);
        _logLines.Children.Add(row);
        while (_logLines.Children.Count > LogKeep) _logLines.Children.RemoveAt(0);
        if (_cursor is not null) _cursor.Opacity = 1;
    }

    private FrameworkElement LogPanel()
    {
        _logLines = new StackPanel();
        foreach (var line in _logShown) _logLines.Children.Add(LogRow(line));
        var block = new Border { Width = 8, Height = 14, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(Border.BackgroundProperty, "NavAccent");
        _cursor = block;
        var prompt = LogRow("");
        var cursorRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0), Children = { prompt, block } };
        return new StackPanel { Margin = new Thickness(0, 34, 0, 0), Children = { _logLines, cursorRow } };
    }

    private static TextBlock LogRow(string text)
    {
        var row = TextFit.TipWhenTrimmed(new TextBlock { FontSize = LogTextSize, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 3) });
        var mark = new Run("> ");
        mark.SetResourceReference(TextElement.ForegroundProperty, "NavAccent");
        row.Inlines.Add(mark);
        var words = new Run(text);
        words.SetResourceReference(TextElement.ForegroundProperty, "TextMuted");
        row.Inlines.Add(words);
        return row;
    }

    private List<Choice> Logged(List<Choice> choices)
    {
        foreach (var choice in choices)
        {
            var change = choice.Changed;
            string title = choice.Title;
            choice.Changed = on => { change(on); Log((on ? "+ " : "- ") + title); };
        }
        return choices;
    }
}
