using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Slipway.ViewModels;

namespace Slipway.Views;

public partial class HomeView : UserControl
{
    private Vector origin;
    private Vector favorites;
    private HomeState previous = new();
    private Point? swipe;
    private string? actionEntryId;
    internal event Action? SwipeDown;
    internal event Action? Tick;

    public HomeView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) =>
        {
            var host = TopLevel.GetTopLevel(this)!;
            host.Background = Brushes.Transparent;
            host.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        };
        Rail.Tick += () => Tick?.Invoke();
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            var point = e.GetPosition(this);
            swipe = !SearchBox.IsVisible && Scroller.Offset.Y <= 0 && point.X < Bounds.Width - Rail.Width ? point : null;
        }, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (swipe is not { } start)
            {
                return;
            }

            var delta = e.GetPosition(this) - start;
            if (delta.Y > 64 && delta.Y > Math.Abs(delta.X) * 2)
            {
                swipe = null;
                SwipeDown?.Invoke();
            }
            else if (delta.Y < -10 || Math.Abs(delta.X) > 40)
            {
                swipe = null;
            }
        }, RoutingStrategies.Tunnel);
    }

    private void ActionsChanged(object? sender, EventArgs e)
    {
        var menu = (ScrollViewer)sender!;
        var previousId = actionEntryId;
        actionEntryId = (menu.DataContext as EntryActions)?.Id;
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsLoaded || !IsHitTestVisible || DataContext is not HomeViewModel model)
            {
                return;
            }

            if (model.Actions is not null)
            {
                menu.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault()?.Focus();
            }
            else if (previousId is not null)
            {
                Entries.GetRealizedContainers().FirstOrDefault(container =>
                    container.DataContext is EntryRowModel row && row.Entry?.Id == previousId)?.Focus();
            }
        }, DispatcherPriority.Loaded);
    }

    private void ViewportChanged(object? sender, EventArgs e)
    {
        if (Scroller.DataContext is not HomeState next)
        {
            return;
        }

        var before = previous;
        previous = next;
        var offset = Scroller.Offset;
        if (before.IsHome && !next.IsHome)
        {
            favorites = offset;
        }

        if (before.Preview is null && next.Preview is not null)
        {
            origin = offset;
        }

        if (next.Preview is null)
        {
            Entries.Clip = null;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (!this.IsAttachedToVisualTree() || !ReferenceEquals(Scroller.DataContext, next))
            {
                return;
            }

            if (next.Searching && !before.Searching)
            {
                SearchBox.Focus();
            }

            var sameDestination = next.Destination == before.Destination && next.Query == before.Query;
            Scroller.Offset = next switch
            {
                _ when sameDestination && next.Preview == before.Preview => offset,
                { Preview: null } when sameDestination && before.Preview != next.Selected => origin,
                { IsHome: true } => favorites,
                { Searching: true } => default,
                _ => GroupOffset(next)
            };
        }, DispatcherPriority.Loaded);
    }

    private Vector GroupOffset(HomeState state)
    {
        const double rowHeight = 62;
        var index = state.Rows.TakeWhile(row => row.Group != state.Selected).Count();
        var top = index * rowHeight;
        var end = index + 1;
        while (end < state.Rows.Count && state.Rows[end].Group is null)
        {
            end++;
        }

        var height = (end - index) * rowHeight;
        if (state.Preview is not null)
        {
            Entries.Clip = new RectangleGeometry(new Rect(0, top, Entries.Bounds.Width, height));
        }

        var inset = Math.Max(0, (Scroller.Viewport.Height - height) / 2);
        return new Vector(0, Math.Max(0, top - inset));
    }

    internal void CancelGesture() => Rail.Cancel();
}
