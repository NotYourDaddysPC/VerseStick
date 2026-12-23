# Installing VerseStick

Do the parts in order. The HUD is optional.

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

## 2. Game

1. Close Star Citizen.
2. Copy `game/layout_TX15_MAX_Power_exported.xml` into this folder in your Star Citizen installation:

   `StarCitizen\LIVE\user\client\0\controls\mappings`

   Create the `controls\mappings` folders if they are missing.
3. Connect the radio with the Star Citizen model selected and choose **USB Joystick (HID)**.
4. Start the game. Always connect the radio before the game.
5. In the game's keybinding options, export your own controls first if you want to keep them. Then open the control profiles, load **TX15_MAX_Power**, and include the joystick if it asks.

**Check:** in a powered-up ship, move SB to the middle and tap button 2. Weapon power should go up one step if there is power to spare.

## 3. HUD (optional)

1. Set Star Citizen to **Borderless** window mode.
2. Put the `hud` folder anywhere you like and run `Radio HUD.exe`. It is not signed, so Windows may warn you. If you would rather build it yourself, run `build.cmd` in the same folder.
3. Flip SB and SD once each, so the HUD learns where they are.
4. Move it with **Ctrl+Alt+arrow keys**. It remembers its place. **Ctrl+Alt+Q** quits.

### Show it only in the pilot seat

1. In the game, open **Options > Comms, FOIP, VR & Head Tracking** and set **Game Telemetry** to **Yes**. Leave **Game Telemetry Actions** off.
2. Create a text file called `passphrase.txt` next to `Radio HUD.exe`.
3. Copy the **Game Telemetry Passphrase** from the game into that file and save it.

Never share or upload `passphrase.txt`.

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
| The HUD stays hidden | Press Ctrl+Alt+H. If you use the pilot seat option, check Game Telemetry and `passphrase.txt` |
| ATC sometimes ignores you | The game's own shortcut can fail, even from the keyboard. Hail from the cockpit comms screen |

## Remove it

- **Radio:** delete the model on the radio, then delete `WIDGETS/SCFlight` and `SCRIPTS/RGBLED/dimblu.lua`.
- **Game:** load your old control profile and delete the layout file.
- **HUD:** quit it and delete its folder. It installs nothing.
