# Silent Suns menu

Open `Assets/Scenes/Menus/MainMenu.unity` and press Play.
It loads `PreDANMerge` and uses the master computer's screen for the wake sequence, boot, menus, and settings. Opening `PreDANMerge` directly skips the intro.

## How it runs

1. `TerminalShipIntro` loads the ship, holds player input, and darkens the room.
2. `TerminalMenu` warms the screen, shows the orb, and waits for a tap.
3. `TerminalBootLog` shows the diagnostics. Then `TerminalMenu` opens the main menu.
4. Begin Survey fades the audio. `TerminalShipIntro` runs the 6.2-second screen/light glitches, moves the same camera back, and restores gameplay.
5. `TerminalPause` handles ESC and pause settings. `TerminalPauseDisplay` keeps CRT effects inside that panel.

The intro and pause menu use **unscaled time** because normal game time is stopped. Reduced Motion uses simpler fades. Both effects modes keep the 6.2-second handoff; playing before does not shorten it.

## Where to change things

Paths below are relative to the project root.

| Change | File or object |
| --- | --- |
| Orb messages and warm-up timing | `Assets/Scripts/UI/Menu/TerminalMenu.cs`: `Invitations`, `WarmScreen`, `UpdateInvitation` |
| Boot text, timing, and anomalies | `Assets/Scripts/UI/Menu/TerminalBootLog.cs`: `Entries` |
| Camera handoff and light flickers | `Assets/Scripts/UI/Menu/TerminalShipIntro.cs`: `HandOverToGameplay`, `PlanRecovery`, `GetHandoffLook` |
| ESC notification | `Assets/Scripts/UI/Menu/TerminalShipIntro.cs`: `CreatePauseHint` |
| Menu layout | `Assets/Scenes/Menus/MainMenu.unity`, under **ARCA Terminal** |
| Pause layout | `Assets/UI/Menus/MainMenu/Resources/SilentSunsPause.prefab` |
| Settings controls and labels | `Assets/Scripts/UI/Menu/TerminalSettings.cs` |
| Saved settings and defaults | `Assets/Scripts/UI/Menu/GamePreferences.cs` |
| Scanlines, glow, and glitch strength | `Assets/UI/Menus/MainMenu/DefaultCRT.asset` |
| Menu music and its fades | **ARCA Terminal > Menu Music** |

`ConfigureShipScreen` adjusts the menu layout to fit the master monitor when the scene starts.

## Connections to the game

- `TerminalShipIntro` finds the ship's `MasterComputerDisplay` and uses its assigned screen. `TerminalDisplay` layers the startup UI over it, then fades back to a black monitor when the player begins a survey. The computer powers on when interacted with. The telescope keeps its instrument display.
- `TerminalRoomLighting` saves and restores normal lighting. `TerminalShipScreenLight` adds the screen glow to the existing casing. Neither edits shared material assets.
- `PlayerMovement` and `InteractOrigin` check `TerminalPause.BlocksGameplayInput`. This prevents movement and instrument clicks during the intro or pause menu.
- `TerminalSettings` saves through `GamePreferences`. `GameAudio` applies the audio settings to `Assets/UI/Menus/MainMenu/Resources/SilentSunsAudio.mixer`. Put music in **Music**, gameplay effects in **FX**, and menu sounds in **Interface**.
- `ObjectiveTracker` saves the completion flag through `GameProgress`. This is not a gameplay save. Resume stays unavailable until the team connects `SessionSaveProvider`.

`TerminalGameSession` connects the menus to `GameManager`, `ResourceManager`, and `EventManager`. The shared objects are in `Assets/UI/Menus/MainMenu/Resources/SurveySystems.prefab` and survive scene changes.

