using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Slipway.Models;
using Slipway.ViewModels;
using Button = Avalonia.Controls.Button;

namespace Slipway.Views;

public sealed class AlphabetRail : Canvas
{
    public static readonly StyledProperty<RailSlot[]> SlotsProperty = AvaloniaProperty.Register<AlphabetRail, RailSlot[]>(nameof(Slots), []);
    public static readonly StyledProperty<string?> SelectedProperty = AvaloniaProperty.Register<AlphabetRail, string?>(nameof(Selected));
    public static readonly StyledProperty<int> ArcDepthProperty = AvaloniaProperty.Register<AlphabetRail, int>(nameof(ArcDepth), 75);
    public static readonly StyledProperty<int> ArcSpreadProperty = AvaloniaProperty.Register<AlphabetRail, int>(nameof(ArcSpread), 75);
    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<AlphabetRail, IBrush?>(nameof(Ink));
    public static readonly StyledProperty<ICommand?> PreviewCommandProperty = AvaloniaProperty.Register<AlphabetRail, ICommand?>(nameof(PreviewCommand));
    public static readonly StyledProperty<ICommand?> ActivateCommandProperty = AvaloniaProperty.Register<AlphabetRail, ICommand?>(nameof(ActivateCommand));
    public static readonly StyledProperty<ICommand?> CancelCommandProperty = AvaloniaProperty.Register<AlphabetRail, ICommand?>(nameof(CancelCommand));

    public RailSlot[] Slots { get => GetValue(SlotsProperty); set => SetValue(SlotsProperty, value); }
    public string? Selected { get => GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }
    public int ArcDepth { get => GetValue(ArcDepthProperty); set => SetValue(ArcDepthProperty, value); }
    public int ArcSpread { get => GetValue(ArcSpreadProperty); set => SetValue(ArcSpreadProperty, value); }
    public IBrush? Ink { get => GetValue(InkProperty); set => SetValue(InkProperty, value); }
    public ICommand? PreviewCommand { get => GetValue(PreviewCommandProperty); set => SetValue(PreviewCommandProperty, value); }
    public ICommand? ActivateCommand { get => GetValue(ActivateCommandProperty); set => SetValue(ActivateCommandProperty, value); }
    public ICommand? CancelCommand { get => GetValue(CancelCommandProperty); set => SetValue(CancelCommandProperty, value); }

    private const int HoldMs = 500;
    private readonly TranslateTransform badgeOffset = new();
    private readonly Border badge = new() { Background = Brush.Parse("#D94960"), CornerRadius = new(50), IsHitTestVisible = false };
    private readonly TextBlock badgeText = new() { Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Avalonia.Controls.Shapes.Arc holdProgress = new() { Stroke = Brushes.White, StrokeThickness = 2, StartAngle = -90 };
    private readonly Grid holdRing = new() { Margin = new(1), IsVisible = false };
    private readonly PathIcon badgeIcon = new() { Foreground = Brushes.White, IsVisible = false };
    private readonly List<Control> glyphs = [];
    private IPointer? pointer;
    private RailBend? bend;
    private long animationStarted;
    private readonly DispatcherTimer animation = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private RailGeometry Geometry => new((float)(Parent as Control)!.Bounds.Width, (float)Bounds.Height, Slots.Length);
    internal event Action? Tick;

    public AlphabetRail()
    {
        Background = Brushes.Transparent;
        AddHandler(PointerPressedEvent, (_, e) => Begin(e), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        holdRing.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Stroke = Brushes.White, StrokeThickness = 2, Opacity = .35 });
        holdRing.Children.Add(holdProgress);
        badge.Child = new Grid { Children = { badgeText, badgeIcon, holdRing } };
        badge.RenderTransform = badgeOffset;
        SizeChanged += (_, _) => LayoutTargets();
        animation.Tick += (_, _) => Animate();
        DetachedFromVisualTree += (_, _) => Cancel();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SlotsProperty)
        {
            BuildTargets();
        }
        else if (change.Property != SelectedProperty && change.Property != InkProperty)
        {
            return;
        }

