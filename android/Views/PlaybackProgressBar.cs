using Avalonia.Controls;
using Avalonia.Threading;
using Slipway.Models;
using ProgressBar = Avalonia.Controls.ProgressBar;

namespace Slipway.Views;

public sealed class PlaybackProgressBar : ProgressBar
{
    protected override Type StyleKeyOverride => typeof(ProgressBar);
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public PlaybackProgressBar()
    {
        timer.Tick += (_, _) => UpdatePosition();
        DataContextChanged += (_, _) => UpdatePosition();
        AttachedToVisualTree += (_, _) => UpdatePosition();
        DetachedFromVisualTree += (_, _) => timer.Stop();
        PropertyChanged += (_, change) =>
        {
            if (change.Property == IsVisibleProperty)
            {
                UpdatePosition();
            }
        };
    }

    private void UpdatePosition()
    {
        if (!IsVisible || TopLevel.GetTopLevel(this) is null || DataContext is not PlaybackProgress sample)
        {
            timer.Stop();
            return;
        }
        var elapsed = Environment.TickCount64 - sample.SampledAtMs;
        Value = Math.Clamp((sample.PositionMs + elapsed * sample.Speed) / sample.DurationMs, 0, 1);
        timer.IsEnabled = sample.Speed > 0 && Value < 1;
    }
}
