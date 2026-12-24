using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Vanilla_RTX_App.Core.Announcements;
using Vanilla_RTX_App.Core.Overlays;
using static Vanilla_RTX_App.Core.Settings.EnvironmentVariables.Persistent;

namespace Vanilla_RTX_App;

/// <summary>
/// The sidebar log - the app's running commentary, newest message on top, typed out as it arrives.
///
/// <para><b>Two halves that never wait on each other.</b> <see cref="Log"/> can be called from any
/// thread and only queues. A timer on the UI thread takes the oldest queued message and types it
/// start to finish before the next, so messages read in order however fast they come in.</para>
///
/// <para><b>The surface and the text are separate.</b> <c>SidebarLog</c> is an empty TextBox that is
/// only ever the surface, because a TextBox's fill, border and hover are what the boxes around it
/// have. The text is in TextBlocks over it, because a TextBox can't hold a link or a bold word. The
/// pointer and focus reach the text, so the surface is told about both.</para>
///
/// <para><b>The message being typed has a block to itself.</b> A TextBlock lays out all of its text
/// again whenever any of it changes, and colour emoji make that slow: with a full log, typing into the
/// block that holds it took ten times as long as into an empty one. <c>SidebarLogTyping</c> holds one
/// message at a time and hands it to <c>SidebarLogText</c> when it is complete, so at rest the whole
/// log can be selected as one text. <c>SidebarLogText</c> is touched once per message, and never while
/// one is being typed.</para>
/// </summary>
public sealed partial class MainWindow
{
    public enum LogLevel
    {
        Success, Informational, Warning, Error, Network, Lengthy, Misc, Teletext, Alchitex, Cache, Package,
        DLSS, ShaderMods, LUT, VanillaRTX, Selected, MCPreview, MCRelease, Cleaning, Reset, Import
    }

    /// <summary>One message: what it reads as, prefix included, and the same text cut where its formatting changes.</summary>
    private sealed record LogEntry(string Text, IReadOnlyList<InlineRun> Runs);

    /// <summary>How much the log keeps. Whole messages are dropped past it, oldest first, but never the newest.</summary>
    internal const int MaxLogChars = 4000;

    private static readonly Lock _logGate = new();
    private static readonly List<LogEntry> _logEntries = new();  // everything kept, oldest first
    private static readonly Queue<LogEntry> _logPending = new(); // the ones not on screen yet

    /// <summary>
    /// Adds a message. <paramref name="markdown"/> formats it - emphasis, code and links, as in a
    /// Teletext card. Off unless asked for: most messages carry file paths and pack names, where an
    /// underscore or an asterisk is only itself.
    /// </summary>
    public static void Log(string message, LogLevel? level = null, bool markdown = false)
    {
        string prefix = level switch
        {
            LogLevel.Success => "✅ ",
            LogLevel.Informational => "ℹ️ ",
            LogLevel.Warning => "⚠️ ",
            LogLevel.Error => "❌ ",
            LogLevel.Selected => "📍 ",
            LogLevel.MCPreview => "🚧 ",
            LogLevel.MCRelease => "🟩 ",
            LogLevel.Cleaning => "🧹 ",
            LogLevel.Reset => "🔄️ ",
            LogLevel.Lengthy => "⏳ ",
            LogLevel.Teletext => "📢 ",
            LogLevel.Network => "🛜 ",
            LogLevel.Misc => "🛸 ",
            LogLevel.Alchitex => "🟦 ",
            LogLevel.Cache => "💾 ",
            LogLevel.DLSS => "🫧 ",
            LogLevel.ShaderMods => "✨ ",
            LogLevel.LUT => "🎨 ",
            LogLevel.VanillaRTX => "⛏️ ",
            LogLevel.Package => "📦 ",
            LogLevel.Import => "📥 ",
            null => "",
            _ => "💩 "
        };

        IReadOnlyList<InlineRun> runs = markdown
            ? new[] { new InlineRun(prefix) }.Concat(MarkdownRenderer.ParseInlineRuns(message)).Where(r => r.Text.Length > 0).ToArray()
            : new[] { new InlineRun(prefix + message) };
        var entry = new LogEntry(string.Concat(runs.Select(r => r.Text)), runs);

        lock (_logGate)
        {
            // Saying the same thing twice in a row says nothing.
            if (_logEntries.Count > 0 && _logEntries[^1].Text == entry.Text) return;

            _logEntries.Add(entry);
            _logPending.Enqueue(entry);

            var kept = _logEntries.Sum(e => e.Text.Length);
            while (kept > MaxLogChars && _logEntries.Count > 1)
            {
                var oldest = _logEntries[0];
                kept -= oldest.Text.Length;
                _logEntries.RemoveAt(0);
                if (_logPending.TryPeek(out var pending) && ReferenceEquals(pending, oldest)) _logPending.Dequeue();
            }
        }
    }