- Loading the telescope menu keeps the game in Boot. Begin Survey starts a fresh run; finishing the camera handoff calls `NotifySystemLoaded`.
- Starting or restarting resets resources and event history. Returning to the menu switches back to Boot. Pause and scene transitions suspend normal event rolls.
- Xavier's `ObjectiveSystem` tracks the four planet surveys through `PlanetSurveyObjective`. `ObjectiveTracker` keeps the existing screen and cryopod connections; it reads completion from that system. Objectives wait for the intro to finish, pause with the menus, and reset on a new run. Only the registered planet surveys unlock the catalog; unrelated collection objectives do not.
- Finishing the survey marks the system complete. The current prototype submits the catalog and spends one nitrogen canister when the cryopod is used, then opens VictoryScene. Repeated submission does not add weirdness twice.
- On-foot travel spends oxygen using Drew's distance budget. The starting oxygen supply equals the player's maximum travel distance; refill zones restore it at the configured rate. Danny's ResourceManager holds the remaining supply, so the O2 dial and game-over use the same value. Ship movement and menus do not spend suit oxygen.
- The navigation display puts the nearest objective, direction and distance across the top. The map sits below it, with a separate O2 dial on the right. Stars mark objectives, diamonds mark anomalies, and hollow squares mark signals. Nearby points have short labels instead of a permanent legend. Ground, compass and markers share a gently smoothed position and heading. Labels keep their place where possible and fade before changing sides; ordinary terrain refreshes keep the previous patch visible until the next is ready. Overlapping symbols separate with a short line back to their actual location. Distant markers keep their shape at the circle's edge; completed ones stay dim. Optional Marker Styles select the anomaly or signal symbol for an objective.
- Press M on foot to choose OBJECTIVE, ANOMALY, SIGNAL, or REFILL. Four buttons fill the existing tool display; choosing one returns to the map. The header, direction, distance, and target highlight follow the selected category. Other symbols stay visible. Empty categories say that nothing was found. Anomaly and signal categories use Marker Styles on registered objectives; refill tracking finds active ResetOxygen triggers and the supplied return point. It does not change the return estimate or objective progress. M closes the selector without changing the choice. TerminalToolInput holds movement/look/interactions while the pointer is in the tool and releases it before pause or game over. The world is not paused.
- `MinimapTopography` reads heights from TerrainColliders and other level colliders. Lines mark 2m height changes by default; amber lines show sharp slopes or drops. It samples a small patch over several frames on a fixed world grid, then moves and rotates that picture with the markers. Heights are rounded to the nearest millimetre so physics rounding noise on flat floors cannot create false contours. Upright blocks use their actual collider edges so cubes stay square when you move. Triggers and Rigidbody objects are ignored. Set Topography Layers on `Minimap` to exclude scenery that should not appear. Unknown ground stays blank. This is a top-down surface view, so it cannot separate cave floors or stacked levels or guarantee a walkable route. Objectives at least 3m above or below the player get a small arrow and a height label.
- O2 reads the same supply as movement and refills. The O2 percentage below the dial is the current supply. One status below it says RETURN WHEN O2 REACHES the warning percentage, matching the green tick: 30%, or the estimated return cost plus a 5% buffer if that is higher. RETURN NOW replaces it at that threshold. RETURN TOO FAR / FIND REFILL means the supply is already below the estimated trip cost. O2 CRITICAL / FIND REFILL takes priority at 15% or less. The estimate uses straight-line distance and the player's full-tank travel budget; it does not account for obstacles or detours. Without a known return point, the tick stays hidden and the status shows normal, low, or critical supply. The distance to the return point sits beside its marker on the map.
- The display appears only on foot and hides for menus. Screen boundaries still apply. Its generated graphics are removed with the scene. To put it on the tool, use a world-space canvas, turn off Minimap's Anchor To Screen, and keep the 640 by 480 display layout. SetSources can supply the player, objective system and an optional return destination. Without a destination, it shows the last visited station as REFILL.
- Empty oxygen or hull freezes gameplay while the last view gradually tears and flickers using the ship handoff effect, and the light slowly appears over that view. Darkness closes inward until only the light remains, then the restart/menu choices fade in. Reduced Motion uses a steady fade and keeps the light position still. Restart returns to the scene where the player failed. PlanetSurfaceTest and ObjectiveCheck use the same pause/settings controls; they remain test scenes, with no new main-menu entry.
- Controls with an `EventTrigger` fire it once per interaction and pass the player view as the event source. Triggers find the shared EventManager if none is assigned.
- Put production event definitions on the prefab's EventManager. The cube remains in EventsTesting. Save/restore and procedural system generation are still separate team work; Resume stays unavailable. `SystemLoadRequested` currently reloads PreDANMerge when advancing a system.

Pause opens without a selected button. Mouse hover highlights a button; arrows or the controller start keyboard-style selection. ESC from Settings goes back to pause.
Returning from gameplay opens the main-menu choices directly, without warm-up, the orb, or diagnostics. Begin Survey hides and locks the mouse pointer immediately.

## New menu features

