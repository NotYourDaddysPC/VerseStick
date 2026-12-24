# VerseStick

Fly Star Citizen with a RadioMaster TX15 Max: a radio model, a live screen for the radio, a game control profile, and a Windows app that maps the controls on the radio and in the game, and mirrors the radio screen on top of the game.

![The app: click a control and pick what it does in Star Citizen](images/app.png)

Used with EdgeTX 3.0.0 on a TX15 Max and Star Citizen 5.0 on Windows 11.

## Controls

| Control | What it does |
|---|---|
| Right stick | Roll and pitch. With SC in the middle or down it moves the ship sideways and up or down instead |
| Left stick | Throttle and yaw |
| SA | Throttle direction: forward, forward and reverse, reverse |
| SB | Up: SCM. Middle: Power mode. Down: NAV |
| SC | Up: flight. Middle: hover. Down: precise (half speed) |
| SD | Up: gear up. Middle: three extra buttons on 1-3. Down: gear down |
| SE / SF | Boost / fire and quantum travel |
| Right trim | Up: decoy. Down: noise. Left: target. Right: next hostile |
| Left trim | Move sideways, up and down |
| S1 / S2 | Mining laser power / salvage beam spacing |
| Buttons 1-6 | Brake, Decouple, Missile, Mode, ATC, Ready |

SE locks in, so Boost stays on until you press SE again.

**Power mode (SB in the middle).** Tap for one step, hold for maximum or minimum:

| Button | Power |
|---|---|
| 1 / 2 | Weapons less / more |
| 3 / 4 | Engines less / more |
| 5 / 6 | Shields less / more |
| Right trim, right | Reset to balanced |

The normal jobs of buttons 1-6 are off while SB is in the middle, so flip SB back to brake with button 1.

**SD in the middle** turns buttons 1-3 into three extra buttons. They do nothing until you give them a job: pick an **Action** for them in the app. The screen calls them In / out, Saved 1 and Saved 2 until you change them. While SD is in the middle, the normal jobs of buttons 1-3, **including Brake**, and power buttons 1-3 are off.

## Install

Follow the step-by-step **[install guide](INSTALL.md)**. In short: copy the `radio` files to the SD card, copy the control profile into the game, and run the app if you want it. Back up your SD card first.

| Folder | What is in it |
|---|---|
| `radio` | The model, its screen and a dim blue light script for the gimbals |
| `game` | The Star Citizen control profile |
| `app` | The Radio HUD app and its source code |

## The app

`app/Radio HUD.exe` does three jobs.

**It customizes the radio.** Click any tile to rename it, change its color, or swap it with another control. You can also change the stick feel, the gimbal lights and which sections show. The lights can change color with SB, to match the mode on the screen. **Send to radio** backs up the radio, copies the changes and checks every file. **Restore backup** undoes a send.

**It maps controls in both places.** Click a control, open **Action** and pick what it should do in Star Citizen, from more than 100 actions. The app changes the button in the game's keybinds and the name on the radio together. It finds the game by itself, backs up your keybinds first and only changes them while Star Citizen is closed.

![Picking an action](images/app-actions.png)

**It is a HUD.** It shows the radio screen over the game, with the same names and colors. The game must be in **Borderless** window mode.

![HUD in normal flight and in Power mode](images/hud.png)

Move it, resize it and choose when it shows on the Settings page:

![Settings](images/app-settings.png)

| Keys | What it does |
|---|---|
| Ctrl+Alt+O | Open the app window |
| Ctrl+Alt+H | Hide or show the HUD |
| Ctrl+Alt+P | Next corner, then the next monitor |
| Ctrl+Alt+S | Size |
| Ctrl+Alt+arrow keys | Nudge |
| Ctrl+Alt+Q | Quit |

If another program or your keyboard layout already uses one of these keys, the app picks a different one and tells you which.

### What it reads

- The radio, as an ordinary USB game controller. In USB Storage mode it looks through the model files to find Star Citizen, and changes only that model, its screen and its light script.
- Star Citizen's official local telemetry service, only if you set a passphrase. It only listens and never sends actions.
- Star Citizen's keybind file (`actionmaps.xml`). It changes only the radio buttons you mapped, and only when you press **Send changes** with the game closed. You can turn this off in **Settings**.
- The RSI Launcher's log, only to find the folder the game is in.

It does not read or change the game's memory. No one can promise how an anti-cheat treats an overlay, so use it at your own risk.

## Known limits

- The power buttons can be renamed, but not swapped or mapped. The SD-middle buttons can be mapped, but not swapped.
- The game only looks for controllers when it starts, so connect the radio as USB Joystick first.
- The HUD shows what you press, not the ship's real power levels.
- SA and SC positions are not sent over USB, so the HUD shows the radio battery instead.
- The game's own ATC shortcut sometimes does nothing, from the keyboard too. Hail from the cockpit comms screen when that happens.

Unofficial fan project, not affiliated with Cloud Imperium Games or RadioMaster.

## License

[MIT](LICENSE). Use it, change it and share it.