    /// <summary>The whole log as plain text, newest first, for the debug report.</summary>
    internal static string LogSnapshot()
    {
        lock (_logGate) return string.Join(Environment.NewLine, _logEntries.Select(e => e.Text).Reverse());
    }

    // ── Typing it out. Everything below is UI thread only. ───────────────────────────────────

    private const double BaselineCharsPerTick = 2.0;
    private const double CatchUpFraction = 0.10; // share of the whole backlog revealed each tick
    private const int CursorBlinkMs = 750;

    /// <summary>
    /// Time between ticks. Every tick that reveals text lays the message out again, so this is the
    /// lever on what the typing costs the CPU, and slower machines get a longer one.
    /// </summary>
    private static int TypewriterIntervalMs()
    {
        try
        {
            if (Windows.System.Power.PowerManager.EnergySaverStatus == Windows.System.Power.EnergySaverStatus.On)
                return 64;

            return Environment.ProcessorCount switch
            {
                >= 24 => 4,
                >= 16 => 8,
                >= 8 => 16,
                >= 5 => 32,
                _ => 64,
            };
        }
        catch { return 16; }
    }

    private DispatcherQueueTimer? _typewriterTimer;
    private TypedEntry? _typing;
    private int _shownEntries;

    /// <summary>
    /// The write head after the newest message, one for each block. It blinks by colour, since taking
    /// the text away could change where the line wraps and make the whole log jump. The finished
    /// block's stays in place unseen while a message is typed, because removing it lays that block out.
    /// </summary>
    private readonly Run _logCursor = new() { Text = " |" };
    private readonly Run _typingCursor = new() { Text = " |" };
    private readonly SolidColorBrush _logCursorOff = new(Microsoft.UI.Colors.Transparent);

    private void InitializeLogTypewriter()
    {
        void Surface(string state) => VisualStateManager.GoToState(SidebarLog, state, true);
        bool Focused() => SidebarLogText.FocusState != FocusState.Unfocused || SidebarLogTyping.FocusState != FocusState.Unfocused;
        SidebarLogScroller.PointerEntered += (_, _) => { if (!Focused()) Surface("PointerOver"); };
        SidebarLogScroller.PointerExited += (_, _) => { if (!Focused()) Surface("Normal"); };
        foreach (var block in new[] { SidebarLogTyping, SidebarLogText })
        {
            block.GotFocus += (_, _) => Surface("Focused");
            block.LostFocus += (_, _) => Surface("Normal");
        }

        _typewriterTimer = DispatcherQueue.CreateTimer();
        _typewriterTimer.Interval = TimeSpan.FromMilliseconds(TypewriterIntervalMs());
        _typewriterTimer.Tick += (_, _) => TypewriterTick();
        _typewriterTimer.Start();
    }

    private void TypewriterTick()
    {
        var animate = !SuspendUIAnimations;
        var finished = false;

        do
        {
            LogEntry? next = null;
            int waiting, onScreen;
            lock (_logGate)
            {
                if (_typing is null) _logPending.TryDequeue(out next);
                waiting = _logPending.Sum(e => e.Text.Length);
                onScreen = _logEntries.Count - _logPending.Count;
            }

            if (next is not null) BeginEntry(next);
            DropOldestShown(onScreen);
            if (_typing is null) break;

            var backlog = waiting + _typing.Remaining;
            _typing.Reveal(animate ? (int)Math.Max(BaselineCharsPerTick, Math.Ceiling(backlog * CatchUpFraction)) : _typing.Remaining);
            if (_typing.Remaining > 0) break;

            FinishEntry(_typing);
            finished = true;
        }
        while (!animate);

        if (finished)
        {
            SidebarLogScroller.UpdateLayout();
            SidebarLogScroller.ChangeView(null, 0, null, true);
        }

        ShowCursor(animate);
    }

