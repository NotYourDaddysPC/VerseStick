# Installing VerseStick

Do the parts in order. The app is optional.

**Coming from version 1.0?** Quit the old HUD, then do part 1 again. Replace the old Star Citizen model and `WIDGETS/SCFlight` with the new ones (back them up first), so there is only one model called Star Citizen. The game profile has not changed.

**You need:** a RadioMaster TX15 Max with EdgeTX 3.0.0, a USB data cable, Windows, and Star Citizen. Other radios have different switches and screens, so these files will not fit them as they are.

To get the files, click **Code > Download ZIP** on the GitHub page and extract it.

## 1. Radio

1. Turn on the radio, connect it to the PC and choose **USB Storage (SD)**. It shows up as a drive.
2. **Back up first.** Copy at least the `MODELS`, `WIDGETS` and `SCRIPTS` folders from that drive to your PC.
3. Copy `radio/WIDGETS/SCFlight` into the drive's `WIDGETS` folder.
4. Copy `radio/SCRIPTS/RGBLED/dimblu.lua` into `SCRIPTS/RGBLED`. Create the `RGBLED` folder if it is missing.
5. Copy `radio/MODELS/model90.yml` into `MODELS`. **If a `model90.yml` is already there, do not replace it.** Rename the new file to a free number, such as `model91.yml`.
6. Eject the drive in Windows, unplug the radio and restart it.
7. Select the **Star Citizen** model.

**Check:** the screen shows SA, SB, SC and SD along the top. Move SB to the middle and the bottom row changes to Weapons, Engines and Shields.

**Spoken modes (optional):** the radio can say each SB mode. Put your own short recordings in `WIDGETS/SCFlight/snd` on the drive as `combat.wav` (up), `power.wav` (middle) and `quantum.wav` (down). Use mono 16-bit WAV files at 32 kHz. Without them it stays silent.

## 2. Game

1. Close Star Citizen.
2. Copy `game/layout_TX15_MAX_Power_exported.xml` into this folder in your Star Citizen installation:

   `StarCitizen\LIVE\user\client\0\controls\mappings`

   Create the `controls\mappings` folders if they are missing.
3. Connect the radio with the Star Citizen model selected and choose **USB Joystick (HID)**.
4. Start the game. Always connect the radio before the game.
5. In the game's keybinding options, export your own controls first if you want to keep them. Then open the control profiles, load **TX15_MAX_Power**, and include the joystick if it asks.

**Check:** in a powered-up ship, move SB to the middle and tap button 2. Weapon power should go up one step if there is power to spare.

### Camera views (optional)

With SD in the middle, buttons 1-3 send game buttons 26, 28 and 29. The control profile leaves them free. To use them, bind them in the game's keybinding options:

| Radio button | Game button | Bind it to |
|---|---|---|
| 1 | 26 | Cycle camera view |
| 2 | 28 | Load view 1 |
| 3 | 29 | Load view 2 |

**Try this before you rely on it.** On the setup this was made on, F4 on the keyboard stopped changing the camera in the ship after these were added. If that happens to you, clear them again. The saved views may also need F4 held on the keyboard.

## 3. App (optional)

1. Set Star Citizen to **Borderless** window mode.
2. Put the `app` folder anywhere you like and run `Radio HUD.exe`. It is not signed, so Windows may warn you. If you would rather build it yourself, run `build.cmd` in the same folder.
3. Drag the HUD into place under **HUD settings**, or use **Ctrl+Alt+arrow keys**. It remembers its place. Closing the window keeps the HUD running. **Ctrl+Alt+Q** quits.

### Change names, colors and buttons

1. Click a tile and change it. Nothing on the radio changes yet.
2. Click **Send to radio**. Land and leave the pilot seat, then connect the radio as **USB Storage (SD)** when it asks.
3. When it says every file matches, eject the drive in Windows, restart the radio and choose **USB Joystick (HID)**.

Every send makes a backup first, and **Restore backup** puts it back.

### Show it only in the pilot seat

1. In the game, open **Options > Comms, FOIP, VR & Head Tracking** and set **Game Telemetry** to **Yes**. Leave **Game Telemetry Actions** off.
2. Copy the **Game Telemetry Passphrase** in the game.
3. In the app, open **HUD settings** and click **Paste** next to Passphrase.

The app keeps it in its `data` folder on your PC. Never share or upload that folder.

## Something is wrong

| Problem | Try this |
|---|---|
| The game does not react to the radio | Restart the game with the radio already connected as USB Joystick |
| Only the power buttons do nothing | SB must be in the middle, and TX15_MAX_Power must be loaded |
| Button 1 does not brake | SB is in the middle. Flip it up or down |
| Another device answers instead | The profile expects the radio to be joystick 1. Unplug other controllers or change the order in the game |
| The HUD says "Radio not found" | Connect the radio as USB Joystick |
| The HUD says "Select the Star Citizen model" | Select that model on the radio |
| The HUD does not show over the game | Use Borderless window mode |
| The HUD stays hidden | Press Ctrl+Alt+H. If you use the pilot seat option, check Game Telemetry and paste the passphrase again |
| The app says the radio does not have the Star Citizen setup | Do part 1 first |
| The app says there is more than one Star Citizen model | Rename or delete the extra one on the radio |
| Two HUDs show on top of each other | An old version is still running. Press Ctrl+Alt+Q, then start the new one |
| ATC sometimes ignores you | The game's own shortcut can fail, even from the keyboard. Hail from the cockpit comms screen |

## Remove it

- **Radio:** delete the model on the radio, then delete `WIDGETS/SCFlight` and `SCRIPTS/RGBLED/dimblu.lua`.
- **Game:** load your old control profile and delete the layout file.
- **App:** turn off **Start with Windows** if you used it, quit the app and delete its folder.
