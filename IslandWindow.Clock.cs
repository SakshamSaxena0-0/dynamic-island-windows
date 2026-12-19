using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.UI;

namespace DynamicIsland;

/// <summary>
/// Timer and stopwatch: the bottom row of the CP panel, plus a countdown and a stopwatch
/// readout on the resting island while they are in use.
/// </summary>
public partial class IslandWindow
{
    private enum TimerState { Idle, Running, Paused }

    private enum TimerPart { None, Hours, Minutes, Seconds }

    // One monotonic clock for both tools, immune to system clock changes.
    private readonly Stopwatch _clockBase = Stopwatch.StartNew();
    private readonly DispatcherTimer _clockTick = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };

    private int _timerH;
    private int _timerM = 5;
    private int _timerS;
    private TimerState _timerState;
    private TimeSpan _timerTotal;
    private TimeSpan _timerEnd;
    private TimeSpan _timerLeftAtPause;
    private TimerPart _pickerPart;
    private bool _swallowClickUp;

    private bool _swRunning;
    private TimeSpan _swAccumulated;
    private TimeSpan _swStartedAt;

    private static readonly IEasingFunction ClockEase = FrozenEase(new CubicEase { EasingMode = EasingMode.EaseOut });

    private TimeSpan ClockNow => _clockBase.Elapsed;

    private TimeSpan TimerSetValue => new(_timerH, _timerM, _timerS);

    private void InitClockTools()
    {
        _clockTick.Tick += (_, _) => ClockTick();
        Shape.PreviewMouseLeftButtonDown += ClockPreviewMouseDown;
        Shape.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!_swallowClickUp) return;
            _swallowClickUp = false;
            e.Handled = true;
        };
        RefreshTimerUi();
        RefreshStopwatchUi();
    }

    /// <summary>Called whenever the island switches view.</summary>
    private void OnClockViewChanged(bool cpVisible)
    {
        if (!cpVisible) ClosePicker(animate: false);
        SyncTimerBar();
        RefreshTimerDigits();
        RefreshStopwatchTime();
    }

    private void UpdateClockTick()
    {
        bool needed = _timerState == TimerState.Running || _swRunning;
        if (needed != _clockTick.IsEnabled) _clockTick.IsEnabled = needed;
    }

    private void ClockTick()
    {
        if (_timerState == TimerState.Running)
        {
            if (ClockNow >= _timerEnd) TimerFinished();
            else RefreshTimerDigits();
        }
        if (_swRunning) RefreshStopwatchTime();
        RefreshIdleClockTools();
    }

    // ---------------- Resting island ----------------

    private static string ShortTime(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    /// <summary>Countdown at the far left and stopwatch at the far right of the resting island.</summary>
    private void RefreshIdleClockTools()
    {
        bool timerOn = _timerState != TimerState.Idle;
        string countdown = timerOn ? ShortTime(RoundUp(TimerLeft)) : "";
        bool changed = SetIdleTool(IdleTimer, IdleTimerText, timerOn, countdown, _timerState == TimerState.Paused);

        bool swOn = _swRunning || _swAccumulated > TimeSpan.Zero;
        changed |= SetIdleTool(IdleStopwatch, IdleSwText, swOn, swOn ? ShortTime(SwElapsed) : "", !_swRunning);

        if (changed && _view == View.Idle) MorphToView();
    }

    /// <summary>Returns true when the item's size may have changed, so the island should re-fit.</summary>
    private static bool SetIdleTool(FrameworkElement item, TextBlock label, bool shown, string text, bool dimmed)
    {
        bool changed = (item.Visibility == Visibility.Visible) != shown;
        if (changed) item.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (label.Text != text)
        {
            changed |= label.Text.Length != text.Length;
            label.Text = text;
        }
        // A paused timer or stopped stopwatch stays visible but faded; the separator keeps its look.
        if (item is Panel panel)
        {
            foreach (UIElement child in panel.Children)
                if (child is not Border) child.Opacity = dimmed ? 0.5 : 1.0;
        }
        return changed;
    }

    // ---------------- Timer ----------------

    private TimeSpan TimerLeft => _timerState switch
    {
        TimerState.Running => _timerEnd > ClockNow ? _timerEnd - ClockNow : TimeSpan.Zero,
        TimerState.Paused => _timerLeftAtPause,
        _ => TimerSetValue,
    };

    // Round up so the display reads 00:00:01 until the very end, like a phone timer.
    private static TimeSpan RoundUp(TimeSpan t) => TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds - 0.001));

    private void TimerStart_Click(object sender, RoutedEventArgs e)
    {
        ClosePicker(animate: true);
        switch (_timerState)
        {
            case TimerState.Idle:
                if (TimerSetValue <= TimeSpan.Zero) return;
                _timerTotal = TimerSetValue;
                _timerEnd = ClockNow + _timerTotal;
                _timerState = TimerState.Running;
                break;
            case TimerState.Running:
                _timerLeftAtPause = TimerLeft;
                _timerState = TimerState.Paused;
                break;
            case TimerState.Paused:
                _timerEnd = ClockNow + _timerLeftAtPause;
                _timerState = TimerState.Running;
                break;
        }
        RefreshTimerUi();
    }

    /// <summary>Stops the timer and puts back the time that was set.</summary>
    private void TimerReset_Click(object sender, RoutedEventArgs e)
    {
        _timerState = TimerState.Idle;
        RefreshTimerUi();
    }

    /// <summary>Stops the timer if needed and sets hours, minutes and seconds to zero.</summary>
    private void TimerClear_Click(object sender, RoutedEventArgs e)
    {
        ClosePicker(animate: true);
        _timerH = _timerM = _timerS = 0;
        _timerState = TimerState.Idle;
        RefreshTimerUi();
    }

    private void TimerFinished()
    {
        _timerState = TimerState.Idle;
        RefreshTimerUi();
        FlashTimerBar();
        PlayTimerSound();
        ShowTimerDonePopup();
    }

    private void RefreshTimerUi()
    {
        bool idle = _timerState == TimerState.Idle;
        TimerStartText.Text = _timerState switch
        {
            TimerState.Running => "Pause",
            TimerState.Paused => "Resume",
            _ => "Start",
        };
        TimerStartButton.IsEnabled = TimerClearButton.IsEnabled = !idle || TimerSetValue > TimeSpan.Zero;
        TimerResetButton.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
        TimerHours.IsEnabled = TimerMinutes.IsEnabled = TimerSeconds.IsEnabled = idle;
        TimerHours.ToolTip = idle ? "Hours" : null;
        TimerMinutes.ToolTip = idle ? "Minutes" : null;
        TimerSeconds.ToolTip = idle ? "Seconds" : null;
        RefreshTimerDigits();
        SyncTimerBar();
        UpdateClockTick();
        RefreshIdleClockTools();
    }

    private void RefreshTimerDigits()
    {
        TimeSpan left = _timerState == TimerState.Running ? RoundUp(TimerLeft) : TimerLeft;
        SetDigit(TimerHours, Math.Min(99, (int)left.TotalHours));
        SetDigit(TimerMinutes, left.Minutes);
        SetDigit(TimerSeconds, left.Seconds);
    }

    private static void SetDigit(Button digit, int value)
    {
        string text = value.ToString("00");
        if (digit.Content as string != text) digit.Content = text;
    }

    /// <summary>
    /// The progress line starts full, reaching the bar's end, and shrinks back toward the
    /// start as the time runs out.
    /// </summary>
    private void SyncTimerBar()
    {
        double left = TimerSetValue > TimeSpan.Zero ? 1 : 0;
        if (_timerState != TimerState.Idle && _timerTotal > TimeSpan.Zero)
            left = Math.Clamp(TimerLeft.TotalSeconds / _timerTotal.TotalSeconds, 0, 1);

        TimerBarFill.BeginAnimation(OpacityProperty, null);
        TimerBarFill.Opacity = 1;

        // Only animate while it can be seen: a long timer would otherwise keep WPF rendering for nothing.
        if (_timerState == TimerState.Running && _view == View.Cp)
        {
            TimeSpan remaining = TimerLeft;
            var drain = new DoubleAnimation(left, 0, remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(1));
            Timeline.SetDesiredFrameRate(drain, 60);
            TimerBarScale.BeginAnimation(ScaleTransform.ScaleXProperty, drain);
        }
        else if (_timerState == TimerState.Idle && _view == View.Cp && Math.Abs(TimerBarScale.ScaleX - left) > 0.001)
        {
            TimerBarScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(left, TimeSpan.FromMilliseconds(420)) { EasingFunction = ClockEase });
        }
        else
        {
            TimerBarScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            TimerBarScale.ScaleX = left;
        }
    }

    private void FlashTimerBar()
    {
        var blink = new DoubleAnimation(1, 0.2, TimeSpan.FromMilliseconds(260))
        {
            AutoReverse = true,
            RepeatBehavior = new RepeatBehavior(3),
        };
        blink.Completed += (_, _) => { if (_timerState == TimerState.Idle) SyncTimerBar(); };
        TimerBarFill.BeginAnimation(OpacityProperty, blink);
    }

    private static void PlayTimerSound()
    {
        try
        {
            string alarm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav");
            if (File.Exists(alarm)) new SoundPlayer(alarm).Play();
            else SystemSounds.Exclamation.Play();
        }
        catch (Exception ex)
        {
            Log.Error("timer.sound", ex);
        }
    }

    private void ShowTimerDonePopup()
    {
        if (_expanded || _hiddenForFullscreen || _preview != PreviewMode.Live) return;
        InfoBattery.Visibility = Visibility.Collapsed;
        InfoArt.Visibility = Visibility.Visible;
        InfoArt.Tag = null;
        InfoArt.SetResourceReference(Border.BackgroundProperty, "ArtPlaceholder");
        InfoArtGlyph.Visibility = Visibility.Visible;
        InfoArtGlyph.Text = Glyph.Stopwatch;
        InfoTitle.Text = "Timer done";
        InfoSubtitle.Text = DescribeDuration(_timerTotal) + " timer";
        InfoBolt.Visibility = Visibility.Collapsed;
        InfoTrailing.Text = "";
        ShowPopup(View.InfoPopup, Math.Max(5000, PopupMs(3000)));
    }

    private static string DescribeDuration(TimeSpan t)
    {
        string text = "";
        if (t.TotalHours >= 1) text += $"{(int)t.TotalHours} hr ";
        if (t.Minutes > 0) text += $"{t.Minutes} min ";
        if (t.Seconds > 0) text += $"{t.Seconds} sec ";
        return text.Trim();
    }

    // ---------------- Timer number picker ----------------

    private void TimerDigit_Click(object sender, RoutedEventArgs e)
    {
        if (_timerState != TimerState.Idle) return;
        TimerPart part = sender == TimerHours ? TimerPart.Hours : sender == TimerMinutes ? TimerPart.Minutes : TimerPart.Seconds;
        if (_pickerPart == part) ClosePicker(animate: true);
        else OpenPicker(part, (Button)sender);
    }

    private Button DigitFor(TimerPart part) => part switch
    {
        TimerPart.Hours => TimerHours,
        TimerPart.Minutes => TimerMinutes,
        _ => TimerSeconds,
    };

    private void OpenPicker(TimerPart part, Button digit)
    {
        if (_pickerPart != TimerPart.None) DigitFor(_pickerPart).Tag = null;
        _pickerPart = part;
        digit.Tag = "open";

        // Centre the picker on the digit, so the chosen number sits where the digit is,
        // with the previous number above it and the next one below.
        Point centre = digit.TranslatePoint(new Point(digit.ActualWidth / 2, digit.ActualHeight / 2), TimerPickerLayer);
        double top = Math.Clamp(centre.Y - TimerPicker.Height / 2, 0, Math.Max(0, TimerPickerLayer.ActualHeight - TimerPicker.Height));
        Canvas.SetLeft(TimerPicker, Math.Round(centre.X - TimerPicker.Width / 2));
        Canvas.SetTop(TimerPicker, Math.Round(top));
        RefreshPicker();

        if (TimerPicker.Visibility == Visibility.Visible) return;
        TimerPicker.Visibility = Visibility.Visible;
        TimerPicker.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ClockEase });
        var pop = new DoubleAnimation(0.85, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ClockEase };
        TimerPickerScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        TimerPickerScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    private void ClosePicker(bool animate)
    {
        if (_pickerPart == TimerPart.None) return;
        DigitFor(_pickerPart).Tag = null;
        _pickerPart = TimerPart.None;
        if (!animate)
        {
            TimerPicker.BeginAnimation(OpacityProperty, null);
            TimerPicker.Visibility = Visibility.Collapsed;
            return;
        }
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110));
        fade.Completed += (_, _) => { if (_pickerPart == TimerPart.None) TimerPicker.Visibility = Visibility.Collapsed; };
        TimerPicker.BeginAnimation(OpacityProperty, fade);
    }

    private static int PartMax(TimerPart part) => part == TimerPart.Hours ? 24 : 60;

    private int PartValue(TimerPart part) => part switch
    {
        TimerPart.Hours => _timerH,
        TimerPart.Minutes => _timerM,
        _ => _timerS,
    };

    private void StepPart(TimerPart part, int delta)
    {
        if (part == TimerPart.None || _timerState != TimerState.Idle) return;
        int max = PartMax(part);
        int value = ((PartValue(part) + delta) % max + max) % max;
        switch (part)
        {
            case TimerPart.Hours: _timerH = value; break;
            case TimerPart.Minutes: _timerM = value; break;
            default: _timerS = value; break;
        }
        RefreshTimerUi();
        if (part != _pickerPart) return;

        RefreshPicker();
        // Slide the numbers like a wheel: up for the next number, down for the previous one.
        TimerPickerShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(delta > 0 ? 12 : -12, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ClockEase });
    }

    private void RefreshPicker()
    {
        if (_pickerPart == TimerPart.None) return;
        int max = PartMax(_pickerPart);
        int value = PartValue(_pickerPart);
        TimerPickPrev.Content = ((value - 1 + max) % max).ToString("00");
        TimerPickCurrent.Content = value.ToString("00");
        TimerPickNext.Content = ((value + 1) % max).ToString("00");
    }

    private void TimerPickPrev_Click(object sender, RoutedEventArgs e) => StepPart(_pickerPart, -1);

    private void TimerPickNext_Click(object sender, RoutedEventArgs e) => StepPart(_pickerPart, 1);

    private void TimerPickCurrent_Click(object sender, RoutedEventArgs e) => ClosePicker(animate: true);

    /// <summary>Mouse wheel on the open picker, or over a digit, changes that number. Returns true when used.</summary>
    private bool HandleClockWheel(MouseWheelEventArgs e)
    {
        if (_view != View.Cp || _timerState != TimerState.Idle) return false;
        int delta = e.Delta > 0 ? -1 : 1;
        if (_pickerPart != TimerPart.None)
        {
            StepPart(_pickerPart, delta);
            return true;
        }
        TimerPart part = TimerHours.IsMouseOver ? TimerPart.Hours
            : TimerMinutes.IsMouseOver ? TimerPart.Minutes
            : TimerSeconds.IsMouseOver ? TimerPart.Seconds
            : TimerPart.None;
        if (part == TimerPart.None) return false;
        StepPart(part, delta);
        return true;
    }

    /// <summary>A click outside the open picker just closes it, and does not also collapse the island.</summary>
    private void ClockPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_pickerPart == TimerPart.None || IsInside(e.OriginalSource, TimerPicker) || IsInside(e.OriginalSource, TimerDigits)) return;
        ClosePicker(animate: true);
        _swallowClickUp = true;
        e.Handled = true;
    }

    private static bool IsInside(object source, DependencyObject container)
    {
        for (var node = source as DependencyObject; node != null;
             node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
        {
            if (node == container) return true;
        }
        return false;
    }

    // ---------------- Stopwatch ----------------

    private TimeSpan SwElapsed => _swAccumulated + (_swRunning ? ClockNow - _swStartedAt : TimeSpan.Zero);

    private void SwStart_Click(object sender, RoutedEventArgs e)
    {
        if (_swRunning)
        {
            // Stop: freeze the time and offer Resume / Reset.
            _swAccumulated = SwElapsed;
            _swRunning = false;
        }
        else
        {
            _swStartedAt = ClockNow;
            _swRunning = true;
        }
        RefreshStopwatchUi();
    }

    private void SwResume_Click(object sender, RoutedEventArgs e)
    {
        _swStartedAt = ClockNow;
        _swRunning = true;
        RefreshStopwatchUi();
    }

    private void SwReset_Click(object sender, RoutedEventArgs e)
    {
        _swRunning = false;
        _swAccumulated = TimeSpan.Zero;
        RefreshStopwatchUi();
    }

    private void RefreshStopwatchUi()
    {
        bool stopped = !_swRunning && _swAccumulated > TimeSpan.Zero;
        SwStartText.Text = _swRunning ? "Stop" : "Start";
        if (stopped && SwStoppedButtons.Visibility != Visibility.Visible)
        {
            SwStartButton.Visibility = Visibility.Collapsed;
            SwStoppedButtons.Visibility = Visibility.Visible;
            SpawnButton(SwResumeButton);
            SpawnButton(SwResetButton);
        }
        else if (!stopped && SwStoppedButtons.Visibility == Visibility.Visible)
        {
            SwStoppedButtons.Visibility = Visibility.Collapsed;
            SwStartButton.Visibility = Visibility.Visible;
            SpawnButton(SwStartButton);
        }
        RefreshStopwatchTime();
        UpdateClockTick();
        RefreshIdleClockTools();
    }

    /// <summary>Buttons pop into place instead of appearing at once.</summary>
    private static void SpawnButton(Button button)
    {
        if (button.RenderTransform is not ScaleTransform scale || scale.IsFrozen)
        {
            scale = new ScaleTransform();
            button.RenderTransform = scale;
            button.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 },
        });
        button.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ClockEase });
    }

    private void RefreshStopwatchTime()
    {
        string text = ShortTime(SwElapsed);
        if (SwTime.Text != text) SwTime.Text = text;
    }
}
