# Elevator: Night Shift

A small MonoGame action-platformer inspired by classic elevator-based arcade games, using the supplied character, car, and Art Deco environment artwork.

## Run

Install the .NET 10 SDK, then run:

```powershell
dotnet run
```

## Controls

- **Credits**: press **Enter** to continue. At startup, **Escape** exits; when opened from the title menu, it returns to the menu.
- **Sign in**: enter your username and password. Press **F2** to create an account, **Tab** to change fields, and **Enter** to submit.
- **Title screen**: use **Up / Down** or **W / S** and **Enter** to start a game, select a completed level, resume a paused mission, view credits, or exit. In level select, **Left / Right** also change the selection; **Escape** goes back.
- **A / D** or **Left / Right**: move
- **W / Up** and **S / Down**: call an elevator from beside its shaft, or control it while aboard. A called elevator continues to the calling floor even if you leave. On floors with several elevators, use the buttons beside the one you want. Releasing the controls inside the car brings it to the nearest floor. At the end of a section, use the escalator to reach the next elevator.
- **W / Up** at the bottom or **S / Down** at the top: ride an escalator to the next floor. The ride continues automatically to the other end.
- **Left / Right Alt**: jump from a floor or a stationary elevator
- **Space**: fire in the direction you last moved
- **C / Ctrl**: hold to crouch; release to stand. Crouching avoids standing-height enemy shots and slows movement, but does not avoid low shots.
- **E**: seal a nearby guard entrance
- **F**: activate a nearby checkpoint on an elevator-section boundary
- **Title Menu button** (bottom right during a mission) or **M**: pause and return to the title screen; choose **Resume** to continue
- **Escape**: quit during a mission or from the main title menu
- **Enter**: continue after completing a level, or restart after losing. On the completion screen, you can also click **Next Level** or **Title Menu**.

### Xbox controller

Connect a controller as player one. Keyboard controls remain available; account sign-in and registration still require the keyboard.

- **Left stick / D-pad**: move, call or control elevators, ride escalators, and navigate menus
- **A**: hold to crouch during gameplay; confirm in menus, continue credits, restart, or start the next level
- **B**: jump during gameplay; cancel or go back in menus
- **X**: fire
- **Y**: seal a nearby guard entrance
- **Right bumper**: activate a nearby checkpoint
- **Menu / Start**: pause and open the title menu
- **Left / right bumper** in level select: move ten levels at a time

On a save error, **A** retries. For a save conflict, **Menu / Start** discards the unsaved progress and returns to sign-in. From the startup credits, **B** exits; from the main title menu, **B** also exits.

## Accounts and saved games

Accounts are local to this computer. Usernames contain 3–16 ASCII letters or digits and are case-insensitive; passwords contain 8–64 printable ASCII characters and are case-sensitive. There is no password recovery or online sync. Passwords are stored as salted hashes, but local files are not encrypted or protected from someone with access to the same Windows account.

Each account saves its completed levels, current level, and remaining lives under `%LOCALAPPDATA%\ElevatorNightShift\profiles`. Choose **Continue** after signing in to restart the saved level with those lives; individual pickups, enemies, and positions are not saved. Progress is saved when starting a run, losing a life, and completing a level. Losing the last life clears the current run but keeps completed levels. **Log Out** lets another player sign in.

### Scoring and high scores

Earn 100 points for each intel file and sealable entrance sealed. Enemy defeats do not add points. Each level gives you 15 seconds per floor; the timer starts after the arrival and pauses during the getaway. Deaths deduct 10%, 20%, then 30% of the level's starting time; further deaths each deduct 30%. Running out of time, including because of a death penalty, ends the run just like losing the last life. On the game-over screen, **Enter / A** starts a new game; **M / Start** opens the high-score board on the title screen. Completing a level awards 1,000 points, 10 points per second remaining, and 250 points per life remaining. The score accumulated before the current level is saved with the run. Continuing restarts that level with a full timer and resets the death penalties and starting score, so pickups cannot be scored twice. When the run ends, its score and reached level are submitted to the shared top-10 board for this computer. Entries belonging to the signed-in player are highlighted. Failed submissions are saved for retry when you next sign in. Scores from the special **CHEATER** account are not submitted. Choose **High Scores** from the title menu to view the board, stored locally in `%LOCALAPPDATA%\ElevatorNightShift\high-scores.json`.

For normal accounts, the level-select menu contains only levels you have completed. A new game starts at level one, and replaying a completed level starts with three lives. Either replaces the current saved run after confirmation, without erasing completed levels. The previous shared `progress.json` is left untouched and is not imported into accounts. If saving fails, the game reports the error and lets you press **Enter** to retry.

If another game instance changes the same account's progress, a save conflict stops the older instance from overwriting it. Press **M** to discard that instance's unsaved progress and sign in again to load the latest save, or **Escape** to quit.

