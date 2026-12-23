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

## Install on the radio

1. Back up your SD card first.
2. Connect the radio as **USB Storage**.
3. Copy the `WIDGETS` and `SCRIPTS` folders from `radio/` to the SD card.
4. Copy `radio/MODELS/model90.yml` into `MODELS`. If you already have a `model90.yml`, rename this one to an unused number.
5. Eject, restart the radio and select the **Star Citizen** model.

## Install in the game

1. Copy `game/layout_TX15_MAX_Power_exported.xml` into `StarCitizen\LIVE\user\client\0\controls\mappings`.
2. Connect the radio and choose **USB Joystick**, then start the game.
3. Load **TX15_MAX_Power** in the game's control profiles. It expects the radio to be joystick 1.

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

**Show it only in the pilot seat (optional).** In the game, open Options > Comms, FOIP, VR & Head Tracking and set Game Telemetry to Yes. Create `passphrase.txt` next to the program and paste the Game Telemetry Passphrase into it. Keep that file private. Without it, the HUD is always on.

The program is not signed, so Windows may warn about it. To build it yourself, run `hud/build.cmd`. It uses the compiler that comes with Windows.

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