Settings has General, Video, Audio, and Keybinds tabs. Search matches parts of words across tabs. Hover or select a control to read its description. Changes preview while editing; **Apply Settings** saves all tabs. Leaving Settings or closing the game asks to apply or discard pending changes. ESC or X cancels that question. Discard restores the previous settings, controls, and display mode.
Reset Tab changes only that tab. Display Calibration and Screen Boundaries also have their own Reset to Default buttons. Those resets are previews until applied. Boundary guides are drawn as right-angle brackets on a separate screen canvas so they stay aligned at any margin.
Keybinds has Keyboard / Mouse and Controller tabs. Each shows and resets only that device's bindings.
Controls are grouped into On Foot, In Ship, then On Foot + In Ship. Sprint is on foot only. Vertical movement, roll, and reorient are in ship only. Shared controls, including directional movement and Interact, appear only once in On Foot + In Ship.
Window mode and resolution use dropdown lists. A mode previews when selected and reverts after 15 seconds unless confirmed. Keep This Mode keeps the preview; Apply Settings saves it. VSync disables the frame-limit slider without erasing its saved value. Lists ease toward wheel input and keyboard/controller focus.

Settings and calibration temporarily turn off CRT interference, scanlines, grain, glow, and camera bloom. Brightness and contrast still apply. Closing those panels restores the saved effects; opening a calibration window from Settings keeps them off until Settings closes too.

After 60 seconds on the main menu, either pipes or a bouncing space shuttle appears. Input wakes the menu without selecting anything. The shuttle faces its movement direction. Settings and gameplay do not start the screensaver.

Hold the leave/exit confirmation for a little over a second. Release to cancel. Exit fades the audio and shuts down the terminal. Game over uses the orb with Restart Survey and Main Menu. Restart loads the prototype from the beginning; it does not restore a checkpoint.
The confirmation button fills white while held. Releasing or moving away clears the fill.

F12 saves a screenshot under the game's persistent-data folder, in `Screenshots`. The notice shows the path. Type 4725 in a menu to open build information; number-row and numpad keys both work. Search and rebinding ignore that code. Build timestamps use fixed EST (UTC-5).

| Change | Script |
| --- | --- |
| Settings rows, tabs, search, and tab defaults | `TerminalSettings` |
| Display, boundary, and controller calibration | `TerminalCalibration` |
| Saved binding overrides and conflict checks | `TerminalBindings` |
| Display mode confirmation and rollback | `TerminalDisplayOptions` |
| Mode/resolution lists and smooth scrolling | `TerminalDropdown`, `TerminalScroll` |
| Screensaver timing and shuttle movement | `TerminalScreensaver` |
| Pipe geometry | `TerminalPipes` |
| Controller notices, screenshots, build modal, shutdown | `TerminalExtras` |
| Game-over transition and choices | `TerminalFailure` |
| Modal windows and small UI creation helpers | `TerminalModal`, `TerminalUI` |

`InputHandler` makes one runtime copy of the input asset. Remapping edits that copy. Temporary duplicates are allowed. Conflicting key names turn solid red, and the side panel lists the conflicting action pairs in red, without flashing. Apply stays blocked until they are resolved. Discard restores the bindings from when Settings opened. Apply saves the overrides to PlayerPrefs. `PlayerMovement` uses the chosen look sensitivity; `InteractOrigin` reads the remappable Interact action. ESC and controller Start stay reserved for pause. F12 stays reserved for screenshots.

Jump appears under ON FOOT. It can share a button with ship-only movement because those controls are used in different modes. Bindings used at the same time still cannot conflict. Existing saved binding IDs are kept in the input asset.

Movement, instrument interaction, and object handling all read that same `InputHandler`. `PhysicsInteractor` uses the player's Hand to hold objects. Its new settings rows are Pick Up / Drop, Rotate Held Object, Move Object Closer, and Move Object Farther. These work on foot and in ship. Existing saved movement and Interact bindings keep their IDs.

By default, right click picks up or drops, middle click holds object rotation, and the wheel adjusts distance. On a controller, X / Square picks up or drops, holding the right stick button rotates, and D-pad up/down adjusts distance. Each can be remapped. The two distance directions are separate so keys and controller buttons can also move an object both ways. Sensitivity and invert look apply to the camera and held-object rotation. Turning an object holds the camera still. Opening a menu keeps the object held but stops interaction and manipulation until gameplay resumes.

The pause summary shows active gameplay time for this session, excluding time in menus. It does not imply a saved game. Ship directory, physical operator guide, completion screen, and new loading screens are not included.
Visual Controls, Credits, and Screenshots are no longer listed in Settings. F12 still captures screenshots. Asset credits remain below and in the license files.

## Before changing code

Keep public button methods and Inspector field names unless you also update their scene/prefab connections. Shader property names must match the C# calls and materials.

The graphics math lives in `TerminalDisplay` and `Shaders`. You do not need to change it to edit text, settings, or timing.

Run the **Menu** Play Mode tests in Unity's Test Runner after changes. They cover boot timing, settings, navigation, the telescope handoff, lighting restoration, and pause input. The scene checks run with the real objective tracker enabled; no tracker errors are hidden by the tests.

