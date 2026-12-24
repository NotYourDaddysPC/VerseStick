# Installing VerseStick

Do the parts in order. The app is optional.

**Coming from version 1.0?**

1. Quit the old HUD with **Ctrl+Alt+Q**.
2. Do steps 1 and 2 of part 1, including the backup.
3. On the drive, delete the `WIDGETS/SCFlight` folder, `SCRIPTS/RGBLED/dimblu.lua` (and `dimblu.luac` if it is there) and your old Star Citizen model file. That is `model90.yml`, or the number you gave it.
4. Do the rest of part 1. Skip part 2, because the game profile has not changed.
5. Do part 3 and paste your passphrase again if you used one. You can then delete the old `hud` folder.

**You need:** a RadioMaster TX15 Max with EdgeTX 3.0.0, a USB data cable, Windows, and Star Citizen. Other radios have different switches and screens, so these files will not fit them as they are.

To get the files, click **Code > Download ZIP** on the GitHub page and extract it.

## 1. Radio

1. Turn on the radio, connect it to the PC and choose **USB Storage (SD)**. It shows up as a drive.
2. **Back up first.** Copy at least the `MODELS`, `WIDGETS` and `SCRIPTS` folders from that drive to your PC.
3. Copy `radio/WIDGETS/SCFlight` into the drive's `WIDGETS` folder.
4. Copy `radio/SCRIPTS/RGBLED/dimblu.lua` into `SCRIPTS/RGBLED`. Create the `RGBLED` folder if it is missing.
5. Copy `radio/MODELS/model90.yml` into `MODELS`. **If a `model90.yml` for another model is already there, do not replace it.** Rename the new file to a free number, such as `model91.yml`.
6. Eject the drive in Windows, unplug the radio and restart it.
7. Select the **Star Citizen** model. If the radio shows a warning, flip SA and SD up and pull the left stick all the way down.

**Check:** the screen shows SA, SB, SC and SD along the top. Move SB to the middle and the bottom row changes to Weapons, Engines and Shields. It should look like this:

![The radio screen](images/radio-screen.png)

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

### Extra buttons (optional)

With SD in the middle, buttons 1-3 send game buttons 26, 28 and 29, which the control profile leaves free. The easiest way to use them is the app: tick **SD middle**, click the button and pick an **Action**.

Good to know: Star Citizen deletes joystick binds for its saved camera views, so those are not in the list. On the setup this was made on, F4 on the keyboard also stopped changing the camera in the ship while a radio button had the camera view.

## 3. App (optional)

1. Set Star Citizen to **Borderless** window mode.
2. Put the `app` folder somewhere you can save files, such as Documents (not Program Files), and run `Radio HUD.exe`. It is not signed, so Windows may warn you. If you would rather build it yourself, run `build.cmd` in the same folder.
3. Drag the HUD into place under **Settings**, or use **Ctrl+Alt+arrow keys**. It remembers its place. Closing the window keeps the HUD running. **Ctrl+Alt+Q** quits.

### Change names, colors and what buttons do

1. Click a control. Change its name or color, or pick an **Action** to change what it does in Star Citizen. Nothing changes on the radio or in the game yet.
2. Press **Send changes**, then **Send** in the window that opens. It shows the radio and Star Citizen as two separate lines, and either one can go first:
   - **Radio:** land and leave the pilot seat, then connect it as **USB Storage (SD)**.
   - **Star Citizen:** close the game.

   If you only changed names, colors, lights or stick feel, the button says **Send to radio** and the game is not needed.
3. When both say **Done**, eject the drive in Windows, restart the radio and choose **USB Joystick (HID)**. **Do that before you start Star Citizen**, because the game only looks for controllers when it starts.

Every send makes a backup first, and **Restore backup** can put back the radio or the game. If you changed both, restore both, one after the other.

The app finds the game by itself. If it can't, start the game once from the RSI Launcher, or use **Choose folder** under **Settings**.

**Gimbal lights:** tick **Change color with SB** to give each SB mode its own light color.

### Show it only in the pilot seat

1. In the game, open **Options > Comms, FOIP, VR & Head Tracking** and set **Game Telemetry** to **Yes**. Leave **Game Telemetry Actions** off.
2. Copy the **Game Telemetry Passphrase** in the game.
3. In the app, open **Settings**, choose **Only in the pilot seat** and click **Paste** next to Passphrase.

The app keeps it in its `data` folder on your PC. Never share or upload that folder.

## Something is wrong

| Problem | Try this |
|---|---|
| The game does not react to the radio, or every control seems broken | Connect the radio as USB Joystick, then restart the game |
| Star Citizen stays on "Waiting" in the app | Close the game completely |
| A mapped control does the wrong thing | Close the game, then use Restore backup in the app |
| There is no **Action** to pick | Look under **Settings** at the Star Citizen part. Do part 2 first, start the game once with the radio connected, then close it |
| Only the power buttons do nothing | SB must be in the middle, SD must not be, and TX15_MAX_Power must be loaded |
| Button 1 does not brake | SB or SD is in the middle. Flip SB up or down, and SD up |
| Another device answers instead | The profile expects the radio to be joystick 1. Unplug other controllers or change the order in the game |
| The HUD says "Radio not found" | Connect the radio as USB Joystick |
| The HUD says "Select the Star Citizen model" | Select that model on the radio |
| The HUD does not show over the game | Use Borderless window mode |
| The HUD stays hidden | Press Ctrl+Alt+H. If you use the pilot seat option, check Game Telemetry, click **Remove** next to Passphrase, then **Paste** it again |
| The app says the radio does not have the Star Citizen setup | Do part 1 first |
| The app says there is more than one Star Citizen model | Rename or delete the extra one on the radio |
| Two HUDs show on top of each other | An old version is still running. Press Ctrl+Alt+Q, then Ctrl+Alt+K, and start only the new one |
| ATC sometimes ignores you | The game's own shortcut can fail, even from the keyboard. Hail from the cockpit comms screen |

## Remove it

- **Radio:** select another model first, then delete the Star Citizen model on the radio. After that, delete `WIDGETS/SCFlight` and `SCRIPTS/RGBLED/dimblu.lua`.
- **Game:** load your old control profile, or reset the joystick keybinds to default if you have none. Then delete the layout file.
- **App:** turn off **Start with Windows** if you used it, quit the app and delete its folder. This also deletes its backups, so restore anything you want back first.
