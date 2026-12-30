# Slipway

Slipway is a minimal launcher for Android 11 and later. Home shows your
Favorites, date and time. Use the alphabet rail to find apps and shortcuts.

| Favorites | Alphabet rail | Rail in motion |
| :---: | :---: | :---: |
| ![Home][home] | ![Previewing M][rail] | ![Full rail swipe][motion] |

[home]: docs/screenshots/home.jpg
[rail]: docs/screenshots/rail.jpg
[motion]: docs/screenshots/rail.gif

## Getting started

Select Slipway in Android’s **Settings → Apps → Default apps → Home app**.

- Tap a letter to jump to it, or drag along the rail to preview groups.
  Lift your finger to open a group.
- Tap **Search apps** to find an app or shortcut by name.
- Long-press an app or shortcut and choose **Add to favorites**.
- Hold **Settings** on the rail until the ring fills to open settings.

## Home glances

**Daily Activity** requires Android usage access. It shows today’s unlock
count and estimates how long the screen has been on and unlocked. Slipway
reads this history on your device without saving a copy.

**Notification dots** and **Now Playing** require Android notification
access. Turn on either feature in Settings, then grant access when prompted.

## Development

Install the [.NET 10 SDK][dotnet], [OpenJDK 21][jdk] and the
[Android command-line tools][tools]. Set `JAVA_HOME` to your JDK. Install
the Android tools under `~/Android/Sdk/cmdline-tools/latest/` or set
`ANDROID_HOME` to your Android SDK directory.

From the repository root, build the debug APK and start the emulator:

```sh
dotnet workload install android
./scripts/android setup-sdk
./scripts/android build
./scripts/android emulator -port 5562 -no-snapshot -gpu swiftshader
```

After Android boots, install Slipway from a second terminal:

```sh
./scripts/android install emulator-5562
```

To install on a phone, enable [USB debugging][usb] and replace `SERIAL`
with the phone’s serial number from the device list:

```sh
./scripts/android devices
./scripts/android install SERIAL
```

[dotnet]: https://dotnet.microsoft.com/download/dotnet/10.0
[jdk]: https://learn.microsoft.com/java/openjdk/download
[tools]: https://developer.android.com/studio#command-tools
[usb]: https://developer.android.com/studio/debug/dev-options
