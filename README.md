# Audio Output Toggle for Stream Deck

A Stream Deck key that switches the Windows default audio output between two devices. It is built to handle Bluetooth headphones.

## Features

- **Press:** Swaps between output 1 and output 2.
- **Hold:** Switches to an optional third output. Press or hold again to go back to the last output used.
- **Bluetooth:** If the headphones are off when you switch to them, the plugin connects them first. If they disconnect while in use, it switches to your other output. This does not happen while the hold output is on.
- **Discord and calls:** Can switch the Windows communications device too, so call apps follow the key.

## Install

Requires Windows 10 or 11 and Stream Deck 6.0 or later. No other software is needed.

```powershell
git clone https://github.com/Matt2919/streamdeck-audio-toggle.git
cd streamdeck-audio-toggle
.\build.ps1 -Install
```

This builds the plugin, installs it and restarts Stream Deck. Run the same command again after a `git pull` to update.

## Setup

1. Drag **Toggle Audio Output** onto a key.
2. Choose **Output 1** and **Output 2**.
3. Optionally choose a **Hold output** and a **Hold time** (2 seconds by default).

Paired Bluetooth headphones appear in the list even when they are off.

## Discord

Set Discord's output device to **Default** and keep **Switch Discord, Teams and calls too** on. Discord then follows the key.

## Troubleshooting

The plugin writes a log to `%APPDATA%\Elgato\StreamDeck\Plugins\com.local.audiotoggle.sdPlugin\plugin.log`.

## License

MIT, see [LICENSE](LICENSE).