        for (var i = 0; i < Slots.Length; i++)
        {
            if (glyphs[i] is TextBlock text)
            {
                text.Foreground = Ink;
                text.FontWeight = Selected == Slots[i].Key ? FontWeight.Bold : FontWeight.Medium;
            }
            else if (glyphs[i] is PathIcon icon)
            {
                icon.Foreground = Ink;
            }
        }
    }

    private void BuildTargets()
    {
        Children.Clear();
        glyphs.Clear();
        foreach (var slot in Slots)
        {
            var button = new Button
            {
                Width = 44, MinHeight = 0, Padding = new(0), BorderThickness = new(0),
                Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Center
            };
            AutomationProperties.SetName(button, slot.Name);
            button.Click += (_, _) => Invoke(ActivateCommand, slot.Key);
            Children.Add(button);
            // Button templates clip their content. Animate siblings, not the fixed touch targets.
            Control glyph = slot.Icon is { } icon
                ? new PathIcon { Data = icon, Width = 14, Height = 14 }
                : new TextBlock { Text = slot.Glyph, Width = 32, Height = 20, LineHeight = 20, FontSize = 14, TextAlignment = TextAlignment.Center };
            glyph.IsHitTestVisible = false;
            glyph.RenderTransform = new TranslateTransform();
            glyphs.Add(glyph);
        }
        Children.AddRange(glyphs);
        Children.Add(badge);
        Finish();
        LayoutTargets();
    }

    private static void Invoke(ICommand? command, string? key = null)
    {
        if (command?.CanExecute(key) == true)
        {
            command.Execute(key);
        }
    }

    private void Begin(PointerPressedEventArgs e)
    {
        var p = e.GetPosition(Parent as Control);
        if (pointer is not null || Slots.Length == 0 || !Geometry.Contains((float)p.X, (float)p.Y))
        {
            return;
        }

        pointer = e.Pointer;
        pointer.Capture(this);
        bend = null;
        Move(p);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (pointer == e.Pointer)
        {
            Move(e.GetPosition(Parent as Control));
        }
    }

    private void Move(Point point)
    {
        var previous = bend?.Index;
        var next = Geometry.Bend((float)point.X, (float)point.Y, ArcDepth, ArcSpread);
        bend = next;
        Position(1);
        if (previous == next.Index)
        {
            return;
        }

        animation.Stop();
        var slot = Slots[next.Index];
        holdRing.IsVisible = slot.Gesture == RailGesture.Hold;
        if (slot.Gesture == RailGesture.Hold)
        {
            Tick?.Invoke();
            holdProgress.SweepAngle = 0;
            StartAnimation();
        }
        else if (slot.Gesture == RailGesture.Preview)
        {
            Tick?.Invoke();
            Invoke(PreviewCommand, slot.Key);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (pointer != e.Pointer || bend is null)
        {
            return;
        }

        Move(e.GetPosition(Parent as Control));
        var slot = Slots[bend.Value.Index];
        if (slot.Gesture == RailGesture.Hold)
        {
            FinishHold(slot.Key);
            return;
        }

        pointer = null;
        e.Pointer.Capture(null);
        StartAnimation();
        Invoke(ActivateCommand, slot.Key);
    }

    private void StartAnimation()
    {
        animationStarted = Environment.TickCount64;
        animation.Start();
    }

    private void Animate()
    {
        var elapsed = Environment.TickCount64 - animationStarted;
        if (pointer is not null && bend is { } active)
        {
            holdProgress.SweepAngle = 360d * elapsed / HoldMs;
            if (elapsed >= HoldMs)
            {
                FinishHold(Slots[active.Index].Key);
            }
            return;
        }

        // Keep the selected letter still for 150 ms before the rail straightens.
        if (elapsed >= 280)
        {
            Finish();
            return;
        }
        var remaining = Math.Min(1, (280 - elapsed) / 130f);
        Position(remaining * remaining);
    }

    private void FinishHold(string key)
    {
        var completed = Environment.TickCount64 - animationStarted >= HoldMs;
        Cancel();
        if (completed)
        {
            Invoke(ActivateCommand, key);
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (pointer is not null)
        {
            Cancel();
        }
    }

    internal void Cancel()
    {
        var dragging = pointer is not null;
        Finish();
        if (dragging)
        {
            Invoke(CancelCommand);
        }
    }

    private void Finish()
    {
        animation.Stop();
        holdRing.IsVisible = false;
        var captured = pointer;
        pointer = null;
        captured?.Capture(null);
        bend = null;
        Position(0);
    }

    private void LayoutTargets()
    {
        if (Slots.Length == 0 || Parent is not Control || Bounds.Height == 0)
        {
            return;
        }

        var rail = Geometry;
        var height = rail.Center(1) - rail.Center(0);
        for (var i = 0; i < Slots.Length; i++)
        {
            var y = rail.Center(i);
            var button = (Button)Children[i];
            button.Height = height;
            SetTop(button, y - height / 2);
            SetLeft(button, Bounds.Width - 54);
            var glyph = glyphs[i];
            SetTop(glyph, y - glyph.Height / 2);
            SetLeft(glyph, Bounds.Width - 32 - glyph.Width / 2);
        }
    }

    private void Position(float weight)
    {
        if (Slots.Length == 0 || Parent is not Control parent || Bounds.Height == 0)
        {
            return;
        }

        var rail = Geometry;
        for (var i = 0; i < glyphs.Count; i++)
        {
            var transform = (TranslateTransform)glyphs[i].RenderTransform!;
            transform.X = (bend?.Offset(rail.Center(i)) ?? 0) * weight;
        }
        badge.IsVisible = weight == 1 && bend is { } b && Slots[b.Index].Gesture != RailGesture.Tap;
        if (badge.IsVisible && bend is { } active)
        {
            badge.Width = badge.Height = 2 * active.Radius;
            var slot = Slots[active.Index];
            badgeIcon.IsVisible = slot.Icon is not null;
            if (slot.Icon is { } icon)
            {
                badgeIcon.Data = icon;
                badgeIcon.Width = badgeIcon.Height = active.Radius * 1.1;
            }
            badgeText.Text = slot.Glyph;
            badgeText.FontSize = active.Radius * 1.28;
            badgeOffset.X = active.BadgeX - active.Radius - parent.Bounds.Width + Bounds.Width;
            badgeOffset.Y = active.BadgeY - active.Radius;
        }
    }
}
