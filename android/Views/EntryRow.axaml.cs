using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Slipway.ViewModels;

namespace Slipway.Views;

public partial class EntryRow : UserControl
{
    public static readonly StyledProperty<ICommand?> TapCommandProperty = AvaloniaProperty.Register<EntryRow, ICommand?>(nameof(TapCommand));
    public static readonly StyledProperty<ICommand?> HoldCommandProperty = AvaloniaProperty.Register<EntryRow, ICommand?>(nameof(HoldCommand));
    public ICommand? TapCommand { get => GetValue(TapCommandProperty); set => SetValue(TapCommandProperty, value); }
    public ICommand? HoldCommand { get => GetValue(HoldCommandProperty); set => SetValue(HoldCommandProperty, value); }

    public EntryRow()
    {
        InitializeComponent();
        SetValue(IsHoldingEnabledProperty, true);
        Loaded += (_, _) => LoadVisibleIcon();
        EffectiveViewportChanged += (_, e) =>
        {
            if (e.EffectiveViewport.Intersects(new Rect(Bounds.Size)))
            {
                LoadVisibleIcon();
            }
        };
        DataContextChanged += (_, _) => LoadVisibleIcon();
        Tapped += (_, _) => Invoke(TapCommand);
        Holding += (_, e) =>
        {
            if (e.HoldingState == HoldingState.Started)
            {
                Invoke(HoldCommand);
            }
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !Focusable)
        {
            return;
        }

        if (e.Key == Key.Apps || (e.Key == Key.F10 && e.KeyModifiers == KeyModifiers.Shift))
        {
            Invoke(HoldCommand);
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            Invoke(TapCommand);
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void Invoke(ICommand? command)
    {
        if (DataContext is EntryRowModel { Entry: { } entry } && command?.CanExecute(entry) == true)
        {
            command.Execute(entry);
        }
    }

    private async void LoadVisibleIcon()
    {
        if (IsLoaded && IsEffectivelyVisible && DataContext is EntryRowModel row)
        {
            await row.LoadIconAsync();
        }
    }
}
