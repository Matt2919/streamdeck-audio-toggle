# Audio Output Toggle for Stream Deck

A Stream Deck key that switches the Windows default audio output between two devices with one press. It is built to handle Bluetooth headphones well, so it copes with headphones that are switched off, out of range or re-paired.

An optional third "hold" output is also available. Hold the key for a set time to switch to it. While it is on, it works as an override and ignores headphone disconnects.

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [Install](#install)
- [Set up a key](#set-up-a-key)
- [Using the key](#using-the-key)
- [What the key shows](#what-the-key-shows)
- [Bluetooth headphones](#bluetooth-headphones)
- [Discord, Teams and calls](#discord-teams-and-calls)
- [Troubleshooting](#troubleshooting)
- [Update or uninstall](#update-or-uninstall)
- [How it works](#how-it-works)
- [Limitations](#limitations)
- [Repository layout](#repository-layout)
- [License](#license)

## Features

- **Press to swap:** One press switches between output 1 and output 2.
- **Hold for a third output:** Holding the key switches to an optional hold output. The hold time is a setting (2 seconds by default).
- **Reconnects headphones:** If you switch to Bluetooth headphones while they are off, the plugin asks Windows to connect them first.
- **Handles disconnects:** If the headphones disconnect while you are using them, the plugin moves the sound to your other output. Windows would otherwise pick any device, for example a monitor's speakers.
- **Survives re-pairing:** Devices are found by ID first and then by name, so headphones that you unpair and pair again still work.
- **Shows the state:** The key shows which output is playing and whether the Bluetooth headphones are connected.
- **Moves calls too:** Discord, Teams and other call apps can follow the key.
- **No extra software:** The plugin is one small Windows program. It is built with the C# compiler that ships with Windows.

## Requirements

- Windows 10 or Windows 11
- Stream Deck software 6.0 or later
- An Elgato Stream Deck, or the Stream Deck Mobile app

No SDK, Node.js or Visual Studio is needed. The build uses `csc.exe` from .NET Framework 4.x, which is part of Windows.

## Install

1. Download or clone this repository.

   ```powershell
   git clone https://github.com/Matt2919/streamdeck-audio-toggle.git
   cd streamdeck-audio-toggle
   ```

2. Build and install the plugin.

   ```powershell
   .\build.ps1 -Install
   ```

The script does four things:

1. It compiles `AudioToggle.exe` from the files in `src`.
2. It draws the plugin icons into `com.local.audiotoggle.sdPlugin\images`.
3. It closes Stream Deck and copies the plugin to `%APPDATA%\Elgato\StreamDeck\Plugins\com.local.audiotoggle.sdPlugin`.
4. It starts Stream Deck again.

Stream Deck is closed for a few seconds during the install. Your existing keys and their settings are kept.

To build without installing, run `.\build.ps1` on its own.

If PowerShell refuses to run the script, allow local scripts for your user account first:

```powershell
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
```

## Set up a key

1. In Stream Deck, find the **Audio Output Toggle** category in the action list.
2. Drag **Toggle Audio Output** onto a key.
3. Click the key to open its settings below the key grid.
4. Choose **Output 1** and **Output 2**.
5. Optionally choose a **Hold output** and change the **Hold time**.

### Settings

| Setting | What it does | Default |
|---|---|---|
| Output 1 | First output. Shown in blue on the key. | None |
| Key label 1 | Text shown on the key while output 1 is playing. Leave it empty to use the device name. | Device name |
| Output 2 | Second output. Shown in violet on the key. | None |
| Key label 2 | Text shown on the key while output 2 is playing. | Device name |
| Hold output | Third output, used when the key is held. Shown in green with a pin. Choose "None" to turn the hold action off. | None |
| Key label 3 | Text shown on the key while the hold output is playing. | Device name |
| Hold time | How long the key must be held to switch to the hold output. From 0.5 to 10 seconds. | 2 seconds |
| Connect the headphones when I switch to them while they're off | Asks Windows to connect Bluetooth headphones that are off before switching to them. | On |
| Switch to the other output when the headphones disconnect | Moves the sound to your other output when the current one disconnects. This does not happen while the hold output is on. | On |
| Switch Discord, Teams and calls too | Also changes the Windows communications device. See [Discord, Teams and calls](#discord-teams-and-calls). | On |
| Show the output name on the key | Shows the key label. Turn it off to use your own Stream Deck title, or no title. | On |
| Refresh device list | Reads the device list again, for example after you plug something in. | |

### The device list

The device lists show every output Windows knows about, in two groups:

- **Available:** Devices that can play sound now.
- **Off or unplugged:** Paired Bluetooth devices that are off, unplugged wired devices and devices that are disabled in Windows.

Each entry can carry tags in brackets:

| Tag | Meaning |
|---|---|
| Bluetooth | A Bluetooth device. |
| Bluetooth hands-free | The call version of a Bluetooth headset. See [Hands-free entries](#hands-free-entries). |
| off | A paired Bluetooth device that is not connected. |
| unplugged | A wired device that is not plugged in. |
| disabled | Disabled in the Windows sound settings. It cannot be used until you enable it there. |
| current | The current Windows default output. |

If a saved device no longer exists, it is listed as "(not found)" and stays selected. The plugin keeps it until you pick another device. If the device comes back, for example after you pair the headphones again, the key works again without any change.

The list updates on its own when devices connect or disconnect while the settings are open.

## Using the key

### Without a hold output

A press switches between output 1 and output 2. The key reacts as soon as it is pressed.

### With a hold output

- **Press and release:** Switches between output 1 and output 2. The switch happens when you release the key, because the plugin must first tell a press from a hold.
- **Hold:** Switches to the hold output as soon as the hold time is reached. You do not need to release the key first.
- **Press or hold while the hold output is on:** Leaves the hold output and goes back to the last of output 1 and output 2 that you used.

The hold output works as an override:

- While it is on, a headphone disconnect changes nothing.
- When you leave it, the plugin goes back to the last output you used. If that was the Bluetooth headphones and they are now off, it goes to the other output at once. It does not try to connect the headphones in this case.
- If neither output 1 nor output 2 can play sound when you leave, the plugin tries the last one you used. If that is Bluetooth headphones and the connect setting is on, it tries to connect them.

The plugin remembers which output to go back to, even if Stream Deck or Windows restarts while the hold output is on.

| Current output | Press | Hold |
|---|---|---|
| Output 1 | Output 2 | Hold output |
| Output 2 | Output 1 | Hold output |
| Hold output | Last of output 1 and 2 used | Last of output 1 and 2 used |
| Any other device | Output 1, or output 2 if output 1 cannot play sound | Hold output |

### In a multi-action

The key also works inside a Stream Deck multi-action. A multi-action cannot be held, so the key always acts as a press there.

## What the key shows

The key image shows the output that is playing, and the title shows its label.

| Key | Meaning |
|---|---|
| Blue icon | Output 1 is playing. |
| Violet icon | Output 2 is playing. |
| Green icon with a pin | The hold output is playing. Headphone disconnects are ignored. |
| Grey icon, "Other" | Windows is using a device that is not set on this key. |
| Grey gear, "Set up" | No outputs are chosen yet. |
| Orange icon, "Connecting" | The plugin is connecting the Bluetooth headphones. |
| Red warning icon | Something failed. The title says what. See [Messages on the key](#messages-on-the-key). |

The icon matches the device type: headphones, speakers or a monitor.

If any of the outputs is Bluetooth, a small badge in the top right corner shows its state:

| Badge | Meaning |
|---|---|
| Blue Bluetooth badge | The headphones are connected. |
| Grey badge with a red line | The headphones are off or out of range. |
| Orange badge | The headphones are being connected. |

Device names longer than 11 characters are shortened on the key. Use the key label settings for a shorter name.

### Messages on the key

When something fails, Stream Deck shows its warning triangle, and the key shows a message for about 2.5 seconds. The default output does not change.

| Message | Meaning | What to do |
|---|---|---|
| Not connected | The Bluetooth headphones did not connect within 12 seconds, or the connect setting is off. | Turn the headphones on, or connect them in Windows, then press again. |
| Unplugged | The wired device is not plugged in. | Plug it in. |
| Disabled | The device is disabled in Windows. | Enable it in Settings > System > Sound > All sound devices. |
| Not found | The saved device no longer exists in Windows. | Pair or plug in the device again, or pick it again in the key settings. |
| Pick outputs | No outputs are chosen. | Choose output 1 and output 2. |
| Pick output 1 / Pick output 2 | The output to switch to is not chosen. | Choose it in the key settings. |
| Error | Windows refused the change. | Check `plugin.log`. See [Troubleshooting](#troubleshooting). |

## Bluetooth headphones

### Switching to headphones that are off

Paired headphones that are off still appear in the device list, so they can be chosen at any time. When the key switches to them, the plugin does the following:

1. It asks Windows to connect them. This is the same request as the **Connect** button in Settings > Bluetooth & devices.
2. It waits up to 12 seconds for them to connect. The key shows "Connecting".
3. It waits a short moment for the audio to settle, then makes them the default output.

If they do not connect in time, the key shows "Not connected" and the output does not change. Turn off **Connect the headphones when I switch to them while they're off** to skip the connect attempt.

### When the headphones disconnect

When headphones that are the default output disconnect, Windows picks another output on its own. That can be any device, such as a monitor or a virtual device. The plugin sees this and moves the sound to your other output (output 1 or output 2) instead.

This only happens when all of the following are true:

- The device that disconnected was output 1 or output 2, and it was the default output.
- The other output can play sound.
- **Switch to the other output when the headphones disconnect** is on.
- The hold output is not on.

The same applies to a wired device that is unplugged.

### Re-paired headphones

Windows gives headphones a new device ID when you unpair and pair them again. The plugin then finds them by name and saves the new ID, so the key keeps working.

### Hands-free entries

Some Bluetooth headsets appear twice in Windows: once as headphones (stereo) and once as a hands-free headset (for calls). The hands-free version has much lower sound quality. The device list marks it as "Bluetooth hands-free", and the settings show a warning if you choose it. Choose the stereo entry for music, games and videos.

## Discord, Teams and calls

Windows has three default output roles: one for apps, one for media and one for communications. When their output is set to Default, Discord, Teams and most call apps use the communications role.

**Switch Discord, Teams and calls too** is on by default. With it on, the key moves all three roles together.

For Discord to follow the key:

1. Open Discord > User Settings > Voice & Video.
2. Set **Output Device** to **Default**.
3. Keep **Switch Discord, Teams and calls too** on in the key settings.

If Discord's output is set to a specific device, the plugin cannot change it.

**Microphone tip:** Do not use the Bluetooth headphones' microphone as Discord's input device. When an app uses that microphone, Windows switches the headphones to hands-free mode. All sound then has phone-call quality until the app stops using it. Use a separate microphone where you can.

## Troubleshooting

### Common problems

| Problem | Cause and fix |
|---|---|
| Discord does not switch | **Switch Discord, Teams and calls too** is off, or Discord's output device is not set to **Default**. See [Discord, Teams and calls](#discord-teams-and-calls). |
| The key shows "Other" | Windows is using a device that is not set on this key. This happens if you change the output in Windows or in another app. Press the key to go back to output 1. |
| The headphones sound like a phone call | A hands-free entry is chosen, or an app is using the headphones' microphone. See [Hands-free entries](#hands-free-entries). |
| The headphones never connect | Some Bluetooth drivers do not support the connect request. Connect the headphones in Windows first, then press the key. Run `--check-bt` (below) to test the driver. |
| The key does nothing | Check that the plugin is running: `AudioToggle.exe` should appear in Task Manager. If not, reinstall with `.\build.ps1 -Install` and check `plugin.log`. |
| A device is missing from the list | Click **Refresh device list**. Devices that Windows lists as "not present" are hidden, except Bluetooth devices. |

### Log file

The plugin writes a log to:

```
%APPDATA%\Elgato\StreamDeck\Plugins\com.local.audiotoggle.sdPlugin\plugin.log
```

The log records each switch, connect attempt, automatic switch and error. The plugin starts a new log when the file is larger than 512 KB.

### Test commands

`AudioToggle.exe` has test modes that do not need Stream Deck. Run them from the installed plugin folder. The `| Out-String` part is needed for PowerShell to show the output.

```powershell
cd "$env:APPDATA\Elgato\StreamDeck\Plugins\com.local.audiotoggle.sdPlugin"
.\AudioToggle.exe --list | Out-String
```

| Command | What it does |
|---|---|
| `--list` | Lists the output devices with their state. `*` marks the current default. |
| `--check-bt` | Checks that each Bluetooth output can receive a connect request. It does not connect anything. |
| `--dump` | Prints every property of every output device. Useful for unusual drivers. |

## Update or uninstall

**Update:** Pull the latest changes and install again. Your keys and settings are kept.

```powershell
git pull
.\build.ps1 -Install
```

**Uninstall:** Remove the plugin in Stream Deck under Preferences > Plugins. To remove it by hand, close Stream Deck and delete this folder:

```
%APPDATA%\Elgato\StreamDeck\Plugins\com.local.audiotoggle.sdPlugin
```

## How it works

The plugin is a single C# program, `AudioToggle.exe`. Stream Deck starts it and talks to it over a local WebSocket, using version 2 of the Stream Deck SDK.

- **Device list and default output:** Windows Core Audio (`IMMDeviceEnumerator`) lists the output devices and reports the default output.
- **Switching:** The plugin calls `IPolicyConfig::SetDefaultEndpoint`, the same interface the Windows Sound control panel uses. It sets the console and multimedia roles, and the communications role if that setting is on.
- **Bluetooth detection:** A device counts as Bluetooth when Windows reports it under the `BTHENUM`, `BTHHFENUM` or `BTHLEENUM` bus. `BTHHFENUM` marks a hands-free entry.
- **Connecting headphones:** The plugin follows the device topology from the audio endpoint to its Bluetooth driver. It then sends the `KSPROPERTY_ONESHOT_RECONNECT` request of `KSPROPSETID_BtAudio` through `IKsControl`.
- **Watching for changes:** The plugin registers for Windows device notifications and also checks every 2 seconds. This keeps the key and the automatic switch current.
- **Key images:** The images are drawn at run time with the Windows icon font (Segoe Fluent Icons, or Segoe MDL2 Assets on older systems).

### Saved settings

Stream Deck stores each key's settings in its profile. The plugin uses these keys:

| Key | Contents |
|---|---|
| `deviceAId`, `deviceAName` | Output 1: Windows device ID and name |
| `deviceBId`, `deviceBName` | Output 2: Windows device ID and name |
| `deviceCId`, `deviceCName` | Hold output: Windows device ID and name |
| `labelA`, `labelB`, `labelC` | Custom key labels |
| `holdSeconds` | Hold time in seconds |
| `autoConnect`, `fallback`, `comms`, `showLabel` | The four check boxes |
| `lastSlot` | `A` or `B`: the output to go back to when leaving the hold output |

## Limitations

- **Windows only:** The plugin uses Windows audio interfaces and does not run on macOS.
- **Undocumented interface:** `IPolicyConfig` is not officially documented by Microsoft. It has worked the same way since Windows 7, but a future Windows update could change it.
- **Driver support:** The connect request depends on the Bluetooth driver. Most headphones that use the Windows Bluetooth stack support it, but some vendor drivers do not.
- **Default output only:** The plugin changes the Windows default output. Apps that are set to a specific device keep using that device.

## Repository layout

| Path | Contents |
|---|---|
| `src/Audio.cs` | Windows Core Audio code: device list, default output, Bluetooth connect request |
| `src/Plugin.cs` | Stream Deck connection, press and hold handling, automatic switch on disconnect |
| `src/Icons.cs` | Key images and plugin icons |
| `com.local.audiotoggle.sdPlugin/manifest.json` | Stream Deck plugin manifest |
| `com.local.audiotoggle.sdPlugin/pi/index.html` | Key settings panel |
| `build.ps1` | Build and install script |
| `LICENSE` | MIT license |

## License

MIT, see [LICENSE](LICENSE).
