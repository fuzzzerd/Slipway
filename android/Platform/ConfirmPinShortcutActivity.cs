using Android.Content;
using Android.Content.PM;
using Android.Util;

namespace Slipway.Platform;

// Android stores accepted pins; the catalog discovers them on refresh.
[Activity(Name = "crc641faaffec933aab4c.ConfirmPinShortcutActivity", Label = "Slipway", Exported = true,
    Theme = "@android:style/Theme.Material.Dialog.Alert")]
[IntentFilter([LauncherApps.ActionConfirmPinShortcut], Categories = [Intent.CategoryDefault])]
public sealed class ConfirmPinShortcutActivity : Activity
{
    private LauncherApps.PinItemRequest? pinRequest;
    private AlertDialog? confirmation;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        if (Intent is not { Action: LauncherApps.ActionConfirmPinShortcut } intent)
        {
            Finish();
            return;
        }

        pinRequest = ((SlipwayApplication)Application!).Apps.GetPinItemRequest(intent);
        if (pinRequest is not { IsValid: true, RequestType: PinItemRequestType.Shortcut })
        {
            Finish();
            return;
        }

        using var shortcut = pinRequest.ShortcutInfo;
        if (shortcut?.ShortLabel is not { } label)
        {
            Finish();
            return;
        }

        using var builder = new AlertDialog.Builder(this);
        builder.SetTitle("Add shortcut to Slipway?");
        builder.SetMessage(label);
        builder.SetPositiveButton("Add", (_, _) => AcceptPinRequest());
        builder.SetNegativeButton("Cancel", (_, _) => Finish());
        confirmation = builder.Create() ?? throw new InvalidOperationException("Could not create the shortcut confirmation dialog.");

        confirmation.CancelEvent += (_, _) => Finish();
        confirmation.Show();
    }

    private void AcceptPinRequest()
    {
        var accepted = false;
        try
        {
            // The request can expire while the confirmation is open.
            accepted = pinRequest is { IsValid: true } request && request.Accept();
        }
        catch (Java.Lang.RuntimeException exception) when (exception is Java.Lang.SecurityException or Java.Lang.IllegalStateException)
        {
            Log.Warn(nameof(ConfirmPinShortcutActivity), $"Android rejected the shortcut pin request: {exception.Message}");
        }

        if (!accepted)
        {
            Toast.MakeText(this, "Android couldn’t add this shortcut.", ToastLength.Short)?.Show();
        }

        Finish();
    }

    protected override void OnDestroy()
    {
        confirmation?.Dismiss();
        confirmation?.Dispose();
        pinRequest?.Dispose();
        base.OnDestroy();
    }
}
