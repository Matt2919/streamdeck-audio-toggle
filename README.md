# Audio Output Toggle for Stream Deck

A Stream Deck key that swaps the Windows default audio output between two devices. It is made to work well with Bluetooth headphones.

## Features

- One press swaps between output 1 and output 2. The key shows which one is playing (blue for 1, violet for 2).
- Holding the key (2 seconds by default; the time is a setting) switches to an optional third "hold" output (green, with a pin). It works as an override: while it is on, headphone disconnects change nothing. A press or hold goes back to the last of output 1/2 you used. If that was the Bluetooth headphones and they are off, it goes to the other output straight away.
- Bluetooth headphones that are paired but switched off still appear in the device list.
- If you switch to Bluetooth headphones while they are off, the plugin asks Windows to connect them. It waits up to 12 seconds. If they do not connect, it shows "Not connected" and changes nothing.
- If the headphones disconnect while they are the default output (battery, out of range), the plugin switches to your other output. Windows would otherwise pick any device. This does not happen while the hold output is on.
- A badge on the key shows whether the Bluetooth device is connected.
- Devices are matched by ID and then by name, so re-paired headphones are still found.
- Optionally switches the Windows communications device too, so Discord, Teams and calls follow the key. For Discord, set its output device to "Default".

## Requirements

- Windows 10 or 11
- Stream Deck software 6.0 or later

No SDKs are needed. The build uses the C# compiler that ships with Windows (.NET Framework 4.x).

## Build and install

```powershell
.\build.ps1 -Install
```

This compiles `AudioToggle.exe`, draws the icons, copies the plugin to `%APPDATA%\Elgato\StreamDeck\Plugins` and restarts Stream Deck. Run `.\build.ps1` without `-Install` to build only.

Then drag **Toggle Audio Output** onto a key and choose the two outputs in its settings. Pick a hold output too if you want the hold action; without one, the key acts as soon as it is pressed.

## Troubleshooting

The plugin writes `plugin.log` in its installed folder.

`AudioToggle.exe` also has test modes:

| Command | What it does |
|---|---|
| `AudioToggle.exe --list \| Out-String` | Lists output devices; `*` marks the current default |
| `AudioToggle.exe --check-bt \| Out-String` | Checks that each Bluetooth output can be reconnected, without connecting it |
| `AudioToggle.exe --dump \| Out-String` | Prints every property of every output device |

## Layout

| Path | Contents |
|---|---|
| `src/Audio.cs` | Windows Core Audio interop: device list, default device, Bluetooth reconnect |
| `src/Plugin.cs` | Stream Deck connection, key logic, fallback on disconnect |
| `src/Icons.cs` | Key images and manifest icons |
| `com.local.audiotoggle.sdPlugin/` | Manifest and settings panel (`pi/index.html`) |
| `build.ps1` | Build and install script |

## License

MIT, see [LICENSE](LICENSE).
