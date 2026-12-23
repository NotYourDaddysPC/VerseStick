# VerseStick

Fly Star Citizen with a RadioMaster TX15 Max: a radio model, a live screen for the radio, a game control profile, and a see-through HUD that mirrors the radio on top of the game.

![HUD in normal flight and in Power mode](images/hud.png)

Used with EdgeTX 3.0.0 on a TX15 Max and Star Citizen 5.0 on Windows 11.

## Controls

| Control | What it does |
|---|---|
| Right stick | Roll and pitch. With SC in the middle or down it moves the ship sideways and up or down instead |
| Left stick | Throttle and yaw |
| SA | Throttle direction: forward, forward and reverse, reverse |
| SB | Up: SCM. Middle: Power mode. Down: NAV |
| SC | Up: flight. Middle: hover. Down: precise (half speed) |
| SD | Landing gear: up, down |
| SE / SF | Boost / fire and quantum travel |
| Right trim | Up: decoy. Down: noise. Left: target. Right: next hostile |
| Left trim | Move sideways, up and down |
| Buttons 1-6 | Brake, Decouple, Missile, Mode, ATC, Ready |

**Power mode (SB in the middle).** Tap for one step, hold for maximum or minimum:

| Button | Power |
|---|---|
| 1 / 2 | Weapons less / more |
| 3 / 4 | Engines less / more |
| 5 / 6 | Shields less / more |
| Right trim, right | Reset to balanced |

The normal jobs of buttons 1-6 are off while SB is in the middle, so flip SB back to brake with button 1.

## Install

Follow the step-by-step **[install guide](INSTALL.md)**. In short: copy the `radio` files to the SD card, copy the control profile into the game, and run the HUD if you want it. Back up your SD card first.

| Folder | What is in it |
|---|---|
| `radio` | The model, its screen and a dim blue light script for the gimbals |
| `game` | The Star Citizen control profile |
| `hud` | The HUD program and its source code |

## The HUD

`hud/Radio HUD.exe` shows the radio screen over the game. The game must be in **Borderless** window mode.

1. Connect the radio as **USB Joystick** with the Star Citizen model selected.
2. Run `Radio HUD.exe`.
3. Flip SB and SD once each. The radio only reports them when they move.

| Keys | What it does |
|---|---|
| Ctrl+Alt+H | Hide or show |
| Ctrl+Alt+P | Next corner, then the next monitor |
| Ctrl+Alt+S | Size |
| Ctrl+Alt+arrow keys | Nudge |
| Ctrl+Alt+Q | Quit |

It can also show itself only while you are in the pilot seat. The [install guide](INSTALL.md#show-it-only-in-the-pilot-seat) explains how.

### What it reads

- The radio, as an ordinary USB game controller.
- Star Citizen's official local telemetry service, only if you set a passphrase. It only listens and never sends actions.

It does not read or change the game's memory or files. No one can promise how an anti-cheat treats an overlay, so use it at your own risk.

## Known limits

- The HUD shows what you press, not the ship's real power levels.
- SA and SC positions are not sent over USB, so the HUD shows the radio battery instead.
- The game's own ATC shortcut sometimes does nothing, from the keyboard too. Hail from the cockpit comms screen when that happens.

Unofficial fan project, not affiliated with Cloud Imperium Games or RadioMaster.

## License

[MIT](LICENSE). Use it, change it and share it.
