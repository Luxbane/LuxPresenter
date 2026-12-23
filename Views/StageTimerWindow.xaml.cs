using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LuxPresenter.Services;

namespace LuxPresenter.Views;

public partial class StageTimerWindow : Window
{
    private readonly IProjectionService _projectionService;
    private static readonly Regex DigitsRegex = new(@"^[0-9]+$");

    public StageTimerWindow(IProjectionService projectionService)
    {
        InitializeComponent();
        _projectionService = projectionService;
        _projectionService.StageTimerChanged += OnStageTimerChanged;
        Closed += OnWindowClosed;

        UpdateFromState(_projectionService.State);
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _projectionService.StageTimerChanged -= OnStageTimerChanged;
    }

    private void OnStageTimerChanged(ProjectionState state)
    {
        Dispatcher.BeginInvoke(() => UpdateFromState(state));
    }

    private void OnNumericOnlyInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !DigitsRegex.IsMatch(e.Text);
    }

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out int minutes))
        {
            TxtHours.Text = "0";
            TxtMinutes.Text = minutes.ToString();
            TxtSeconds.Text = "0";
        }
    }

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        int hours = ParseNonNegative(TxtHours.Text);
        int minutes = ParseNonNegative(TxtMinutes.Text);
        int seconds = ParseNonNegative(TxtSeconds.Text);

        var duration = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
        if (duration <= TimeSpan.Zero)
        {
            MessageBox.Show(this, "Please enter a duration greater than 0 seconds.", "Stage Display Timer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _projectionService.StartStageTimer(duration);
    }

    private void OnPauseResumeClick(object sender, RoutedEventArgs e)
    {
        if (_projectionService.State.IsStageTimerPaused)
        {
            _projectionService.ResumeStageTimer();
        }
        else
        {
            _projectionService.PauseStageTimer();
        }
    }

    private void OnStopClick(object sender, RoutedEventArgs e)
    {
        _projectionService.StopStageTimer();
    }

    private static int ParseNonNegative(string? text)
    {
        if (int.TryParse(text?.Trim(), out int value) && value >= 0)
        {
            return value;
        }
        return 0;
    }

    private void UpdateFromState(ProjectionState state)
    {
        if (!state.IsStageTimerVisible)
        {
            TxtDisplay.Text = "00:00";
            TxtDisplay.ClearValue(TextBlock.ForegroundProperty);
            TxtDisplay.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            TxtStatus.Text = "Stopped (hidden on stage display)";
            BtnStart.Content = "▶ Start";
            BtnPauseResume.Content = "⏸ Pause";
            BtnPauseResume.IsEnabled = false;
            BtnStop.IsEnabled = false;
            return;
        }

        TxtDisplay.Text = StageDisplayWindow.FormatTimer(state.StageTimerRemaining);
        BtnStart.Content = "↻ Restart";
        BtnStop.IsEnabled = true;

        if (state.StageTimerRemaining <= TimeSpan.Zero)
        {
            TxtDisplay.Foreground = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
            TxtStatus.Text = "Time's up!";
            BtnPauseResume.Content = "⏸ Pause";
            BtnPauseResume.IsEnabled = false;
        }
        else if (state.IsStageTimerPaused)
        {
            TxtDisplay.Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            TxtStatus.Text = "Paused";
            BtnPauseResume.Content = "▶ Resume";
            BtnPauseResume.IsEnabled = true;
        }
        else
        {
            TxtDisplay.Foreground = state.StageTimerRemaining <= TimeSpan.FromSeconds(60)
                ? new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16))
                : new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
            TxtStatus.Text = "Running on stage display";
            BtnPauseResume.Content = "⏸ Pause";
            BtnPauseResume.IsEnabled = true;
        }
    }
}
