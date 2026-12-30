using Android.Content;
using Android.Content.Res;
using Android.OS;
using Android.Views;
using Avalonia.Android;
using Avalonia.Controls;
using Avalonia.Media;

namespace Slipway.Platform;

public abstract class LauncherActivity : AvaloniaActivity
{
    private readonly object host = new();
    private protected Launcher App => ((SlipwayApplication)Application!).Launcher;
    private protected UserControl Root { get; private set; } = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Root = CreateView(savedInstanceState);
        // Subpixel rendering leaves colored edges on the transparent wallpaper surface.
        TextOptions.SetTextRenderingMode(Root, TextRenderingMode.Antialias);
        Content = Root;
    }

    private protected abstract UserControl CreateView(Bundle? savedInstanceState);
    private protected abstract void Activate(object token);
    private protected abstract void Deactivate();
    private protected abstract void ApplyTheme();
    private protected abstract void Back();

    protected override void OnResume()
    {
        base.OnResume();
        Activate(host);
        BackRequested += HandleBack;
        App.UpdateVisibility();
        Root.IsHitTestVisible = true;
        ApplyTheme();
    }

    protected override void OnPause()
    {
        Root.IsHitTestVisible = false;
        BackRequested -= HandleBack;
        Deactivate();
        App.Pause(host);
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        Root.DataContext = null;
        base.OnDestroy();
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        App.ConfigurationChanged();
    }

    private void HandleBack(object? sender, AndroidBackRequestedEventArgs e)
    {
        e.Handled = true;
        Back();
    }

    private protected void Tick() => App.AndroidSystem.Feedback.Tick(Window!.DecorView, App.Settings);

    private protected void SetLightBars(bool light)
    {
        const int bars = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars);
        Window?.InsetsController?.SetSystemBarsAppearance(light ? bars : 0, bars);
    }

    private protected bool TryOpen(Intent intent)
    {
        try
        {
            StartActivity(intent);
            return true;
        }
        catch (Exception error) when (error is ActivityNotFoundException or Java.Lang.SecurityException)
        {
            return false;
        }
    }
}