## Audio credits

Menu sounds are in `Assets/Audio/SFX/Menu` and the music track is in `Assets/Audio/Music`. Source pages were checked on October 19, 2026. CC0 below means [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/).

| File | Creator and source | License | Changes made for the game |
| --- | --- | --- | --- |
| `keypress-001.wav`, `keypress-002.wav`, `keypress-003.wav`, `keypress-004.wav` | unicaegames, [Keyboard Soundpack #1](https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes), Single Keys folder | CC0 | Copied without audio edits. |
| `Interaction/KeyboardPress.wav` | Mediasaur, [Key_Press](https://freesound.org/people/Mediasaur/sounds/788932/) | CC0 | HQ MP3 preview converted to mono 44.1 kHz, 16-bit WAV. |
| `Interaction/MouseClick.wav` | planet_jvk, [Mouse Click](https://freesound.org/people/planet_jvk/sounds/825193/) | CC0 | Same WAV conversion. |
| `Hardware/CRTPowerOn.wav` | Darklanlan, [CRT monitor turns on](https://commons.wikimedia.org/wiki/File:CRT_monitor_turns_on.ogg) | CC0 | Trimmed to 0.92-4.72 seconds, converted to mono WAV, raised 5 dB, and faded at both ends. |
| `Hardware/CRTHum.wav` | X3SB, [CRT TV Hum](https://freesound.org/people/X3SB/sounds/818513/) | CC0 | Trimmed to 1.8-6.8 seconds, converted to mono WAV, adjusted to -29 dBFS RMS, and crossfaded for looping. |
| `Interaction/ControllerDisconnected.ogg` | Kenney, [Interface Sounds](https://kenney.nl/assets/interface-sounds), `error_006.ogg` | CC0 | Copied unchanged. Playback volume is reduced in the game. |
| `ARCA Standby.ogg` | [Final Transmission](https://www.youtube.com/watch?v=uQpKLqAacQ8) and [The Six Realms](https://www.youtube.com/watch?v=jD0zM-g9DMU) by I Think I Can Help You; [Sanity Unravels](https://www.youtube.com/watch?v=0uLka-O5LgE), music by Karl Casey @ White Bat Audio. | Source terms and credits in `Assets/Audio/Music/Credits.txt`. | Menu mix by Daniel Chaviano. First two tracks layered as background ambience; Sanity Unravels slowed, lowered in pitch, and edited in sections. |

Exact download URLs, source hashes, and edit details are kept in `Assets/Audio/SFX/Menu/Credits.txt`, `Assets/Audio/SFX/Menu/Hardware/Sources.json`, and `Assets/Audio/SFX/Menu/Interaction/Sources.json`.

The following gameplay files were already in the project before Daniel's UI work; he did not add them. Their creators, sources, and licenses are unknown. They are kept as-is until the team confirms their credits. The planet_jvk credit above applies only to `Interaction/MouseClick.wav`.

- `Assets/Audio/SFX/Click.mp3`, `Assets/Audio/SFX/Click2.mp3`, `Assets/Audio/SFX/knocking.wav`
- `Assets/GameData/Ship/Signals/WarningSignal/signal1.wav`, `Assets/GameData/Ship/Signals/signal2/signal2.mp3`, `Assets/GameData/Ship/Signals/signal3/signal3.mp3`, `Assets/GameData/Ship/Signals/signal4/signal4.mp3`

The menu font comes from `Assets/UI/Fonts/Px437_DOS-V_re_ANK16.ttf`, VileR's [Oldschool PC Font Pack](https://int10h.org/oldschool-pc-fonts/readme/), CC BY-SA 4.0. Assets/UI/Fonts/Menu/NavigationPixel.ttf is PxPlus_IBM_BIOS.ttf from the same pack. Both source fonts are unchanged; Unity uses generated atlases. The navigation display shares the main menu's TerminalFont asset. Its text is kept at normal width, with larger title and O2 readings.

The shuttle is [Font Awesome Free shuttle-space](https://fontawesome.com/icons/shuttle-space), by Fonticons, Inc., [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The SVG was converted to a white PNG; the screensaver tints and rotates it. The copyright comment remains in the SVG. License copies are in `Licenses`.

`TerminalPolishBuild` updates shared UI assets and build metadata before a player build. It does not rebuild the menu scene. Use **Silent Suns > Main Menu > Update shared UI assets** if adding or replacing shared artwork/audio.

When landing loads a planet alongside the ship, the navigation display reads that planet's objectives. The ship keeps its four survey objectives separately. Returning restores the ship phase; restarting still loads the ship and its player.

## Master computer

Use `Assets/Prefabs/Ship/MasterComputer/MasterComputer.prefab`. The separate `MasterComputerReview` scene lets you test it with the ship's player and systems. In Unity, **Silent Suns > Master Computer > Open review scene** opens that scene.

Interact with the dark screen to move closer and log in. Look toward the bottom edge to reach the dial. Its four stops open 00 / Status, 01 / Logs, 02 / R&D, and 03 / Alerts. Exit or pause turns the screen off and returns the dial to Status with the same switch click. The console model is unchanged; the alert light is a child of it.

Escape exits the computer with the camera return animation. Press it again after leaving to open pause. Controller Start and a controller disconnect still pause immediately.

- `MasterComputerStation` connects interaction, survey counts, and the run manager.
- `MasterComputerSelector` tells `RotarySwitch` which page is selected. The prefab uses the four-notch model and the script ID from Danny's switch update. The scene placeholders retain their three positions.
- `MasterComputerUI` draws the pages and types the login. `MasterComputerDisplay` puts that UI on the screen with lighter CRT effects.
- `MasterComputerData` keeps logs, tools, and alerts for the current run. Other systems call `InsertDisk`, `RegisterTool`, or `RaiseAlert` when something actually happens.

Submit Catalog becomes available after the required survey is complete and its alert has been read. It submits the catalog; the cryopod spends the nitrogen charge when continuing. Physical disk insertion and individual ship-module readings still need their gameplay connections. This does not add save/load.

The rare startup interruption can happen once per run, with a five-minute gap between eligible rolls. There is no keyboard shortcut to trigger it. Reduced Motion skips the light flicker. It uses the Effects volume; typing and screen clicks use the shared UI sounds.

Master-computer sound and image notes are in `Assets/Audio/SFX/MasterComputer/Credits.txt`. The switch uses the existing `Assets/Audio/SFX/Click2.mp3`, whose source is still unconfirmed.

### Data Corruption

Opening Logs rolls the `Data_Corruption` spook through Danny's `EventManager`, using the `MasterComputer_Logs` trigger. The event is registered in `SurveySystems`. It follows the manager's weirdness chance and cooldown, with one occurrence per system and at least 45 seconds between archive-opening attempts.

The event adds up to four temporary redacted logs. Selecting one returns a read failure and requests a sound; it never opens a real document. On a normal ending, the display briefly loses sync, ghosts, compresses its raster, and goes black. The redacted entries clear while the screen is dark, then the normal archive returns without a deletion notice. Scene unloads and run exits still clear them immediately. Existing logs and alerts are left alone.

`Assets/Prefabs/Ship/MasterComputer/DataCorruption.prefab` holds the sound pool, active duration (34 seconds), dropout duration (2.6 seconds), source volume (0.32), record count, and quiet intervals. Audio plays one clip at a time, without immediate repeats. Clicking repeatedly cannot stack or restart sounds. The processed clips have softened frequencies, limited peaks, and fades; runtime fades also cover the event ending. Effects volume controls playback.

Each redacted file keeps its own failure pattern: 01 streams, 02 repeats blocks, 03 carries an unrecognized script using the Ataribesh font by Ender Smith, and 04 takes over the display with repeating, damaged Ataribesh packets over faint terminal interference. File 03 uses three larger message lines. File 04 switches immediately to red and near-black. Fixed rows of alien lettering repeat with missing fragments, faint signal echoes, and audio-reactive tearing. No element zooms or grows. At the event end, horizontal sync slips intensify, a smaller I SEE YOU appears among the corrupted lettering as the whole display fades toward black, then collapses with the raster into a thin line, holds black briefly, and the normal archive opens vertically back into view. Reduced Motion holds the lettering still and omits the distortion and pinch. Audio peaks also trigger independent, randomized alien-letter substitutions in filenames and headings; warning explanations remain readable. These effects never change stored log text. Font files and the license are in Assets/UI/Fonts/Ataribesh. Pause holds audio and movement. The dropout ignores new read attempts, pauses with the game, and returns to the last readable log.

Sound sources and processing details: `Assets/Audio/SFX/MasterComputer/DataCorruption/Sources.json`. The supplied dial-up clip is labeled AI-generated on Pixabay.


## Victory screen music

Starlight: Victory is a derivative remix of Airy and Victory by SRG774, Sparkling Cosmic Dust by Zane Little Music, Observing the Star by yd and Heavenly Loop by isaiah658 (OpenGameArt.org, CC0 1.0 Universal).
The full recording URLs and license are in Assets/StreamingAssets/Starlight-Victory-Credits.txt, included in player builds. In game, open Operator Guide > Credits.
