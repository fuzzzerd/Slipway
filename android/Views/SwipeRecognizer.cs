using Avalonia;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;

namespace Slipway.Views;

[Flags]
public enum SwipeDirection
{
    None = 0,
    Up = 1,
    Down = 2,
    Left = 4,
    Right = 8
}

/// <summary>
/// Recognizes one deliberate swipe per press on the element it is attached to. The host opts in with
/// <see cref="Directions"/> and handles <see cref="Swiped"/>.
/// </summary>
/// <remarks>
/// A recognized swipe claims the pointer, so recognizers on ancestors do not act on the same gesture.
/// A ScrollViewer's own recognizer sits deeper and claims scrolling first, which leaves swipes
/// available only where its content cannot scroll further in that direction. Avalonia's built-in
/// SwipeGestureRecognizer reports continuous paging deltas from the first few pixels of movement
/// and cannot express this single-flick gesture.
/// </remarks>
public sealed class SwipeRecognizer : GestureRecognizer
{
    // Travel in DIPs. A swipe commits to a direction after Lock. Drifting Perpendicular along the
    // other axis or coming back Lock past the start cancels it. It fires once travel in the committed
    // direction passes Fire while exceeding Dominance times the travel along the other axis.
    private const double Lock = 10;
    private const double Perpendicular = 40;
    private const double Fire = 64;
    private const double Dominance = 2;

    public static readonly StyledProperty<SwipeDirection> DirectionsProperty =
        AvaloniaProperty.Register<SwipeRecognizer, SwipeDirection>(nameof(Directions));
    public static readonly StyledProperty<bool> IsEnabledProperty =
        AvaloniaProperty.Register<SwipeRecognizer, bool>(nameof(IsEnabled), true);

    /// <summary>Gets or sets the directions a swipe may take.</summary>
    public SwipeDirection Directions { get => GetValue(DirectionsProperty); set => SetValue(DirectionsProperty, value); }

    /// <summary>Gets or sets whether presses start a swipe. Bind this to the state of the host.</summary>
    public bool IsEnabled { get => GetValue(IsEnabledProperty); set => SetValue(IsEnabledProperty, value); }

    /// <summary>Raised once per swipe, after the recognizer has claimed the pointer.</summary>
    public event Action<SwipeDirection>? Swiped;

    private IPointer? pointer;
    private Point origin;
    private SwipeDirection locked;
    private bool fired;

    protected override void PointerPressed(PointerPressedEventArgs e)
    {
        // Follow the latest press. Moves and releases from any other pointer are ignored.
        var point = e.GetCurrentPoint(null);
        if (IsEnabled && e.Pointer.Type is PointerType.Touch or PointerType.Pen && point.Properties.IsLeftButtonPressed)
        {
            pointer = e.Pointer;
            origin = point.Position;
            locked = SwipeDirection.None;
            fired = false;
        }
    }

    protected override void PointerMoved(PointerEventArgs e)
    {
        if (e.Pointer != pointer || fired)
        {
            return;
        }

        var delta = e.GetPosition(null) - origin;
        if (locked == SwipeDirection.None)
        {
            // Vertical first, so equal travel on both axes commits to the axis Home uses.
            if (!Commit(delta.Y, SwipeDirection.Down, SwipeDirection.Up)
                || locked == SwipeDirection.None && !Commit(delta.X, SwipeDirection.Right, SwipeDirection.Left))
            {
                Reset();
                return;
            }

            if (locked == SwipeDirection.None)
            {
                return;
            }
        }

        var vertical = locked is SwipeDirection.Up or SwipeDirection.Down;
        var forward = (vertical ? delta.Y : delta.X) * (locked is SwipeDirection.Down or SwipeDirection.Right ? 1 : -1);
        var sideways = Math.Abs(vertical ? delta.X : delta.Y);
        if (forward > Fire && forward > Dominance * sideways)
        {
            fired = true;
            Capture(e.Pointer);
            e.Handled = true;
            Swiped?.Invoke(locked);
        }
        else if (sideways > Perpendicular || forward <= -Lock)
        {
            Reset();
        }
    }

    protected override void PointerReleased(PointerReleasedEventArgs e)
    {
        if (e.Pointer == pointer)
        {
            Reset();
        }
    }

    protected override void PointerCaptureLost(IPointer lost)
    {
        if (lost == pointer)
        {
            Reset();
        }
    }

    /// <summary>Ends any swipe in progress, for when the host stops accepting input.</summary>
    public void Cancel() => Reset();

    // Before a lock, travel along an axis that accepts swipes either commits to an accepted direction
    // or cancels for heading the other way. Travel along an axis nobody swipes on is tolerated up to
    // Perpendicular. Returns false when the swipe is cancelled.
    private bool Commit(double travel, SwipeDirection positive, SwipeDirection negative)
    {
        if ((Directions & (positive | negative)) == 0)
        {
            return Math.Abs(travel) <= Perpendicular;
        }

        if (Math.Abs(travel) < Lock)
        {
            return true;
        }

        var toward = travel >= 0 ? positive : negative;
        if ((Directions & toward) == 0)
        {
            return false;
        }

        locked = toward;
        return true;
    }

    private void Reset()
    {
        pointer = null;
        locked = SwipeDirection.None;
        fired = false;
    }
}