To use the special account, create a local account named **CHEATER** and choose its password on the account screen. Its level selector offers levels 1–100 regardless of completion; use **Page Up / Page Down** to move ten levels at a time. Choosing a level starts a fresh run with three lives and does not mark it completed.

“Midnight on the Avenue” plays quietly during the startup credits, continues at normal title volume at sign-in and on the title screen, and stops during missions. Player and guard gunfire uses the supplied “Noir Pistol Shot” sound, guards grunt when defeated by shots, elevators, or chandeliers, and collecting intel plays a ding. The final required file plays a different sound instead.

“Shadows on Every Floor” loops during a mission while more than one life remains. At one life, it switches to “One Last Chance”.

When the hero enters the getaway car, the mission music stops and “Getaway Victory” plays once, continuing onto the level-complete screen. The next level becomes available when the cue finishes; opening the title menu pauses the cue until the mission is resumed.

The mission begins with a parachute landing on the roof and an entry to the top floor. Controls and guards are paused during the arrival. Large buildings have checkpoints at elevator-section boundaries; stand near the marked shaft and press **F** to set your respawn point. Losing a life returns you to the last activated checkpoint, or the top floor if none was activated, without replaying the arrival. Checkpoints last only for the current mission: signing back in, restarting, or starting another level clears them.

Collect every gold file, avoid or defeat armed patrols, and reach the getaway car in the ground-floor parking garage. Visible files have an **INTEL** marker, and the HUD announces when one is in view. Once all files are secured, the hero automatically enters the car and drives away. Controls and combat pause during the getaway.

The camera follows the hero vertically. The first building has 10 floors; each subsequent level adds five more, up to 100 floors. There are four files initially and one more for each additional ten floors, up to 13. After the car leaves, a level-complete screen awards one extra life. Press **Enter** to start the next level with your remaining lives. Losing all lives ends the run; restarting returns to level one with three lives.

Each level generates a different arrangement of stairs, files, guards, lights, windows, and furniture. Some floors have a second stairway, and stair landings on the same floor are spaced apart. The parking garage has no escalators: the final descent must be made by elevator. Elevators occupy left, center, and right shafts, each serving up to 20 floors. Later levels can have up to three elevators on the same floor; take the connecting escalator when changing sections. A level number always generates the same layout when replayed.

Some levels from level four onward have one floor-to-ceiling wall blocking a direct route to a file. The wall also stops guards and shots. Stairs on both sides let you make a short detour via the floor below.

Guards patrol the building, mostly use escalators, and only rarely use the elevator when an escalator is available. They fire red shots when the player is nearby, sometimes crouching before firing low. Jump over low shots; crouching will not avoid them. Low shots start at a 5% chance on level 1 and increase gradually to 45% on level 50, staying at 45% afterward. The first level starts with four guards, with more on later levels, including after the floor cap; guard entrances are limited to four per floor.

Shots, falling chandeliers, and elevator crushes defeat guards. A defeated guard can return through its original entrance if it is open, unoccupied, and more than 175 pixels away from the hero. The respawn delay starts at 15 seconds and becomes shorter on later levels, approaching two seconds. This distance includes vertical separation, so nearby floors are protected too. Stand near an entrance and press **E** to seal it for the rest of the mission; living guards remain active, but cannot respawn after being defeated. Red lights mark open entrances and green lights mark sealed ones.

Unattended elevators in the player's current section occasionally patrol between floors and can crush anyone standing underneath a descending car. They pause while the player is on their floor or someone is using or waiting beside them. Call one from the buttons beside the shaft, then enter when it arrives. You can jump into the shaft from the floor above and land on the car roof. On the roof, use **W / S** to move the car and **A / D** to step off when the roof reaches a floor. Beware: the roof can crush anyone against the ceiling at the top of the shaft.

Jump over enemy shots and guards without passing through the ceiling. Jump and shoot a ceiling light to break it and blind nearby guards on the same floor for up to four seconds. Blindness ends if a guard leaves the light's 175-pixel radius. Blinded guards keep patrolling but cannot fire.

Some lights are chandeliers: shoot one to make it fall and defeat guards underneath. Each new level or restarted run has fresh lights, entrances, and guards.

## Architecture

- **Presentation** handles keyboard input and renders the game with MonoGame.
- **API** provides an in-process interface for updating, reading, and resetting the game.
- **Business** implements the game rules and state, independent of MonoGame.
- **Data** supplies generated level layouts and stores completed-level progress locally.

## Gameplay checks

Run `dotnet run --project Tests\ElevatorChecks.csproj` to check combat, movement, elevators, escalators, walls, lights, and generated-level reachability.

To also check audio playback silently, run `dotnet run --project Tests\ElevatorChecks.csproj -- --audio-smoke` with an audio device available.