    /// <summary>Opens an empty message above the others.</summary>
    private void BeginEntry(LogEntry entry)
    {
        LightCursor(_logCursor, false);

        var span = new Span();
        SidebarLogTyping.Inlines.Add(span);
        SidebarLogTyping.Visibility = Visibility.Visible;
        _shownEntries++;
        _typing = new TypedEntry(entry, span);
    }

    private void ClearTyping()
    {
        SidebarLogTyping.Inlines.Clear();
        SidebarLogTyping.Visibility = Visibility.Collapsed;
        _typing = null;
    }

    /// <summary>
    /// Moves a complete message in with the others. Their text is one flat run of inlines -
    /// message, cursor, blank line, message, blank line, message - so copying it out gives the same
    /// blank lines that are on screen.
    /// </summary>
    private void FinishEntry(TypedEntry typed)
    {
        ClearTyping();

        var inlines = SidebarLogText.Inlines;
        inlines.Remove(_logCursor);
        if (inlines.Count > 0) inlines.Insert(0, new Run { Text = "\n\n" });
        inlines.Insert(0, typed.Span);
        SidebarLogFinished.Visibility = Visibility.Visible;
    }

    /// <summary>Takes messages the log no longer keeps off the bottom.</summary>
    private void DropOldestShown(int keep)
    {
        var inlines = SidebarLogText.Inlines;
        for (; _shownEntries > keep; _shownEntries--)
        {
            if (inlines.Count == 0) // only the one being typed is left
            {
                ClearTyping();
                continue;
            }
            if (_shownEntries == (_typing is null ? 1 : 2)) // the last one under it, cursor and all
            {
                inlines.Clear();
                SidebarLogFinished.Visibility = Visibility.Collapsed;
                continue;
            }
            inlines.RemoveAt(inlines.Count - 1); // the message
            inlines.RemoveAt(inlines.Count - 1); // the blank line above it
        }
    }

    private void ShowCursor(bool animate)
    {
        var inlines = (_typing is null ? SidebarLogText : SidebarLogTyping).Inlines;
        var cursor = _typing is null ? _logCursor : _typingCursor;
        var present = inlines.Count > 1 && ReferenceEquals(inlines[1], cursor);
        if (!animate || _shownEntries == 0)
        {
            if (present) inlines.RemoveAt(1);
            return;
        }
        if (!present) inlines.Insert(1, cursor);
        LightCursor(cursor, Environment.TickCount64 / CursorBlinkMs % 2 == 0);
    }

    private void LightCursor(Run cursor, bool lit)
    {
        var isLit = cursor.ReadLocalValue(TextElement.ForegroundProperty) == DependencyProperty.UnsetValue;
        if (lit == isLit) return;
        if (lit) cursor.ClearValue(TextElement.ForegroundProperty);
        else cursor.Foreground = _logCursorOff;
    }

    /// <summary>A message on its way onto the screen: how far it has got, and the inline being typed into.</summary>
    private sealed class TypedEntry(LogEntry entry, Span span)
    {
        public Span Span => span;

        private int _revealed;
        private int _run;      // index of the run being typed
        private int _runStart; // where that run starts in the message
        private Run? _live;    // its element, once it has one

        public int Remaining => entry.Text.Length - _revealed;

        public void Reveal(int count)
        {
            _revealed = SnapForward(entry.Text, Math.Min(entry.Text.Length, _revealed + count));

            while (_run < entry.Runs.Count && _runStart < _revealed)
            {
                var source = entry.Runs[_run];
                if (_live is null)
                    span.Inlines.Add(MarkdownRenderer.CreateInline(source with { Text = "" }, TeletextCard.OpenLink, out _live));

                var length = Math.Min(source.Text.Length, _revealed - _runStart);
                _live.Text = source.Text[..length];
                if (length < source.Text.Length) return;

                _runStart += length;
                _run++;
                _live = null;
            }
        }

        /// <summary>Moves a cut past what would leave half a character: a surrogate pair, or an emoji's variation selector or combining mark.</summary>
        private static int SnapForward(string s, int cut)
        {
            if (cut <= 0 || cut >= s.Length) return cut;
            if (char.IsHighSurrogate(s[cut - 1]) && char.IsLowSurrogate(s[cut])) cut++;
            while (cut < s.Length && IsJoiningMark(s[cut])) cut++;
            return cut;
        }

        private static bool IsJoiningMark(char c) =>
            c is '\uFE0F' or '\uFE0E' ||
            CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;
    }
}
