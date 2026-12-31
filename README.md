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
- Swipe up on Home to open the app list from its first group. The gesture
  works when Favorites fit on screen or you have scrolled to their end. Turn
  it off in Settings.
- Tap **Search apps** to find an app or shortcut by name.
- Long-press an app or shortcut and choose **Add to favorites**. To leave the
  list empty without the prompt to add one, turn on **Suppress favorite
  instructions when empty** in Settings.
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

Debug builds install as **Slipway Debug** (`org.slipway.launcher.debug`), next to
the release app, so you can keep a release as your launcher while testing a local
build. Every local build signs with the debug key committed at
`android/keystores/debug.keystore`, so builds from different machines update each
other on a device. The key is safe to commit because it only has to match; it must
never sign a published build.

Debug builds JIT-compile managed code and Release builds AOT-compile it, so judge
scrolling and animation performance on a Release build. A local Release build uses
the same application id as a published release but a different signing key, so it
cannot install over one; uninstall the release first:

```sh
dotnet build android/Slipway.Android.csproj -c Release \
  -p:AndroidSdkDirectory="${ANDROID_HOME:-$HOME/Android/Sdk}" -p:JavaSdkDirectory="$JAVA_HOME"
```

Hot reload (`dotnet watch`) relies on the Mono interpreter, which debug builds
no longer use. To try it, override the setting locally with
`-p:AndroidUseInterpreter=true`.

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

### Releases

Slipway takes its version from git tags with [MinVer][minver]. Publish a
GitHub release for a `vX.Y.Z` tag, such as `v0.1.0`, and the workflow builds a
Release APK and attaches it to the release. Builds between tags are
pre-releases, such as `0.1.1-alpha.0.3`.

[dotnet]: https://dotnet.microsoft.com/download/dotnet/10.0
[jdk]: https://learn.microsoft.com/java/openjdk/download
[minver]: https://github.com/adamralph/minver
[tools]: https://developer.android.com/studio#command-tools
[usb]: https://developer.android.com/studio/debug/dev-options
