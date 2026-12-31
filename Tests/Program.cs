using ElevatorAction.Api;
using ElevatorAction.Business;
using ElevatorAction.Data;
using ElevatorAction.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static GameService CreateService(ILevelRepository levelRepository) =>
    new(levelRepository, new MemoryProgressRepository(), random: new FixedRandom(0.99));

static GameApi CreateGame(int enemyFloor = 0, float enemyX = 200f)
{
    return new GameApi(CreateService(new TestLevel(enemyFloor, enemyX)));
}

static GameApi CreateShootingGame(int level, double roll)
{
    var game = new GameApi(new GameService(new TestLevel(0, 200f), new MemoryProgressRepository(),
        allowCheatLevels: true, random: new FixedRandom(roll)));
    if (level != 1)
        game.StartSelectedLevel(level);
    return game;
}

static GamePadState Controller(float x = 0f, float y = 0f, Buttons buttons = 0) =>
    new(new Vector2(x, y), Vector2.Zero, 0f, 0f, buttons);

static void Advance(GameApi game, int frames, bool crouch = false)
{
    for (var i = 0; i < frames; i++)
        game.Update(new GameInput(0, false, false, false, crouch), 1f / 60f);
}

static void ReachElevatorRoof(GameApi game)
{
    game.Update(new GameInput(1, false, false, false, false), 40f / 210f);
    game.Update(new GameInput(0, true, false, false, false), 2f);
    game.Update(new GameInput(1, false, false, false, false), 205f / 210f);
    game.Update(new GameInput(1, false, false, false, false, true), 0.15f);
    Advance(game, 60);
}

var production = new GameApi(CreateService(new LevelRepository()));
var noKeys = new KeyboardState();
var leftAlt = new KeyboardState(Keys.LeftAlt);
var rightAltGr = new KeyboardState(Keys.RightAlt, Keys.LeftControl);
Check(GameplayControls.Read(leftAlt, noKeys).Jump &&
      GameplayControls.Read(new KeyboardState(Keys.RightAlt), noKeys).Jump &&
      GameplayControls.Read(rightAltGr, noKeys) is { Jump: true, Crouch: false } &&
      !GameplayControls.Read(leftAlt, leftAlt).Jump &&
      !GameplayControls.Read(new KeyboardState(Keys.X), noKeys).Jump &&
      GameplayControls.Read(new KeyboardState(Keys.LeftControl), noKeys).Crouch &&
      GameplayControls.Read(new KeyboardState(Keys.E, Keys.F), noKeys) is
          { Interact: true, ActivateRespawnPoint: true },
    "Alt should trigger a new jump, X should not, and crouch and interaction controls must still work.");
var controller = Controller(0.8f, 0.8f,
    Buttons.A | Buttons.B | Buttons.X | Buttons.Y | Buttons.RightShoulder);
var controllerInput = GameplayControls.Read(noKeys, noKeys, controller);
Check(controllerInput is
    { Horizontal: 1, Up: true, Down: false, Fire: true, Crouch: true, Jump: true,
        Interact: true, ActivateRespawnPoint: true },
    "The Xbox stick and face buttons should trigger the agreed gameplay controls.");
Check(GameplayControls.Read(noKeys, noKeys, Controller(buttons: Buttons.A)) is
          { Crouch: true, Jump: false } &&
      GameplayControls.Read(noKeys, noKeys, Controller(buttons: Buttons.B)) is
          { Crouch: false, Jump: true },
    "A should crouch and B should jump during gameplay.");
var heldControllerInput = GameplayControls.Read(noKeys, noKeys, controller, controller);
Check(heldControllerInput is
    { Horizontal: 1, Up: true, Fire: false, Crouch: true, Jump: false,
        Interact: false, ActivateRespawnPoint: false },
    "Holding controller buttons should retain movement and crouching without repeating press actions.");
var dpadController = Controller(buttons: Buttons.DPadLeft | Buttons.DPadDown);
Check(GameplayControls.Read(noKeys, noKeys, dpadController) is { Horizontal: -1, Down: true, Up: false } &&
      GameplayControls.Read(noKeys, noKeys, Controller(0.39f, -0.39f)) is
          { Horizontal: 0, Up: false, Down: false } &&
      GameplayControls.Read(new KeyboardState(Keys.Right), noKeys, dpadController).Horizontal == 0,
    "The D-pad, stick dead zone, and opposing keyboard and controller movement should work.");
var menuPad = Controller(y: 0.8f, buttons: Buttons.A | Buttons.Start | Buttons.LeftShoulder);
var menuInput = ControllerControls.ReadMenu(menuPad, default);
Check(menuInput is { Confirm: true, Back: false, Pause: true, Vertical: -1, Page: -1 } &&
      ControllerControls.ReadMenu(menuPad, menuPad) is
          { Confirm: false, Pause: false, Vertical: 0, Page: 0 } &&
      ControllerControls.ReadMenu(Controller(y: -0.8f, buttons: Buttons.B | Buttons.RightShoulder), menuPad) is
          { Back: true, Vertical: 1, Page: 1 } &&
      ControllerControls.ReadMenu(Controller(buttons: Buttons.DPadDown), default).Vertical == 1 &&
      ControllerControls.ReadMenu(Controller(y: 0.39f), default).Vertical == 0,
    "Controller menu actions should trigger once per press, including direction changes and page skips.");
var controllerTitleMenu = new TitleMenu();
controllerTitleMenu.Move(ControllerControls.ReadMenu(Controller(buttons: Buttons.DPadDown), default).Vertical,
    Array.Empty<int>());
if (ControllerControls.ReadMenu(Controller(buttons: Buttons.A), default).Confirm)
    controllerTitleMenu.Confirm(Array.Empty<int>());
Check(controllerTitleMenu.IsLevelSelect, "The D-pad and A button should navigate and select title-menu options.");
var confirmPad = Controller(buttons: Buttons.A);
Check(ControllerControls.ReadMenu(confirmPad, default).Confirm &&
      !GameplayControls.Read(noKeys, noKeys, confirmPad, confirmPad).Jump,
    "Holding the confirm button when entering gameplay must not also trigger a jump.");
var controllerGame = CreateGame();
controllerGame.Update(GameplayControls.Read(noKeys, noKeys, Controller(buttons: Buttons.X)), 0.4f);
Check(controllerGame.State.Enemies.Single().Defeated,
    "Firing with the controller should defeat a guard through the normal gameplay update.");
Check(GameRules.ElevatorRoofHeight >= CharacterAnimation.StandingHeight + 8f &&
      GameRules.ElevatorRoofHeight < GameRules.CeilingHeight &&
      GameRules.ElevatorShaftTopY(production.State.FloorCount) < GameRules.FloorY(production.State.FloorCount - 1) - GameRules.ElevatorRoofHeight,
    "The elevator must fit standing sprites while remaining inside the top of the shaft.");
Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "getaway-car-sheet.png")),
    "The getaway car sprite sheet must be included in the output.");
var releasedMouse = new MouseState(0, 0, 0, ButtonState.Released, ButtonState.Released,
    ButtonState.Released, ButtonState.Released, ButtonState.Released);
var nextMouse = new MouseState(200, 390, 0, ButtonState.Pressed, ButtonState.Released,
    ButtonState.Released, ButtonState.Released, ButtonState.Released);
var menuMouse = new MouseState(230, 445, 0, ButtonState.Pressed, ButtonState.Released,
    ButtonState.Released, ButtonState.Released, ButtonState.Released);
var oldMenuMouse = new MouseState(820, 510, 0, ButtonState.Pressed, ButtonState.Released,
    ButtonState.Released, ButtonState.Released, ButtonState.Released);
Check(LevelCompleteScreen.Click(nextMouse, releasedMouse) == LevelCompleteAction.NextLevel &&
      LevelCompleteScreen.Click(menuMouse, releasedMouse) == LevelCompleteAction.TitleMenu &&
      LevelCompleteScreen.Click(oldMenuMouse, releasedMouse) == LevelCompleteAction.None &&
      LevelCompleteScreen.Click(nextMouse, nextMouse) == LevelCompleteAction.None,
    "Completion-screen clicks should use the visible controls and trigger only on a new press.");
Check(GameOverScreen.Click(nextMouse, releasedMouse) == GameOverAction.TryAgain &&
      GameOverScreen.Click(menuMouse, releasedMouse) == GameOverAction.TitleMenu &&
      GameOverScreen.Click(oldMenuMouse, releasedMouse) == GameOverAction.None &&
      GameOverScreen.Click(nextMouse, nextMouse) == GameOverAction.None,
    "Game-over clicks should match the pictured buttons and trigger only on a new press.");
Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "shift-over.png")) &&
      File.Exists(Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "times-up.png")),
    "Both game-over screen images must be included in the output.");
Check(LevelCompleteScreen.CaseHeading(1) == "CASE 01 CLOSED" &&
      LevelCompleteScreen.CaseHeading(100) == "CASE 100 CLOSED" &&
      LevelCompleteScreen.IntelCount(13, 13) == "13/13",
    "The completion screen must show the actual case and intel counts.");
Check(!LevelCompleteScreen.CanContinue(Microsoft.Xna.Framework.Audio.SoundState.Playing) &&
      !LevelCompleteScreen.CanContinue(Microsoft.Xna.Framework.Audio.SoundState.Paused) &&
      LevelCompleteScreen.CanContinue(Microsoft.Xna.Framework.Audio.SoundState.Stopped),
    "The next level must wait until the victory cue has finished, including after a pause.");
var titleMusicPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Midnight-on-the-Avenue.wav");
Check(File.Exists(titleMusicPath), "The title music must be included in the output.");
var levelMusicPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Shadows-on-Every-Floor.wav");
Check(File.Exists(levelMusicPath), "The level music must be included in the output.");
var lastLifeMusicPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "One-Last-Chance.wav");
Check(File.Exists(lastLifeMusicPath), "The last-life music must be included in the output.");
var getawayVictoryPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Getaway-Victory.wav");
Check(File.Exists(getawayVictoryPath), "The getaway victory cue must be included in the output.");
var gunshotSoundPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Noir-Pistol-Shot.wav");
Check(File.Exists(gunshotSoundPath), "The gunshot sound must be included in the output.");
var enemyHurtSoundPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Mafioso-Hurt-Grunt.wav");
Check(File.Exists(enemyHurtSoundPath), "The enemy grunt must be included in the output.");
var intelSoundPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Intel-Retrieved-Ding.wav");
Check(File.Exists(intelSoundPath), "The intel pickup sound must be included in the output.");
var allIntelSoundPath = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "All-Intel-Retrieved.wav");
Check(File.Exists(allIntelSoundPath), "The all-intel sound must be included in the output.");
if (args.Contains("--audio-smoke"))
{
    using var titleMusic = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(titleMusicPath);
    using var player = titleMusic.CreateInstance();
    player.IsLooped = true;
    player.Volume = 0f;
    player.Play();
    Check(player.State == Microsoft.Xna.Framework.Audio.SoundState.Playing, "Title music should play.");
    player.Stop();
    Check(player.State == Microsoft.Xna.Framework.Audio.SoundState.Stopped, "Title music should stop.");
    player.Play();
    Check(player.State == Microsoft.Xna.Framework.Audio.SoundState.Playing,
        "Title music should play again on return to the title.");
    using var levelMusic = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(levelMusicPath);
    using var levelPlayer = levelMusic.CreateInstance();
    levelPlayer.IsLooped = true;
    levelPlayer.Volume = 0f;
    player.Stop();
    levelPlayer.Play();
    Check(player.State == Microsoft.Xna.Framework.Audio.SoundState.Stopped &&
          levelPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Playing,
        "Level music should play when title music stops.");
    using var lastLifeMusic = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(lastLifeMusicPath);
    using var lastLifePlayer = lastLifeMusic.CreateInstance();
    lastLifePlayer.IsLooped = true;
    lastLifePlayer.Volume = 0f;
    levelPlayer.Stop();
    lastLifePlayer.Play();
    Check(levelPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Stopped &&
          lastLifePlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Playing,
        "Last-life music should play when level music stops.");
    lastLifePlayer.Stop();
    player.Play();
    Check(lastLifePlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Stopped &&
          player.State == Microsoft.Xna.Framework.Audio.SoundState.Playing,
        "Title music should replace last-life music on return to the menu.");
    using var getawayVictory = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(getawayVictoryPath);
    Check(Math.Abs(getawayVictory.Duration.TotalSeconds - 5) < 0.001,
        "The getaway victory cue should retain its five-second duration.");
    using var victoryPlayer = getawayVictory.CreateInstance();
    victoryPlayer.Volume = 0f;
    player.Stop();
    var victoryWait = System.Diagnostics.Stopwatch.StartNew();
    victoryPlayer.Play();
    Check(!victoryPlayer.IsLooped && player.State == Microsoft.Xna.Framework.Audio.SoundState.Stopped &&
          victoryPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Playing &&
          !LevelCompleteScreen.CanContinue(victoryPlayer.State),
        "The getaway cue should play once after background music stops.");
    victoryPlayer.Pause();
    Check(victoryPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Paused &&
          !LevelCompleteScreen.CanContinue(victoryPlayer.State),
        "The getaway cue should pause with the mission.");
    victoryPlayer.Resume();
    Check(victoryPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Playing,
        "The getaway cue should resume with the mission.");
    while (victoryPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Playing &&
           victoryWait.Elapsed < TimeSpan.FromSeconds(8))
        Thread.Sleep(20);
    Check(victoryWait.Elapsed >= TimeSpan.FromSeconds(4.5) &&
          victoryPlayer.State == Microsoft.Xna.Framework.Audio.SoundState.Stopped &&
          LevelCompleteScreen.CanContinue(victoryPlayer.State),
        "The next level should become available after the five-second victory cue naturally finishes.");
    using var gunshot = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(gunshotSoundPath);
    Check(gunshot.Play(0f, 0f, 0f) && gunshot.Play(0f, 0f, 0f),
        "Gunshot sounds should load and support overlapping shots.");
    using var enemyHurt = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(enemyHurtSoundPath);
    Check(enemyHurt.Play(0f, 0f, 0f), "The enemy grunt should load and play.");
    using var intelSound = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(intelSoundPath);
    Check(intelSound.Play(0f, 0f, 0f), "The intel pickup sound should load and play.");
    using var allIntelSound = Microsoft.Xna.Framework.Audio.SoundEffect.FromFile(allIntelSoundPath);
    Check(allIntelSound.Play(0f, 0f, 0f), "The all-intel sound should load and play.");
}
Check(BackgroundMusic.Select(true, 1, false, false, true) == MusicMode.Title &&
      BackgroundMusic.Select(true, 0, false, true, false) == MusicMode.Title,
    "The title music should play in the menu regardless of the paused mission.");
Check(BackgroundMusic.TitleVolume(true) > 0 &&
      BackgroundMusic.TitleVolume(true) < BackgroundMusic.TitleVolume(false) &&
      BackgroundMusic.TitleVolume(false) <= 1,
    "The credits should use an audible, lower title-music volume than the login and title screens.");
Check(BackgroundMusic.Select(false, 3, false, false, false) == MusicMode.Level &&
      BackgroundMusic.Select(false, 2, false, false, false) == MusicMode.Level &&
      BackgroundMusic.Select(false, 1, false, false, false) == MusicMode.LowLives,
    "Level music should change modes precisely when the player reaches one life.");
Check(BackgroundMusic.Select(false, 0, false, true, false) == MusicMode.None &&
      BackgroundMusic.Select(false, 2, true, false, false) == MusicMode.None &&
      BackgroundMusic.Select(false, 3, false, false, true) == MusicMode.None &&
      BackgroundMusic.Select(false, 1, false, false, true) == MusicMode.None,
    "Mission music should stop when the player loses or completes a level.");
foreach (var asset in new[]
{
    (Name: "architecture-sheet.png", Width: 960, Height: 768, HasAlpha: true),
    (Name: "objects-sheet.png", Width: 960, Height: 768, HasAlpha: true),
    (Name: "props-sheet-1.png", Width: 1152, Height: 768, HasAlpha: true),
    (Name: "props-sheet-2.png", Width: 1152, Height: 768, HasAlpha: true),
    (Name: "props-sheet-3.png", Width: 1152, Height: 768, HasAlpha: true),
    (Name: "city-skyline.png", Width: 2172, Height: 724, HasAlpha: false),
    (Name: "title-screen.png", Width: 1365, Height: 768, HasAlpha: false),
    (Name: "credits-screen.png", Width: 1365, Height: 768, HasAlpha: false),
    (Name: "level-complete.png", Width: 1365, Height: 768, HasAlpha: false),
    (Name: "level-complete-font.png", Width: 608, Height: 40, HasAlpha: true)
})
{
    var path = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", asset.Name);
    Check(File.Exists(path), "Every environment sheet must be included in the output.");
    using var stream = File.OpenRead(path);
    var header = new byte[26];
    stream.ReadExactly(header);
    Check(header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
          System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)) == asset.Width &&
          System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)) == asset.Height &&
          (!asset.HasAlpha || header[25] == 6),
        "Environment sheets must preserve their expected PNG dimensions and transparency.");
}
Check(GetawayCarAnimation.Frame(null) == new GetawayCarFrame(0, 0) &&
      GetawayCarAnimation.Frame(0.2f) == new GetawayCarFrame(1, 2) &&
      GetawayCarAnimation.Frame(0.7f) == new GetawayCarFrame(1, 3) &&
      GetawayCarAnimation.Frame(GameRules.GetawayEntryDuration) == new GetawayCarFrame(0, 1),
    "The car should open and close its door before switching on its headlights.");
Check(GetawayCarAnimation.Frame(1f).Row == 2 &&
      GetawayCarAnimation.Frame(1f) != GetawayCarAnimation.Frame(1.15f),
    "The moving car should cycle through its driving frames.");
Check(production.State.IsIntroActive && production.State.FloorCount == 10 && production.State.FloorPosition == 9 &&
      production.State.PlayerX == 100f,
    "The production mission should begin with a parachute arrival on the top floor.");
var introStart = ParachuteIntro.Frame(0f, production.State.PlayerX, production.State.FloorCount);
var introMidpoint = ParachuteIntro.Frame(GameRules.ParachuteDescentDuration / 2f, production.State.PlayerX, production.State.FloorCount);
var introLanding = ParachuteIntro.Frame(GameRules.ParachuteDescentDuration, production.State.PlayerX, production.State.FloorCount);
var introEntered = ParachuteIntro.Frame(
    GameRules.ParachuteDescentDuration + GameRules.RoofEntryDuration, production.State.PlayerX, production.State.FloorCount);
var introFinished = ParachuteIntro.Frame(GameRules.IntroDuration, production.State.PlayerX, production.State.FloorCount);
Check(introStart.ParachuteVisible && introStart.Y + introStart.CameraOffset - ParachuteIntro.CanopyOffset >= 45f &&
      introMidpoint.Y > introStart.Y && introLanding.Y == GameRules.RoofY(production.State.FloorCount) && !introLanding.ParachuteVisible,
    "The parachute should be visible below the HUD while the hero descends to the roof.");
Check(introEntered.Y == GameRules.FloorY(production.State.FloorCount - 1) &&
      introFinished.CameraOffset == WorldCamera.Offset(introEntered.Y) && introFinished.Y == introEntered.Y,
    "The roof entry should finish on the top floor before the camera returns to the gameplay view.");
var originalGuardPositions = production.State.Enemies.Select(enemy => enemy.X).ToArray();
var introInput = new GameInput(1, true, false, true, false, true, true);
production.Update(introInput, GameRules.ParachuteDescentDuration);
Check(production.State.IsIntroActive && production.State.FloorPosition == production.State.FloorCount - 1 &&
      production.State.PlayerX == 100f && production.State.Shots.Count == 0 &&
      production.State.Enemies.Select(enemy => enemy.X).SequenceEqual(originalGuardPositions),
    "Controls and guards should remain paused during the parachute arrival.");
production.Update(introInput, GameRules.RoofEntryDuration + GameRules.IntroCameraDuration - 0.01f);
Check(production.State.IsIntroActive && production.State.Shots.Count == 0,
    "Gameplay should remain paused through roof entry and the camera transition.");
production.Update(introInput, 0.02f);
Check(!production.State.IsIntroActive && production.State.PlayerX == 100f && production.State.Shots.Count == 0,
    "Finishing the intro should not apply controls from the transition frame.");
production.Update(new GameInput(1, false, false, false, false), 0.1f);
Check(production.State.PlayerX > 100f, "Controls should work normally after the arrival.");
production.Reset();
Check(production.State.IsIntroActive && production.State.IntroElapsed == 0f &&
      production.State.FloorPosition == production.State.FloorCount - 1 && production.State.PlayerX == 100f,
    "Restarting should replay the arrival and restore the top-floor starting point.");

var topStartLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(4, 200f, 200f, 200f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    PlayerStart = new PlayerStartDefinition(4, 100f, true)
};
var rejectedInvalidStart = false;
try
{
    var invalidStart = topStartLevel with { PlayerStart = new PlayerStartDefinition(3, 100f, true) };
    _ = CreateService(new FixedLevel(invalidStart));
}
catch (ArgumentException)
{
    rejectedInvalidStart = true;
}
Check(rejectedInvalidStart, "A rooftop parachute arrival requires the top floor.");
var topGame = new GameApi(CreateService(new FixedLevel(topStartLevel)));
topGame.Update(new GameInput(0, false, false, false, false), GameRules.IntroDuration);
Advance(topGame, 95);
Check(topGame.State.Lives == 2 && topGame.State.FloorPosition == 4f &&
      topGame.State.PlayerX == 100f && !topGame.State.IsIntroActive,
    "After losing a life, the player should return to the top without replaying the intro.");

var intelPickupLevel = new LevelDefinition(
    new[]
    {
        new DoorDefinition(0, 100f), new DoorDefinition(0, 100f),
        new DoorDefinition(0, 200f), new DoorDefinition(0, 200f), new DoorDefinition(0, 300f)
    },
    Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
var intelPickupGame = new GameApi(CreateService(new FixedLevel(intelPickupLevel)));
intelPickupGame.Update(default, 0f);
Check(intelPickupGame.State.Intel == 2 && intelPickupGame.State.Score == 200 &&
      intelPickupGame.State.IntelCollectedThisUpdate == 2 &&
      !intelPickupGame.State.AllIntelCollectedThisUpdate,
    "Each intel pickup should produce one sound event, including simultaneous pickups.");
intelPickupGame.Update(default, 0f);
Check(intelPickupGame.State.IntelCollectedThisUpdate == 0,
    "Remaining at a collected door must not replay the pickup sound.");
intelPickupGame.Update(new GameInput(1, false, false, false, false), 100f / 210f);
Check(intelPickupGame.State.Intel == 4 && intelPickupGame.State.Score == 400 &&
      intelPickupGame.State.IntelCollectedThisUpdate == 2 &&
      intelPickupGame.State.AllIntelCollectedThisUpdate,
    "Reaching the required total should trigger the final-intel sound alongside other simultaneous pickups.");
intelPickupGame.Update(default, 0f);
Check(!intelPickupGame.State.AllIntelCollectedThisUpdate,
    "The final-intel sound must not replay while remaining at the door.");
intelPickupGame.Update(new GameInput(1, false, false, false, false), 100f / 210f);
Check(intelPickupGame.State.Intel == 5 && intelPickupGame.State.Score == 500 &&
      intelPickupGame.State.IntelCollectedThisUpdate == 1 &&
      !intelPickupGame.State.AllIntelCollectedThisUpdate,
    "Additional pickups after completing the objective must not replay the final-intel sound.");
intelPickupGame.Reset();
Check(intelPickupGame.State.Score == 0 && intelPickupGame.State.IntelCollectedThisUpdate == 0 &&
      !intelPickupGame.State.AllIntelCollectedThisUpdate,
    "Resetting a mission must clear pickup events.");
intelPickupGame.Update(default, 0f);
Check(intelPickupGame.State.IntelCollectedThisUpdate == 2 && !intelPickupGame.State.AllIntelCollectedThisUpdate,
    "Previously collected intel should produce pickup events again after a reset.");

var finalIntelLevel = new LevelDefinition(
    new[] { new DoorDefinition(0, 100f), new DoorDefinition(0, 100f), new DoorDefinition(0, 100f),
        new DoorDefinition(0, 200f) },
    Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
var finalIntelGame = new GameApi(CreateService(new FixedLevel(finalIntelLevel)));
finalIntelGame.Update(default, 0f);
finalIntelGame.Update(new GameInput(1, false, false, false, false), 100f / 210f);
Check(finalIntelGame.State.IntelCollectedThisUpdate == 1 && finalIntelGame.State.AllIntelCollectedThisUpdate,
    "The last individual pickup should trigger the final-intel sound instead of the regular ding.");
var moreIntelGame = new GameApi(CreateService(new FixedLevel(intelPickupLevel with { RequiredIntel = 5 })));
moreIntelGame.Update(default, 0f);
moreIntelGame.Update(new GameInput(1, false, false, false, false), 100f / 210f);
Check(moreIntelGame.State.Intel == 4 && !moreIntelGame.State.AllIntelCollectedThisUpdate,
    "Four files must not complete a mission that requires five.");
moreIntelGame.Update(new GameInput(1, false, false, false, false), 100f / 210f);
Check(moreIntelGame.State.Intel == 5 && moreIntelGame.State.AllIntelCollectedThisUpdate,
    "The final-intel cue must follow the actual objective count.");
var lockedGetawayLevel = intelPickupLevel with
{
    Doors = new[] { new DoorDefinition(0, 100f), new DoorDefinition(0, 100f),
        new DoorDefinition(0, 100f), new DoorDefinition(0, 100f), new DoorDefinition(1, 100f) },
    RequiredIntel = 5
};
var lockedGetaway = new GameApi(CreateService(new FixedLevel(lockedGetawayLevel)));
lockedGetaway.Update(default, 0f);
WalkTo(lockedGetaway, 880f);
Check(lockedGetaway.State.Intel == 4 && !lockedGetaway.State.IsGetawayActive,
    "The getaway must remain locked until every required file is collected.");

var game = CreateGame();
game.Update(new GameInput(0, false, false, true, false), 0f);
Check(game.State.ShotsFiredThisUpdate == 1, "An accepted player shot should produce one sound event.");
game.Update(new GameInput(0, false, false, true, false), 0.1f);
Check(game.State.ShotsFiredThisUpdate == 0, "A shot rejected during cooldown must not produce a sound event.");
game.Reset();
Check(game.State.ShotsFiredThisUpdate == 0, "Resetting a mission must clear old sound events.");
var simultaneousShotsLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(0, 200f, 200f, 200f, false), new EnemyDefinition(0, 300f, 300f, 300f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
var simultaneousShotsGame = new GameApi(CreateService(new FixedLevel(simultaneousShotsLevel)));
simultaneousShotsGame.Update(new GameInput(0, false, false, true, false), 1f);
Check(simultaneousShotsGame.State.ShotsFiredThisUpdate == 3 &&
      simultaneousShotsGame.State.Enemies.Any(enemy => enemy.Defeated),
    "Every simultaneous player and guard shot must produce an event, even when a projectile hits immediately.");
simultaneousShotsGame.Update(default, 0f);
Check(simultaneousShotsGame.State.ShotsFiredThisUpdate == 0, "Shot events must not replay on later updates.");

game = CreateGame();
Check(CharacterAnimation.Player(game.State).Row == 0,
    "An idle hero should use the hero sheet's idle animation.");
Advance(game, 50);
Check(game.State.Shots.Count == 0, "Guard should have a reaction delay.");
Check(!game.State.Enemies.Single().Moving, "A stationary guard should not use a movement animation.");
Advance(game, 7);
var shot = game.State.Shots.Single();
Check(shot.Owner == ShotOwner.Enemy && shot.Direction == -1, "Guard should fire toward the player.");
Check(game.State.Enemies.Single().LastShotAt is float firedAt &&
      game.State.AnimationTime - firedAt < 0.18f,
    "A guard's firing event should be recorded when its shot is created.");
Check(CharacterAnimation.Guard(game.State.Enemies.Single(), game.State.AnimationTime)?.Row == 4 &&
      CharacterAnimation.Guard(game.State.Enemies.Single(), game.State.AnimationTime + 0.2f)?.Row == 0,
    "A guard should briefly use its firing frames, then return to idle.");
var shotX = shot.X;
Advance(game, 1);
Check(shot.X < shotX, "Enemy shot should travel toward the player.");
Advance(game, 35);
Check(game.State.Lives == 2, "Standing player should take damage from an enemy shot.");
game.Reset();
Check(game.State.Enemies.Single().LastShotAt is null &&
      CharacterAnimation.Guard(game.State.Enemies.Single(), game.State.AnimationTime)?.Row == 0,
    "Reset should clear a guard's firing animation.");

game = CreateGame(enemyFloor: 1);
game.Update(new GameInput(1, false, false, false, false), 0.1f);
Check(CharacterAnimation.Player(game.State).Row == 2, "A moving hero should use the running frames.");
game.Update(new GameInput(0, false, false, false, true), 0.1f);
Check(CharacterAnimation.Player(game.State) is { Row: 4, Column: 0, Pose: CharacterPose.Crouching },
    "A crouching hero should use a crouched frame.");

game = CreateGame(enemyX: 50f);
Advance(game, 56);
shot = game.State.Shots.Single();
Check(shot.Owner == ShotOwner.Enemy && shot.Direction == 1, "Guard should also fire to the right.");

game = CreateGame();
Advance(game, 95, crouch: true);
Check(game.State.Lives == 3 && game.State.Crouching, "Crouching should let enemy shots pass overhead.");
game.Update(new GameInput(0, false, false, false, false), 0);
Check(!game.State.Crouching, "Releasing crouch should make the player stand.");

Check(Math.Abs(GameRules.LowShotProbability(1) - 0.05) < 1e-12 &&
      Math.Abs(GameRules.LowShotProbability(50) - 0.45) < 1e-12 &&
      Math.Abs(GameRules.LowShotProbability(100) - 0.45) < 1e-12 &&
      Enumerable.Range(1, 49).All(level =>
          GameRules.LowShotProbability(level) < GameRules.LowShotProbability(level + 1)),
    "Low-shot probability must rise from 5% on level 1 to 45% on level 50, then remain capped.");
foreach (var (level, roll, shouldShootLow) in new[]
{
    (1, 0.049, true), (1, 0.05, false),
    (50, 0.449, true), (50, 0.45, false),
    (100, 0.449, true), (100, 0.45, false)
})
{
    var shootingGame = CreateShootingGame(level, roll);
    Advance(shootingGame, 55);
    var guard = shootingGame.State.Enemies.Single();
    if (shouldShootLow)
    {
        Check(guard.IsCrouching && shootingGame.State.Shots.Count == 0 &&
              CharacterAnimation.Guard(guard, shootingGame.State.AnimationTime)?.Pose == CharacterPose.Crouching,
            "A low shot must be telegraphed by the guard crouching before firing.");
        Advance(shootingGame, 25);
        Check(shootingGame.State.Shots.Single().Height == GameRules.CrouchingShotHeight &&
              guard.IsCrouching &&
              CharacterAnimation.Guard(guard, shootingGame.State.AnimationTime) is
                  { Row: 4, Column: >= 2 and <= 3, Pose: CharacterPose.Crouching },
            "A low shot must fire at crouching height with the crouched shooting pose.");
    }
    else
    {
        Check(!guard.IsCrouching &&
              shootingGame.State.Shots.Single().Height == GameRules.StandingShotHeight,
            "A roll at or above the threshold must produce a normal standing shot.");
    }
}
var crouchedTarget = CreateShootingGame(1, 0);
Advance(crouchedTarget, 80, crouch: true);
for (var frame = 0; frame < 60 && crouchedTarget.State.Lives == 3; frame++)
    crouchedTarget.Update(new GameInput(0, false, false, false, true), 1f / 60f);
Check(crouchedTarget.State.Lives == 2,
    "Crouching must not avoid a low enemy shot.");
var jumpingTarget = CreateShootingGame(1, 0);
Advance(jumpingTarget, 80);
jumpingTarget.Update(new GameInput(0, false, false, false, false, Jump: true), 1f / 60f);
Advance(jumpingTarget, 25);
Check(jumpingTarget.State.Lives == 3 && jumpingTarget.State.Shots.All(shot =>
        shot.Owner != ShotOwner.Enemy || shot.X < jumpingTarget.State.PlayerX),
    "Jumping over a low shot must avoid damage as the projectile passes.");
var crouchedGuardGame = CreateShootingGame(1, 0);
Advance(crouchedGuardGame, 55);
var crouchedGuard = crouchedGuardGame.State.Enemies.Single();
crouchedGuardGame.Update(new GameInput(0, false, false, true, false), 0f);
crouchedGuardGame.Update(default, 0.3f);
Check(crouchedGuard.IsCrouching && !crouchedGuard.Defeated,
    "A standing-height player shot must pass over a crouching guard.");
crouchedGuardGame.Update(new GameInput(0, false, false, true, true), 0f);
crouchedGuardGame.Update(default, 0.17f);
Check(crouchedGuard.Defeated,
    "A crouching-height player shot must be able to hit a crouching guard.");
crouchedGuardGame.Reset();
Check(!crouchedGuardGame.State.Enemies.Single().IsCrouching,
    "Resetting a mission must clear guard crouching and pending low shots.");
var interruptedRolls = new SequenceRandom(0, 0.99);
var interruptedLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(0, 200f, 200f, 200f, false) },
    new[] { new LightDefinition(0, 150f) }, Array.Empty<EscalatorDefinition>());
var interruptedGame = new GameApi(new GameService(new FixedLevel(interruptedLevel),
    new MemoryProgressRepository(), random: interruptedRolls));
Advance(interruptedGame, 55);
interruptedGame.Update(new GameInput(0, false, false, false, false, Jump: true), 0.2f);
interruptedGame.Update(new GameInput(0, false, false, true, false), 0.05f);
interruptedGame.Update(default, 0.01f);
Check(interruptedGame.State.Enemies.Single().Blinded > 0f &&
      !interruptedGame.State.Enemies.Single().IsCrouching && interruptedRolls.Calls == 1,
    "A blinded guard must cancel its low-shot windup without choosing a different shot.");
for (var frame = 0; frame < 60 * 7 &&
     !interruptedGame.State.Shots.Any(projectile => projectile.Owner == ShotOwner.Enemy); frame++)
    interruptedGame.Update(default, 1f / 60f);
Check(interruptedRolls.Calls == 1 && interruptedGame.State.Shots.Single(projectile =>
        projectile.Owner == ShotOwner.Enemy).Height == GameRules.CrouchingShotHeight,
    "An interrupted low shot must remain low when the guard can fire again.");

game = CreateGame(enemyFloor: 1);
Advance(game, 180);
Check(game.State.Shots.Count == 0, "Guards should not fire at players on other floors.");

game = CreateGame();
game.Update(new GameInput(0, false, false, true, true), 0);
shot = game.State.Shots.Single();
Check(shot.Owner == ShotOwner.Player && shot.Height == GameRules.CrouchingShotHeight,
    "Crouched player shots should use crouching height.");
Check(game.State.LastPlayerShotAt == 0f, "The player's firing event should be recorded when the shot is created.");
Check(CharacterAnimation.Player(game.State) is { Row: 4, Column: >= 2 and <= 3, Pose: CharacterPose.Crouching },
    "A crouching shot should use the crouched firing frames.");
game.Update(new GameInput(0, false, false, true, true), 0.1f);
Check(game.State.LastPlayerShotAt == 0f, "A rejected shot during cooldown should not restart the firing event.");
Advance(game, 20, crouch: true);
Check(game.State.Enemies.Single().Defeated && game.State.Score == 0 &&
      game.State.Enemies.Single().DefeatedAt is not null,
    "Crouched shots should defeat guards and record when they were defeated.");
Check(CharacterAnimation.Guard(game.State.Enemies.Single(), game.State.AnimationTime)?.Row == 5 &&
      CharacterAnimation.Guard(game.State.Enemies.Single(), game.State.AnimationTime + 1f) is null,
    "A defeated guard should play its defeat frames and then disappear.");
Check(game.State.Lives == 3, "Player shots should not damage the player.");

game = CreateGame();
game.Update(new GameInput(0, false, false, true, false), 0.4f);
Check(game.State.Enemies.Single().Defeated && game.State.EnemiesDefeatedThisUpdate == 1 &&
      game.State.Score == 0,
    "A bullet hitting a guard should produce one grunt event.");
Check(CharacterAnimation.Player(game.State) is { Row: 4, Column: >= 4 and <= 5, Pose: CharacterPose.Standing },
    "A standing shot should use the hero's standing firing frames.");
game.Update(default, 0f);
Check(game.State.EnemiesDefeatedThisUpdate == 0, "A grunt event must not replay on later updates.");
Advance(game, 60);
Check(game.State.Shots.Count == 0, "Defeated guards should not fire.");

game.Reset();
Check(!game.State.Crouching && game.State.Shots.Count == 0 && game.State.LastPlayerShotAt is null &&
      game.State.Enemies.Single().DefeatedAt is null && game.State.Enemies.Single().LastShotAt is null,
    "Reset should restore stance and clear shots and action history.");

var simultaneousHitsLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(0, 550f, 550f, 550f, false), new EnemyDefinition(0, 650f, 650f, 650f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
var simultaneousHitsGame = new GameApi(CreateService(new FixedLevel(simultaneousHitsLevel)));
simultaneousHitsGame.Update(new GameInput(0, false, false, true, false), 0f);
Check(simultaneousHitsGame.State.EnemiesDefeatedThisUpdate == 0, "Firing without a hit must not produce a grunt.");
simultaneousHitsGame.Update(default, 0.28f);
simultaneousHitsGame.Update(new GameInput(0, false, false, true, false), 0.3f);
simultaneousHitsGame.Update(default, 0.7f);
Check(simultaneousHitsGame.State.Enemies.All(enemy => enemy.Defeated) &&
      simultaneousHitsGame.State.Score == 0 &&
      simultaneousHitsGame.State.EnemiesDefeatedThisUpdate == 2,
    "Simultaneous bullet hits should each produce a grunt event.");
simultaneousHitsGame.Reset();
Check(simultaneousHitsGame.State.EnemiesDefeatedThisUpdate == 0, "Resetting a mission must clear grunt events.");

game = CreateGame(enemyX: 300f);
game.Update(new GameInput(0, false, false, true, false), 0.4f);
var defeatedGuard = game.State.Enemies.Single();
game.Update(new GameInput(0, false, false, false, true), GameRules.RespawnDelay - 0.1f);
Check(defeatedGuard.Defeated, "A guard should remain defeated until the respawn delay has elapsed.");
game.Update(new GameInput(0, false, false, false, true), 0.11f);
Check(!defeatedGuard.Defeated && defeatedGuard.X == 300f && defeatedGuard.FloorPosition == 0f,
    "A defeated guard should return to its original open spawn point.");
var fasterRespawn = new GameApi(new GameService(new TestLevel(0, 300f), new MemoryProgressRepository(), true));
fasterRespawn.StartSelectedLevel(46);
fasterRespawn.Update(new GameInput(0, false, false, true, false), 0.4f);
var laterGuard = fasterRespawn.State.Enemies.Single();
var laterDelay = GameRules.RespawnDelayForLevel(46);
Check(laterGuard.Defeated, "The later-level guard must first be defeated.");
fasterRespawn.Update(new GameInput(0, false, false, false, true), laterDelay - 0.1f);
Check(laterGuard.Defeated, "Later guards must not respawn before their shorter delay.");
fasterRespawn.Update(new GameInput(0, false, false, false, true), 0.11f);
Check(!laterGuard.Defeated && laterDelay < GameRules.RespawnDelay,
    "Later guards must actually respawn faster when their entrance is clear.");

game = CreateGame();
game.Update(new GameInput(0, false, false, true, false), 0.4f);
game.Update(new GameInput(1, false, false, false, false), 100f / 210f);
game.Update(new GameInput(0, false, false, false, true), GameRules.RespawnDelay + 0.1f);
Check(game.State.Enemies.Single().Defeated, "A guard should not respawn near the player.");
game.Update(new GameInput(1, false, false, false, false), GameRules.SpawnSafetyRadius / 210f);
Check(game.State.Enemies.Single().Defeated, "The safety radius boundary must remain protected.");
game.Update(new GameInput(1, false, false, false, false), 1f / 210f);
Check(!game.State.Enemies.Single().Defeated, "A guard should respawn once its entrance is clear.");

var nearbyFloorLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(0, 200f, 200f, 200f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(nearbyFloorLevel)));
game.Update(new GameInput(0, false, false, true, false), 0.4f);
game.Update(new GameInput(1, false, false, false, false), 396f / 210f);
game.Update(new GameInput(0, true, false, false, false), 1f / GameRules.ElevatorSpeed);
game.Update(new GameInput(-1, false, false, false, false), 296f / 210f);
game.Update(default, GameRules.RespawnDelay);
Check(game.State.Enemies[0].Defeated,
    "A nearby hero on the adjacent floor should also prevent respawning.");
game.Update(new GameInput(-1, false, false, false, false), 152f / 210f);
Check(!game.State.Enemies[0].Defeated,
    "A guard can respawn once the hero is outside the radius on an adjacent floor.");

var liftRespawnLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(2, 470f, 470f, 470f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    PlayerStart = new PlayerStartDefinition(2, 100f)
};
game = new GameApi(CreateService(new FixedLevel(liftRespawnLevel)));
game.Update(new GameInput(0, false, false, true, false), 0.7f);
Check(game.State.Enemies[0].Defeated, "The lift proximity check must start with a defeated guard.");
game.Update(new GameInput(1, false, false, false, false), 367f / 210f);
game.Update(new GameInput(0, true, false, false, false), 2f / GameRules.ElevatorSpeed);
game.Update(new GameInput(1, false, false, false, false), 29f / 210f);
game.Update(new GameInput(0, false, true, false, false), 2f / GameRules.ElevatorSpeed);
Check(game.State.FloorPosition == 0f, "The hero should reach the ground in the lift.");
game.Update(default, 10f);
Check(game.State.Enemies[0].Defeated, "The respawn delay should still be running.");
game.Update(new GameInput(0, true, false, false, false), 1f);
Check(game.State.Enemies[0].Defeated && game.State.FloorPosition > 1f,
    "A guard must not respawn when the lift brings the hero into the safety radius in the same update.");

var spawnLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 200f, 200f, 200f, false),
        new EnemyDefinition(0, 600f, 600f, 600f, false)
    },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(spawnLevel)));
game.Update(new GameInput(0, false, false, true, false), 0.4f);
game.Update(new GameInput(0, false, false, false, false, Interact: true), 0f);
Check(game.State.SpawnPoints.All(point => !point.Closed), "An entrance cannot be sealed from a distance.");
game.Update(new GameInput(1, false, false, false, false), 70f / 210f);
Check(game.State.SpawnPoints.All(point => !point.Closed), "Approaching an entrance should not seal it automatically.");
game.Update(new GameInput(0, false, false, false, false, Interact: true), 0f);
Check(game.State.SpawnPoints[0].Closed && !game.State.SpawnPoints[1].Closed &&
      game.State.Score == GameRules.SealedEntranceScore,
    "Interaction should close only the nearby entrance.");
game.Update(new GameInput(0, false, false, false, false, Interact: true), 0f);
Check(game.State.Score == GameRules.SealedEntranceScore,
    "An already sealed entrance should not award score again.");
Advance(game, (int)((GameRules.RespawnDelay + 1f) * 60), crouch: true);
Check(game.State.Enemies[0].Defeated && !game.State.Enemies[1].Defeated,
    "A guard must not respawn at a different open entrance.");
game.Reset();
Check(game.State.SpawnPoints.All(point => !point.Closed) &&
      game.State.Enemies.All(enemy => !enemy.Defeated),
    "Reset should reopen entrances and restore guards.");

game = CreateGame();
game.Update(new GameInput(1, false, false, false, false, Interact: true), 70f / 210f);
Check(game.State.SpawnPoints.Single().Closed && !game.State.Enemies.Single().Defeated &&
      game.State.Score == GameRules.SealedEntranceScore,
    "Sealing an entrance should not defeat its living guard.");
game.Update(new GameInput(0, false, false, true, false), 0.02f);
Advance(game, (int)((GameRules.RespawnDelay + 1f) * 60), crouch: true);
Check(game.State.Enemies.Single().Defeated, "A guard defeated after its entrance is sealed must not respawn.");

var sharedSpawnLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 200f, 200f, 200f, false),
        new EnemyDefinition(0, 200f, 200f, 200f, false)
    },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(sharedSpawnLevel)));
game.Update(new GameInput(0, false, false, true, false), 0.4f);
game.Update(new GameInput(1, false, false, false, false), 70f / 210f);
game.Update(new GameInput(0, false, false, true, false, Interact: true), 0.02f);
Advance(game, (int)((GameRules.RespawnDelay + 1f) * 60), crouch: true);
Check(game.State.SpawnPoints.Count == 1 && game.State.SpawnPoints[0].Closed &&
      game.State.Enemies.All(enemy => enemy.Defeated),
    "One sealed entrance should prevent all guards assigned to that location from respawning.");

var unsealableLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(0, 100f, 100f, 200f, CanSealEntrance: false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    PlayerStart = new PlayerStartDefinition(0, 140f)
};
var unsealableGame = new GameApi(CreateService(new FixedLevel(unsealableLevel)));
unsealableGame.Update(new GameInput(0, false, false, false, false, Interact: true), 0f);
Check(!unsealableGame.State.SpawnPoints.Single().CanSeal &&
      !unsealableGame.State.SpawnPoints.Single().Closed && unsealableGame.State.Score == 0,
    "An unsealable entrance should remain open and award no sealing points.");

game = CreateGame();
game.Update(new GameInput(0, false, false, false, true, true), 0.1f);
Check(game.State.JumpHeight == 0f && game.State.Crouching, "The player must stand before jumping.");

game = CreateGame(enemyX: 180f);
game.Update(new GameInput(1, false, false, false, false, true), 0.25f);
Check(CharacterAnimation.Player(game.State).Pose == CharacterPose.Jumping,
    "A jumping hero should use the jump frames.");
game.Update(new GameInput(1, false, false, false, false, true), 0.03f);
Check(game.State.JumpHeight > GameRules.GuardContactHeight && game.State.Lives == 3,
    "Jumping should carry the player over a guard without a second jump.");
Check(game.State.JumpHeight + GameRules.JumpingHeight <= GameRules.CeilingHeight,
    "The player's head should remain below the ceiling.");
var jumpHeight = game.State.JumpHeight;
game.Update(new GameInput(-1, false, false, false, true, true), 0.1f);
Check(game.State.JumpHeight < jumpHeight && !game.State.Crouching,
    "A jump cannot be restarted or crouched during its descent.");
Advance(game, 20);
Check(game.State.JumpHeight == 0f, "The player should land after a jump.");

game = CreateGame();
Advance(game, 56);
game.Update(new GameInput(0, false, false, false, false, true), 1f / 60f);
Advance(game, 20);
Check(game.State.Lives == 3 && game.State.JumpHeight > GameRules.StandingShotHeight,
    "Jumping over an incoming shot should avoid damage.");

var emptyLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(),
    Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(emptyLevel)));
game.Update(new GameInput(0, false, false, false, false, true), 0);
var highestJump = 0f;
for (var frame = 0; frame < 80; frame++)
{
    Advance(game, 1);
    highestJump = Math.Max(highestJump, game.State.JumpHeight);
    Check(game.State.JumpHeight + GameRules.JumpingHeight <= GameRules.CeilingHeight,
        "The player's jumping sprite must stay below the ceiling throughout the jump.");
}
Check(highestJump > GameRules.StandingShotHeight, "A ceiling-limited jump should still clear enemy shots.");
game.Reset();
game.Update(new GameInput(1, false, false, false, false), 396f / 210f);
game.Update(new GameInput(0, true, false, false, false), 0.2f);
var elevatorFloor = game.State.FloorPosition;
game.Update(new GameInput(0, false, false, false, false, true), 0.1f);
Check(game.State.JumpHeight == 0f && game.State.FloorPosition < elevatorFloor &&
      Math.Abs(game.State.FloorPosition - game.State.ElevatorFloorPosition) < 0.001f,
    "Jumping should not start between floors.");
game.Update(new GameInput(0, false, true, false, false), 0.2f);
game.Update(new GameInput(0, true, false, false, false, true), 0.1f);
Check(game.State.JumpHeight > 0f && game.State.FloorPosition == 0f,
    "Jumping from a stopped elevator should not move the elevator.");

game = new GameApi(CreateService(new FixedLevel(emptyLevel)));
game.Update(new GameInput(1, false, false, false, false), 396f / 210f);
game.Update(new GameInput(0, true, false, false, false), 0.4f);
game.Update(new GameInput(0, false, false, false, false), 0.5f);
Check(game.State.FloorPosition == 1f && game.State.ElevatorFloorPosition == 1f,
    "Releasing the elevator control should align it with the nearest floor.");
game.Update(new GameInput(-1, false, false, false, false), 0.2f);
Check(game.State.PlayerX < GameRules.ElevatorX - 25f && game.State.FloorPosition == 1f,
    "The player should be able to leave after the car reaches a floor.");

var autonomousLiftLevel = emptyLevel with
{
    FloorCount = 3,
    TimeLimitSeconds = 120f,
    Enemies = new[] { new EnemyDefinition(1, GameRules.ElevatorX, GameRules.ElevatorX, GameRules.ElevatorX, false) },
    Elevators = new[] { new ElevatorDefinition(0, 2, 2) }
};
var autonomousLiftGame = new GameApi(CreateService(new FixedLevel(autonomousLiftLevel)));
autonomousLiftGame.Update(default, 7f);
Check(autonomousLiftGame.State.Elevators[0].FloorPosition < 2f &&
      autonomousLiftGame.State.Enemies.Single().Defeated,
    "An unattended lift should patrol after waiting and crush a guard standing beneath it.");

var playerCallLevel = emptyLevel with
{
    FloorCount = 3,
    TimeLimitSeconds = 120f,
    Elevators = new[] { new ElevatorDefinition(0, 2, 2) }
};
var playerCallGame = new GameApi(CreateService(new FixedLevel(playerCallLevel)));
playerCallGame.Update(new GameInput(1, false, false, false, false), 356f / 210f);
playerCallGame.Update(default, 8f);
Check(playerCallGame.State.ElevatorFloorPosition == 2f,
    "A lift should pause its idle patrol while the player waits at its call button.");
playerCallGame.Update(new GameInput(0, true, false, false, false), 2f / GameRules.ElevatorSpeed);
Check(playerCallGame.State.ElevatorFloorPosition == 0f,
    "A player's call should retain control of the lift after an idle pause.");

var persistentCallGame = new GameApi(CreateService(new FixedLevel(playerCallLevel)));
persistentCallGame.Update(new GameInput(1, false, false, false, false), 356f / 210f);
persistentCallGame.Update(new GameInput(0, true, false, false, false), 0.1f);
Check(persistentCallGame.State.ElevatorFloorPosition < 2f &&
      persistentCallGame.State.ElevatorFloorPosition > 0f,
    "A brief call should start the selected elevator towards the calling floor.");
persistentCallGame.Update(new GameInput(-1, false, false, false, false), 1.5f);
Check(persistentCallGame.State.PlayerX < GameRules.ElevatorX - GameRules.ElevatorCallRadius &&
      persistentCallGame.State.ElevatorFloorPosition == 0f,
    "A called elevator must reach the calling floor after the player walks away and releases the button.");
persistentCallGame.Update(default, 1f);
Check(persistentCallGame.State.ElevatorFloorPosition == 0f,
    "A completed call should stop at its destination rather than continuing past it.");

var queuedCallLevel = playerCallLevel with
{
    FloorCount = 10,
    Elevators = new[] { new ElevatorDefinition(0, 9, 9) },
    Escalators = new[] { new EscalatorDefinition(0, 400f, 400f) }
};
var queuedCallGame = new GameApi(CreateService(new FixedLevel(queuedCallLevel)));
queuedCallGame.Update(new GameInput(1, false, false, false, false), 356f / 210f);
queuedCallGame.Update(new GameInput(0, true, false, false, false), 0.1f);
queuedCallGame.Update(new GameInput(-1, false, false, false, false), 56f / 210f);
queuedCallGame.Update(new GameInput(0, true, false, false, false), 2f);
queuedCallGame.Update(new GameInput(1, false, false, false, false), 56f / 210f);
queuedCallGame.Update(new GameInput(0, true, false, false, false), 0.1f);
Check(queuedCallGame.State.FloorPosition == 1f && queuedCallGame.State.ElevatorFloorPosition > 1f,
    "The second call should be made from another floor before the first call is served.");
queuedCallGame.Update(default, queuedCallGame.State.ElevatorFloorPosition / GameRules.ElevatorSpeed + 0.01f);
Check(queuedCallGame.State.ElevatorFloorPosition == 0f,
    "A later call must not replace an earlier outstanding call.");
queuedCallGame.Update(default, 1f / GameRules.ElevatorSpeed + 0.01f);
Check(queuedCallGame.State.ElevatorFloorPosition == 1f,
    "The elevator must serve the second call after reaching the first floor.");

var independentCallsLevel = playerCallLevel with
{
    FloorCount = 5,
    Elevators = new[] { new ElevatorDefinition(0, 4, 4, 335f), new ElevatorDefinition(0, 4, 4, 645f) }
};
var independentCallsGame = new GameApi(CreateService(new FixedLevel(independentCallsLevel)));
independentCallsGame.Update(new GameInput(1, false, false, false, false), 195f / 210f);
independentCallsGame.Update(new GameInput(0, true, false, false, false), 0.1f);
independentCallsGame.Update(new GameInput(1, false, false, false, false), 310f / 210f);
independentCallsGame.Update(new GameInput(0, true, false, false, false), 0.1f);
independentCallsGame.Update(new GameInput(1, false, false, false, false), 2.5f);
Check(independentCallsGame.State.Elevators.All(car => car.FloorPosition == 0f),
    "Calls to different elevators must remain independent after the player leaves both buttons.");

var resetCallGame = new GameApi(CreateService(new FixedLevel(playerCallLevel)));
resetCallGame.Update(new GameInput(1, false, false, false, false), 356f / 210f);
resetCallGame.Update(new GameInput(0, true, false, false, false), 0.1f);
resetCallGame.Reset();
resetCallGame.Update(default, 1f);
Check(resetCallGame.State.ElevatorFloorPosition == 2f,
    "Resetting a level must discard outstanding elevator calls.");

var escalatorLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(),
    new[] { new EscalatorDefinition(0, 140f, 260f) });
game = new GameApi(CreateService(new FixedLevel(escalatorLevel)));
game.Update(new GameInput(0, true, false, false, false), 0.1f);
Check(!game.State.IsOnEscalator && game.State.FloorPosition == 0f,
    "An escalator should not start when the player is away from its entrance.");
game.Update(new GameInput(1, false, false, false, false), 40f / 210f);
game.Update(new GameInput(0, true, false, false, false), 0.5f);
Check(game.State.IsOnEscalator && game.State.FloorPosition == 0.25f && game.State.PlayerX == 170f &&
      game.State.ElevatorFloorPosition == 0f,
    "The player should ride up the escalator without moving the elevator.");
game.Update(new GameInput(-1, false, false, false, false, true), 0.5f);
Check(game.State.IsOnEscalator && game.State.FloorPosition == 0.5f && game.State.PlayerX == 200f &&
      game.State.JumpHeight == 0f,
    "An escalator ride should continue smoothly without jumping or stepping off between floors.");
game.Update(new GameInput(0, false, false, true, false), 0f);
Check(game.State.Shots.Single().Owner == ShotOwner.Player,
    "The player should still be able to fire while riding an escalator.");
game.Update(new GameInput(0, false, false, false, false), 1f);
Check(!game.State.IsOnEscalator && game.State.FloorPosition == 1f && game.State.PlayerX == 260f,
    "The player should arrive at the upper landing even after releasing the control.");
game.Update(new GameInput(0, false, true, false, false), 0.5f);
Check(game.State.IsOnEscalator && game.State.FloorPosition == 0.75f && game.State.PlayerX == 230f,
    "The player should also be able to ride the escalator down.");
game.Update(new GameInput(0, false, false, false, false), 1.5f);
Check(!game.State.IsOnEscalator && game.State.FloorPosition == 0f && game.State.PlayerX == 140f,
    "A descending ride should finish at the lower landing.");

var reversedEscalatorLevel = escalatorLevel with
{
    Escalators = new[] { new EscalatorDefinition(0, 260f, 140f) }
};
game = new GameApi(CreateService(new FixedLevel(reversedEscalatorLevel)));
game.Update(new GameInput(1, false, false, false, false), 160f / 210f);
game.Update(new GameInput(0, true, false, false, false), 1f);
Check(game.State.IsOnEscalator && game.State.FloorPosition == 0.5f && game.State.PlayerX == 200f,
    "An escalator should also carry the player along a left-facing slope.");

var escalatorDoorLevel = escalatorLevel with
{
    Doors = new[] { new DoorDefinition(0, 200f) }
};
game = new GameApi(CreateService(new FixedLevel(escalatorDoorLevel)));
game.Update(new GameInput(1, false, false, false, false), 40f / 210f);
game.Update(new GameInput(0, true, false, false, false), 1f);
Check(game.State.Intel == 0 && !game.State.Doors[0].Collected,
    "A player halfway up an escalator should not collect a file on the floor below.");

var guardEscalatorLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 650f, 650f, 650f),
        new EnemyDefinition(4, 870f, 870f, 870f)
    },
    Array.Empty<LightDefinition>(),
    new[] { new EscalatorDefinition(0, 700f, 820f), new EscalatorDefinition(3, 700f, 820f) });
game = new GameApi(CreateService(new FixedLevel(guardEscalatorLevel)));
var guardAscended = false;
var guardDescended = false;
for (var frame = 0; frame < 60 * 15 && (!guardAscended || !guardDescended); frame++)
{
    Advance(game, 1, crouch: true);
    var ascending = game.State.Enemies[0];
    var descending = game.State.Enemies[1];
    if (ascending.IsOnEscalator && ascending.FloorPosition > 0f)
    {
        guardAscended = true;
        Check(Math.Abs(ascending.X - (700f + 120f * ascending.FloorPosition)) < 0.01f,
            "An ascending guard should stay on its escalator.");
    }
    if (descending.IsOnEscalator && descending.FloorPosition < 4f)
    {
        guardDescended = true;
        Check(Math.Abs(descending.X - (700f + 120f * (descending.FloorPosition - 3f))) < 0.01f,
            "A descending guard should stay on its escalator.");
    }
}
Check(guardAscended && guardDescended, "Guards should use nearby escalators in both directions.");

var independentRoutesLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(0, 650f, 650f, 650f) },
    Array.Empty<LightDefinition>(),
    new[] { new EscalatorDefinition(0, 140f, 260f), new EscalatorDefinition(0, 700f, 820f) });
game = new GameApi(CreateService(new FixedLevel(independentRoutesLevel)));
for (var frame = 0; frame < 60 * 10 && !game.State.Enemies[0].IsOnEscalator; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.Enemies[0].IsOnEscalator, "The guard should choose its nearby escalator.");
game.Update(new GameInput(1, false, false, false, false), 40f / 210f);
var guardBeforeRide = game.State.Enemies[0].FloorPosition;
game.Update(new GameInput(0, true, false, false, false), 0.5f);
Check(game.State.IsOnEscalator && game.State.Enemies[0].FloorPosition > guardBeforeRide &&
      game.State.ElevatorFloorPosition == 0f,
    "A player and a guard should be able to use different escalators independently.");
game.Reset();
Check(!game.State.IsOnEscalator && !game.State.Enemies[0].IsOnEscalator &&
      game.State.FloorPosition == 0f && game.State.Enemies[0].FloorPosition == 0f,
    "Reset should clear active player and guard escalator rides.");

var actualLevel = new LevelRepository().Load();
Check(Enumerable.Range(1, actualLevel.FloorCount - 2)
        .All(floor => actualLevel.Escalators.Any(escalator => escalator.LowerFloor == floor)),
    "The actual level should have escalators between adjacent floors above parking.");
var generatedLevels = new LevelRepository();
var hasAlternativeRoute = false;
var hasAscendingRight = false;
var hasAscendingLeft = false;
var hasSingleElevatorFloor = false;
var hasTwoElevatorFloor = false;
var hasThreeElevatorFloor = false;
for (var levelNumber = 1; levelNumber <= 25; levelNumber++)
{
    var level = generatedLevels.Load(levelNumber);
    var repeated = generatedLevels.Load(levelNumber);
    Check(level.Escalators.SequenceEqual(repeated.Escalators) &&
          level.Elevators.SequenceEqual(repeated.Elevators) &&
          level.Walls.SequenceEqual(repeated.Walls) &&
          level.Doors.SequenceEqual(repeated.Doors) &&
          level.Enemies.SequenceEqual(repeated.Enemies) &&
          level.Lights.SequenceEqual(repeated.Lights),
        "Replaying a level should reproduce the same generated layout.");
    Check(Enumerable.Range(1, level.FloorCount - 2)
            .All(floor => level.Escalators.Any(stair => stair.LowerFloor == floor)),
        "Every generated building must connect adjacent floors above parking with escalators.");
    for (var floor = 0; floor < level.FloorCount; floor++)
    {
        var servingElevators = level.Elevators
            .Where(car => floor >= car.BottomFloor && floor <= car.TopFloor).ToArray();
        Check(servingElevators.Length is >= 1 and <= 3,
            "Each floor must have at least one elevator and at most three.");
        hasSingleElevatorFloor |= servingElevators.Length == 1;
        hasTwoElevatorFloor |= servingElevators.Length == 2;
        hasThreeElevatorFloor |= servingElevators.Length == 3;
        for (var first = 0; first < servingElevators.Length; first++)
        for (var second = first + 1; second < servingElevators.Length; second++)
            Check(Math.Abs(servingElevators[first].X - servingElevators[second].X) >=
                  2 * GameRules.ElevatorCallRadius,
                "Elevators on the same floor must have independent call zones.");
        var landings = level.Escalators
            .Where(stair => stair.LowerFloor == floor || stair.LowerFloor + 1 == floor)
            .Select(stair => stair.LowerFloor == floor ? stair.LowerX : stair.UpperX)
            .ToArray();
        for (var first = 0; first < landings.Length; first++)
        for (var second = first + 1; second < landings.Length; second++)
            Check(Math.Abs(landings[first] - landings[second]) >= GameRules.EscalatorLandingSeparation,
                "All stair landings on the same floor must remain at least 100 pixels apart.");
    }
    hasAlternativeRoute |= level.Escalators.GroupBy(stair => stair.LowerFloor).Any(group => group.Count() > 1);
    hasAscendingRight |= level.Escalators.Any(stair => stair.UpperX > stair.LowerX);
    hasAscendingLeft |= level.Escalators.Any(stair => stair.UpperX < stair.LowerX);
    Check(level.Enemies.Count == 4 + (levelNumber - 1) * 2 &&
          level.Enemies.Select(enemy => enemy.Floor).Distinct().Count() == level.Enemies.Count &&
          level.Enemies.Count(enemy => !enemy.CanSealEntrance) == (level.Enemies.Count + 3) / 4,
        "Guard numbers should grow across distinct floors, with a predictable share of unsealable entrances.");
    Check(level.Doors.Count == level.RequiredIntel &&
          level.Doors.Select(door => door.Floor).Distinct().Count() == level.RequiredIntel &&
          level.Doors.All(door => level.Enemies.All(enemy =>
              enemy.Floor != door.Floor || Math.Abs(enemy.StartX - door.X) >= 80f)),
        "Generated objectives must be distributed and clear of guard entrances.");
    Check(level.Doors.All(door => door.Floor > 0) && level.Enemies.All(enemy => enemy.Floor > 0) &&
          level.Lights.Where(light => light.Floor == 0).All(light => light.Kind == LightKind.Lamp),
        "The parking level should use lamps and stay clear of file doors and guard entrances.");
    Check(level.Lights.All(light => level.Elevators.All(car =>
            light.Floor < car.BottomFloor || light.Floor > car.TopFloor || Math.Abs(light.X - car.X) >= 55f)) &&
          level.Doors.All(door => level.Elevators.All(car =>
            door.Floor < car.BottomFloor || door.Floor > car.TopFloor || Math.Abs(door.X - car.X) >= 55f)) &&
          level.Enemies.All(enemy => level.Elevators.All(car =>
            enemy.Floor < car.BottomFloor || enemy.Floor > car.TopFloor || Math.Abs(enemy.StartX - car.X) >= 55f)),
        "Lights, objectives, and guard entrances should not overlap their floor's shaft.");
    Check(level.Enemies.All(enemy => level.Escalators.All(escalator =>
        (enemy.Floor != escalator.LowerFloor && enemy.Floor != escalator.LowerFloor + 1) ||
        enemy.StartX < Math.Min(escalator.LowerX, escalator.UpperX) - GameRules.SpawnEscalatorClearance ||
        enemy.StartX > Math.Max(escalator.LowerX, escalator.UpperX) + GameRules.SpawnEscalatorClearance)),
        "Production entrances must be clear of all escalators on both connected floors.");
    _ = CreateService(new FixedLevel(level));
}
Check(hasAlternativeRoute && hasAscendingRight && hasAscendingLeft,
    "Generated buildings should include alternative routes and stairs in both directions.");
Check(hasSingleElevatorFloor && hasTwoElevatorFloor && hasThreeElevatorFloor,
    "Generated buildings should include floors with one, two, and three elevators.");
var wallLevelCount = 0;
LevelDefinition? detourLevel = null;
for (var number = 1; number <= 350; number++)
{
    var level = generatedLevels.Load(number);
    Check(level.Escalators.All(stair => stair.LowerFloor > 0) &&
          level.Elevators.Any(car => car.BottomFloor == 0 && car.TopFloor >= 1),
        "Parking must be reachable by elevator but have no escalator to the floor above.");
    Check(level.Walls.Count <= 1 && (number >= 4 || level.Walls.Count == 0),
        "Walls should be occasional, at most one per level, and never appear before level four.");
    Check(AllLocationsReachable(level), "Every generated file and the exit must be reachable.");
    _ = CreateService(new FixedLevel(level));
    if (level.Walls.Count == 0)
        continue;
    wallLevelCount++;
    detourLevel ??= level;
    var wall = level.Walls.Single();
    var car = level.Elevators.Single(item => item.BottomFloor <= wall.Floor && item.TopFloor >= wall.Floor);
    var door = level.Doors.Single(item => item.Floor == wall.Floor);
    var routes = level.Escalators.Where(item => item.LowerFloor == wall.Floor - 1).ToArray();
    Check((door.X - wall.X) * (car.X - wall.X) < 0f &&
          routes.Any(item => item.LowerX < wall.X && item.UpperX < wall.X) &&
          routes.Any(item => item.LowerX > wall.X && item.UpperX > wall.X),
        "Each wall should separate a file from its elevator, with a one-floor detour on both sides.");
}
Check(wallLevelCount >= 20 && wallLevelCount < 175 && detourLevel is not null,
    "Walls should appear on some, but not most, later levels.");

var wallMovement = new GameApi(CreateService(new FixedLevel(WallTestLevel(400f, Array.Empty<EnemyDefinition>()))));
wallMovement.Update(new GameInput(1, false, false, false, false), 2f);
Check(Math.Abs(wallMovement.State.PlayerX - 478f) < 0.001f,
    "A wall must stop movement even with a large update.");
wallMovement.Update(new GameInput(1, false, false, false, false, true), 0.1f);
Check(wallMovement.State.JumpHeight > 0f && Math.Abs(wallMovement.State.PlayerX - 478f) < 0.001f,
    "Jumping must not bypass a floor-to-ceiling wall.");
var wallFromRight = new GameApi(CreateService(new FixedLevel(WallTestLevel(600f, Array.Empty<EnemyDefinition>()))));
wallFromRight.Update(new GameInput(-1, false, false, false, false), 2f);
Check(Math.Abs(wallFromRight.State.PlayerX - 522f) < 0.001f,
    "A wall must also stop movement from the right.");

var guardsOnBothSides = new[]
{
    new EnemyDefinition(1, 450f, 450f, 450f, false),
    new EnemyDefinition(1, 600f, 600f, 600f, false)
};
var wallShots = new GameApi(CreateService(new FixedLevel(WallTestLevel(400f, guardsOnBothSides))));
wallShots.Update(new GameInput(0, false, false, true, false), 0.5f);
Check(wallShots.State.Enemies[0].Defeated && !wallShots.State.Enemies[1].Defeated,
    "A shot should hit a guard before the wall, not one beyond it.");
var blockedShot = new GameApi(CreateService(new FixedLevel(WallTestLevel(400f, guardsOnBothSides[1..]))));
blockedShot.Update(new GameInput(0, false, false, true, false), 0.5f);
Check(!blockedShot.State.Enemies[0].Defeated && blockedShot.State.Shots.Count == 0,
    "A wall should absorb a shot before it reaches a guard on the other side.");
foreach (var ascending in new[] { true, false })
foreach (var crouching in new[] { false, true })
foreach (var (heightAboveWallFloor, blockedByWall) in new[]
{
    (GameRules.CeilingHeight - 1f, true), (GameRules.CeilingHeight + 1f, false),
    (1f, true), (-1f, false)
})
{
    var shotHeight = crouching ? GameRules.CrouchingShotHeight : GameRules.StandingShotHeight;
    var targetFloor = 1f + (heightAboveWallFloor - shotHeight) / GameRules.FloorSpacing;
    var startFloor = ascending ? 0 : 2;
    var movingShotLevel = WallTestLevel(335f, Array.Empty<EnemyDefinition>()) with
    {
        PlayerStart = new PlayerStartDefinition(startFloor, 335f),
        Elevators = new[] { new ElevatorDefinition(0, 2, startFloor, 335f) }
    };
    var movingShotGame = new GameApi(CreateService(new FixedLevel(movingShotLevel)));
    movingShotGame.Update(new GameInput(0, ascending, !ascending, false, crouching),
        Math.Abs(targetFloor - startFloor) / GameRules.ElevatorSpeed);
    Check(Math.Abs(movingShotGame.State.FloorPosition - targetFloor) < 0.001f,
        "The elevator should reach the intended firing height.");
    movingShotGame.Update(new GameInput(0, ascending, !ascending, true, crouching), 0f);
    var movingShot = movingShotGame.State.Shots.Single();
    Check(movingShot.Floor == (int)Math.Round(targetFloor) &&
          Math.Abs(movingShot.Height + (movingShot.Floor - 1) * GameRules.FloorSpacing -
                   heightAboveWallFloor) < 0.001f,
        "The shot should retain its actual height relative to the wall's floor.");
    movingShotGame.Update(new GameInput(0, ascending, !ascending, false, crouching), 0.5f);
    Check(blockedByWall
            ? movingShotGame.State.Shots.Count == 0
            : movingShotGame.State.Shots.Count == 1 && movingShotGame.State.Shots[0].X > 510f,
        "Moving-elevator shots should be blocked within the wall's height and pass outside it in either direction and stance.");
}
var reverseShot = new GameApi(CreateService(new FixedLevel(WallTestLevel(600f,
    new[] { new EnemyDefinition(1, 400f, 400f, 400f, false) }))));
reverseShot.Update(new GameInput(-1, false, false, false, false), 0f);
reverseShot.Update(new GameInput(0, false, false, true, false), 0.5f);
Check(!reverseShot.State.Enemies[0].Defeated && reverseShot.State.Shots.Count == 0,
    "A wall should block shots travelling in either direction.");
var closeWallShot = new GameApi(CreateService(new FixedLevel(WallTestLevel(478f,
    new[] { new EnemyDefinition(1, 522f, 522f, 522f, false) }))));
closeWallShot.Update(new GameInput(0, false, false, true, false), 0.5f);
Check(!closeWallShot.State.Enemies[0].Defeated && closeWallShot.State.Shots.Count == 0,
    "A shot starting inside the wall must not hit a guard on its other side.");
var wallLights = new GameApi(CreateService(new FixedLevel(
    WallTestLevel(400f, Array.Empty<EnemyDefinition>()) with
    {
        Lights = new[] { new LightDefinition(1, 450f), new LightDefinition(1, 550f) }
    })));
wallLights.Update(new GameInput(0, false, false, false, false, true), 0.25f);
wallLights.Update(new GameInput(0, false, false, true, false), 0.01f);
wallLights.Update(default, 0.5f);
Check(wallLights.State.Lights[0].Broken && !wallLights.State.Lights[1].Broken,
    "A high shot should hit a light before the wall, not one beyond it.");
var blockedLight = new GameApi(CreateService(new FixedLevel(
    WallTestLevel(400f, Array.Empty<EnemyDefinition>()) with
    {
        Lights = new[] { new LightDefinition(1, 550f) }
    })));
blockedLight.Update(new GameInput(0, false, false, false, false, true), 0.25f);
blockedLight.Update(new GameInput(0, false, false, true, false), 0.01f);
blockedLight.Update(default, 0.5f);
Check(!blockedLight.State.Lights[0].Broken && blockedLight.State.Shots.Count == 0,
    "A wall should absorb a high shot before it reaches a light on the other side.");

var wallPatrol = new GameApi(CreateService(new FixedLevel(WallTestLevel(700f,
    new[] { new EnemyDefinition(1, 48f, 912f, 450f, false) }))));
wallPatrol.Update(default, 1f);
Check(wallPatrol.State.Enemies[0].X <= 478f, "Patrolling guards must not pass through walls.");
var stoppedGuardX = wallPatrol.State.Enemies[0].X;
wallPatrol.Update(default, 0.5f);
Check(wallPatrol.State.Enemies[0].X < stoppedGuardX,
    "Guards should turn around rather than remain stuck at a wall.");
var wallNavigation = new GameApi(CreateService(new FixedLevel(WallTestLevel(400f,
    new[] { new EnemyDefinition(1, 48f, 912f, 600f) }))));
var guardReachedLowerFloor = false;
for (var frame = 0; frame < 900; frame++)
{
    wallNavigation.Update(default, 1f / 60f);
    var guard = wallNavigation.State.Enemies[0];
    if (!guardReachedLowerFloor && Math.Abs(guard.FloorPosition - 1f) < 0.001f)
        Check(guard.X >= 522f, "A guard must use an accessible route rather than cross a wall.");
    guardReachedLowerFloor |= guard.FloorPosition < 0.99f;
}
Check(guardReachedLowerFloor, "A guard separated from the elevator should find the stairs instead of getting stuck.");

var detourWall = detourLevel!.Walls.Single();
var detourCar = detourLevel.Elevators.Single(car =>
    car.BottomFloor <= detourWall.Floor && car.TopFloor >= detourWall.Floor);
var detourDoor = detourLevel.Doors.Single(door => door.Floor == detourWall.Floor);
var detourStairs = detourLevel.Escalators.Where(stair => stair.LowerFloor == detourWall.Floor - 1).ToArray();
var nearStair = detourStairs.Single(stair => (stair.UpperX - detourWall.X) * (detourCar.X - detourWall.X) > 0f);
var farStair = detourStairs.Single(stair => (stair.UpperX - detourWall.X) * (detourDoor.X - detourWall.X) > 0f);
var detourGame = new GameApi(CreateService(new FixedLevel(detourLevel with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(detourWall.Floor, detourCar.X),
    Elevators = detourLevel.Elevators.Select(car => car == detourCar ? car with { StartFloor = detourWall.Floor } : car).ToArray()
})));
WalkTo(detourGame, detourDoor.X);
Check(detourGame.State.Intel == 0, "The file beyond a wall should not be collectible directly.");
WalkTo(detourGame, nearStair.UpperX);
detourGame.Update(new GameInput(0, false, true, false, false), 2.1f);
WalkTo(detourGame, farStair.LowerX);
detourGame.Update(new GameInput(0, true, false, false, false), 2.1f);
WalkTo(detourGame, detourDoor.X);
Check(detourGame.State.Intel == 1, "The file should be collectible after the short stair detour.");
var level19 = generatedLevels.Load(19);
var level46 = generatedLevels.Load(46);
var level100 = generatedLevels.Load(100);
Check(level19.FloorCount == 100 && level46.FloorCount == 100 && level100.FloorCount == 100 &&
      generatedLevels.Load(int.MaxValue).FloorCount == 100,
    "Buildings must stop growing at 100 floors, including at very high levels.");
Check(generatedLevels.Load(1).RequiredIntel == 4 &&
      generatedLevels.Load(3).RequiredIntel > generatedLevels.Load(1).RequiredIntel &&
      level19.RequiredIntel > generatedLevels.Load(3).RequiredIntel &&
      level46.RequiredIntel == level19.RequiredIntel,
    "Larger buildings should require more files, up to the floor cap.");
Check(level19.Enemies.Count < level46.Enemies.Count && level46.Enemies.Count < level100.Enemies.Count &&
      GameRules.RespawnDelayForLevel(1) == GameRules.RespawnDelay &&
      GameRules.RespawnDelayForLevel(100) < GameRules.RespawnDelayForLevel(46) &&
      GameRules.RespawnDelayForLevel(46) < GameRules.RespawnDelayForLevel(19),
    "Enemy count and respawn speed should continue increasing after the floor cap.");
Check(level100.Enemies.GroupBy(enemy => (enemy.Floor, enemy.StartX)).All(group => group.Count() == 1),
    "Higher levels must not place multiple guards at the same entrance.");
Check(level46.Elevators.Count > 5 &&
      level46.Elevators.All(car => car.TopFloor - car.BottomFloor < 20 &&
                                   car.StartFloor >= car.BottomFloor && car.StartFloor <= car.TopFloor) &&
      level46.Elevators.Select(car => car.X).Distinct().Count() == 3 &&
      level46.Elevators.All(car => car.BottomFloor > 0 || car.TopFloor < level46.FloorCount - 1) &&
      level46.Elevators.Take(5).Skip(1).All(car =>
          level46.Escalators.Any(stair => stair.LowerFloor == car.BottomFloor - 1)),
    "Level 46 must have short, connected shafts in left, center, and right positions.");
var sharedElevatorLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), Array.Empty<EnemyDefinition>(),
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    Elevators = new[]
    {
        new ElevatorDefinition(0, 4, 4, 335f),
        new ElevatorDefinition(1, 3, 3, 496f),
        new ElevatorDefinition(2, 4, 4, 645f)
    }
};
for (var selected = 0; selected < sharedElevatorLevel.Elevators.Count; selected++)
{
    var definition = sharedElevatorLevel.Elevators[selected];
    var sharedGame = new GameApi(CreateService(new FixedLevel(sharedElevatorLevel with
    {
        PlayerStart = new PlayerStartDefinition(2, definition.X - 40f)
    })));
    Check(sharedGame.State.CurrentElevator.X == definition.X,
        "The elevator closest to the player should be selected on a shared floor.");
    sharedGame.Update(new GameInput(0, false, true, false, false),
        Math.Abs(definition.StartFloor - 2) / GameRules.ElevatorSpeed);
    Check(sharedGame.State.Elevators[selected].FloorPosition == 2f &&
          sharedGame.State.Elevators.Where((_, index) => index != selected)
              .All(car => car.FloorPosition == car.StartFloor),
        "Calling one of three elevators on a floor must not move either of the others.");
    WalkTo(sharedGame, definition.X);
    sharedGame.Update(new GameInput(0, true, false, false, false), 1f / GameRules.ElevatorSpeed);
    Check(Math.Abs(sharedGame.State.FloorPosition - 3f) < 0.001f &&
          sharedGame.State.Elevators[selected].FloorPosition == 3f,
        "Each elevator on a shared floor must be boardable and independently controllable.");
}
var sharedGuardsLevel = sharedElevatorLevel with
{
    PlayerStart = new PlayerStartDefinition(4, 100f),
    Elevators = new[]
    {
        new ElevatorDefinition(0, 4, 0, 335f),
        new ElevatorDefinition(0, 4, 0, 645f)
    },
    Enemies = new[]
    {
        new EnemyDefinition(0, 300f, 300f, 300f),
        new EnemyDefinition(0, 700f, 700f, 700f)
    }
};
var sharedGuardsGame = new GameApi(CreateService(new FixedLevel(sharedGuardsLevel)));
var sharedGuardsWhoRode = new HashSet<Enemy>();
for (var frame = 0; frame < 60 * 20 && sharedGuardsWhoRode.Count < 2; frame++)
{
    sharedGuardsGame.Update(default, 1f / 60f);
    foreach (var guard in sharedGuardsGame.State.Enemies.Where(enemy => enemy.IsRidingElevator))
    {
        var shaft = guard.StartX < 500f ? 335f : 645f;
        var car = sharedGuardsGame.State.Elevators.Single(item => item.X == shaft);
        Check(Math.Abs(guard.X - shaft) < 0.1f && Math.Abs(guard.FloorPosition - car.FloorPosition) < 0.001f,
            "A guard must remain assigned to the elevator it called.");
        sharedGuardsWhoRode.Add(guard);
    }
}
Check(sharedGuardsWhoRode.Count == 2,
    "Two guards on the same floor should independently use different elevators.");
var capableCarLevel = sharedElevatorLevel with
{
    PlayerStart = new PlayerStartDefinition(4, 100f),
    Elevators = new[] { new ElevatorDefinition(0, 4, 1, 335f), new ElevatorDefinition(1, 1, 1, 645f) },
    Enemies = new[] { new EnemyDefinition(1, 645f, 645f, 645f) }
};
var capableCarGame = new GameApi(CreateService(new FixedLevel(capableCarLevel)));
for (var frame = 0; frame < 60 * 20 && !capableCarGame.State.Enemies[0].IsRidingElevator; frame++)
    capableCarGame.Update(default, 1f / 60f);
Check(capableCarGame.State.Enemies[0].IsRidingElevator &&
      Math.Abs(capableCarGame.State.Enemies[0].X - 335f) < 0.1f &&
      capableCarGame.State.Elevators[1].FloorPosition == 1f,
    "A guard should choose an elevator that can reach its destination, not a closer dead-end shaft.");
foreach (var invalidElevators in new[]
{
    new[] { new ElevatorDefinition(0, 4, 0, 335f), new ElevatorDefinition(1, 3, 1, 400f) },
    new[]
    {
        new ElevatorDefinition(0, 4, 0, 100f), new ElevatorDefinition(0, 4, 0, 250f),
        new ElevatorDefinition(0, 4, 0, 400f), new ElevatorDefinition(0, 4, 0, 550f)
    },
    new[] { new ElevatorDefinition(0, 1, 0, 335f), new ElevatorDefinition(3, 4, 3, 645f) }
})
{
    var rejected = false;
    try { _ = CreateService(new FixedLevel(sharedElevatorLevel with { Elevators = invalidElevators })); }
    catch (ArgumentException) { rejected = true; }
    Check(rejected, "Elevators must have distinct call zones, cover every floor, and never exceed three per floor.");
}
var transferSource = generatedLevels.Load(7);
var transferLevel = transferSource with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(20, transferSource.Elevators[1].X - 40f)
};
var transferGame = new GameApi(CreateService(new FixedLevel(transferLevel)));
transferGame.Update(new GameInput(0, false, true, false, false), 20f / GameRules.ElevatorSpeed);
Check(transferGame.State.Elevators[1].FloorPosition == 20f &&
      transferGame.State.Elevators[0].FloorPosition == 19f,
    "A call must move only the elevator serving the player's section.");
WalkTo(transferGame, transferGame.State.Elevators[1].X);
transferGame.Update(new GameInput(0, false, true, false, false), 2f);
Check(transferGame.State.FloorPosition == 20f && transferGame.State.Elevators[1].FloorPosition == 20f,
    "An elevator must stop at the edge of its own section.");
var sideCallLevel = transferSource with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(0, GameRules.ElevatorX - 40f)
};
var sideCallGame = new GameApi(CreateService(new FixedLevel(sideCallLevel)));
sideCallGame.Update(new GameInput(0, false, true, false, false), 1f);
Check(sideCallGame.State.Elevators[0].FloorPosition == 19f,
    "Pressing the call button at the old central shaft must not move a left-side elevator.");
WalkTo(sideCallGame, sideCallGame.State.Elevators[0].X - 40f);
sideCallGame.Update(new GameInput(0, true, false, false, false), 20f / GameRules.ElevatorSpeed);
Check(sideCallGame.State.Elevators[0].FloorPosition == 0f &&
      sideCallGame.State.Elevators[1].FloorPosition == 39f,
    "A left-side elevator must respond to its own call button without moving other cars.");
WalkTo(sideCallGame, sideCallGame.State.Elevators[0].X);
sideCallGame.Update(new GameInput(0, true, false, false, false), 2f / GameRules.ElevatorSpeed);
Check(Math.Abs(sideCallGame.State.FloorPosition - 2f) < 0.001f,
    "The player must be able to board and ride a left-side elevator.");
var aboveShaftGame = new GameApi(CreateService(new FixedLevel(transferSource with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(20, transferSource.Elevators[0].X)
})));
aboveShaftGame.Update(new GameInput(0, false, false, false, false, true), 1f / 60f);
Advance(aboveShaftGame, 60);
Check(aboveShaftGame.State.FloorPosition == 20f && !aboveShaftGame.State.IsOnElevatorRoof &&
      !aboveShaftGame.State.IsFallingInElevatorShaft,
    "A shaft ending below the player must not catch them when they jump on the floor above it.");
var guardSections = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(5, 400f, 400f, 400f), new EnemyDefinition(25, 400f, 400f, 400f) },
    Array.Empty<LightDefinition>(),
    new[] { new EscalatorDefinition(19, 110f, 230f) })
{
    FloorCount = 40,
    PlayerStart = new PlayerStartDefinition(39, 100f),
    Elevators = new[] { new ElevatorDefinition(0, 19, 19, 335f), new ElevatorDefinition(20, 39, 39, 645f) }
};
var guardSectionsGame = new GameApi(CreateService(new FixedLevel(guardSections)));
var sectionGuardsWhoRode = new HashSet<Enemy>();
for (var frame = 0; frame < 60 * 45 && sectionGuardsWhoRode.Count < 2; frame++)
{
    guardSectionsGame.Update(default, 1f / 60f);
    foreach (var guard in guardSectionsGame.State.Enemies.Where(enemy => enemy.IsRidingElevator))
        sectionGuardsWhoRode.Add(guard);
    Check(guardSectionsGame.State.Elevators.All(car =>
            car.FloorPosition >= car.BottomFloor && car.FloorPosition <= car.TopFloor),
        "Guard-controlled elevators must remain in their own sections.");
}
Check(sectionGuardsWhoRode.Count == 2,
    "Guards in different sections must be able to use their own elevators independently.");
var rightCallGame = new GameApi(CreateService(new FixedLevel(guardSections with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(20, 605f)
})));
rightCallGame.Update(new GameInput(0, false, true, false, false), 20f / GameRules.ElevatorSpeed);
WalkTo(rightCallGame, 645f);
rightCallGame.Update(new GameInput(0, true, false, false, false), 2f / GameRules.ElevatorSpeed);
Check(Math.Abs(rightCallGame.State.FloorPosition - 22f) < 0.001f &&
      rightCallGame.State.Elevators[0].FloorPosition == 19f,
    "The player must be able to call and ride the right-side elevator independently.");
var sideRoofLevel = guardSections with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(0, 100f),
    Elevators = new[] { new ElevatorDefinition(0, 19, 0, 335f), new ElevatorDefinition(20, 39, 39, 645f) },
    Escalators = new[] { new EscalatorDefinition(0, 140f, 260f), new EscalatorDefinition(19, 110f, 230f) }
};
var sideRoofGame = new GameApi(CreateService(new FixedLevel(sideRoofLevel)));
sideRoofGame.Update(new GameInput(1, false, false, false, false), 40f / 210f);
sideRoofGame.Update(new GameInput(0, true, false, false, false), 2f);
sideRoofGame.Update(new GameInput(1, false, false, false, false), 45f / 210f);
sideRoofGame.Update(new GameInput(1, false, false, false, false, true), 0.15f);
Advance(sideRoofGame, 60);
Check(sideRoofGame.State.IsOnElevatorRoof &&
      Math.Abs(sideRoofGame.State.PlayerX - 335f) < 25f,
    "The player must be able to land on the roof of a side elevator.");
sideRoofGame.Update(new GameInput(0, true, false, false, false), 18.4f / GameRules.ElevatorSpeed);
Check(sideRoofGame.State.IsOnElevatorRoof && sideRoofGame.State.Lives == 3,
    "A side elevator roof must remain safe below its section ceiling.");
sideRoofGame.Update(new GameInput(0, true, false, false, false), 0.1f / GameRules.ElevatorSpeed);
Check(!sideRoofGame.State.IsOnElevatorRoof && sideRoofGame.State.Lives == 2,
    "A side elevator roof must crush against its own shaft ceiling, not the building roof.");
var sideFallLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(1, 300f, 400f, 300f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    Elevators = new[] { new ElevatorDefinition(0, 4, 0, 335f) }
};
var sideFallGame = new GameApi(CreateService(new FixedLevel(sideFallLevel)));
sideFallGame.Update(default, 0.25f);
sideFallGame.Update(default, 0.25f);
Check(sideFallGame.State.Enemies.Single().IsOnElevatorRoof,
    "A guard falling into a side shaft must land on that elevator's roof.");
var sideCrushLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(0, 335f, 335f, 335f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    PlayerStart = new PlayerStartDefinition(0, 295f),
    Elevators = new[] { new ElevatorDefinition(0, 4, 1, 335f) }
};
var sideCrushGame = new GameApi(CreateService(new FixedLevel(sideCrushLevel)));
sideCrushGame.Update(new GameInput(0, false, true, false, false), 1f / GameRules.ElevatorSpeed);
Check(sideCrushGame.State.Enemies.Single().Defeated && sideCrushGame.State.EnemiesDefeatedThisUpdate == 1 &&
      sideCrushGame.State.Lives == 3,
    "A descending side elevator must crush guards in its own shaft and play the hurt cue.");
var descentGame = new GameApi(new GameService(new UnopposedProductionLevels(), new MemoryProgressRepository(), true));
descentGame.StartSelectedLevel(46);
descentGame.Update(default, GameRules.IntroDuration);
Check(descentGame.State.RespawnPoints.Select(point => point.Floor).SequenceEqual(new[] { 20, 40, 60, 80 }) &&
      descentGame.State.ActiveRespawnPoint is null,
    "A 100-floor mission should offer checkpoints at section boundaries without activating them.");
RespawnPoint? previousRespawnPoint = null;
foreach (var car in descentGame.State.Elevators.Take(5).Reverse())
{
    Check(descentGame.State.FloorPosition == car.TopFloor && car.FloorPosition == car.TopFloor,
        "Each section's elevator should be available near the descending player.");
    WalkTo(descentGame, car.X);
    descentGame.Update(new GameInput(0, false, true, false, false),
        (car.TopFloor - car.BottomFloor) / GameRules.ElevatorSpeed + 0.01f);
    Check(descentGame.State.FloorPosition == car.BottomFloor,
        "The player must be able to ride to the bottom of each elevator section.");
    if (car.BottomFloor == 0)
        break;
    Check(ReferenceEquals(descentGame.State.ActiveRespawnPoint, previousRespawnPoint),
        "Approaching a checkpoint must not activate it automatically.");
    descentGame.Update(new GameInput(0, false, false, false, false, ActivateRespawnPoint: true), 0f);
    Check(descentGame.State.ActiveRespawnPoint?.Floor == car.BottomFloor,
        "Interacting at a section boundary should replace the active respawn point.");
    previousRespawnPoint = descentGame.State.ActiveRespawnPoint;
    var transfer = descentGame.State.Escalators.First(stair => stair.LowerFloor == car.BottomFloor - 1);
    WalkTo(descentGame, transfer.UpperX);
    descentGame.Update(new GameInput(0, false, true, false, false), 1f / 60f);
    Advance(descentGame, 121);
    Check(descentGame.State.FloorPosition == car.BottomFloor - 1,
        "An escalator must connect each elevator section to the section below.");
}
Check(descentGame.State.FloorPosition == 0 && descentGame.State.Lives == 3,
    "Level 46 must have a usable route from the top to the parking level.");
descentGame.Reset();
Check(descentGame.State.ActiveRespawnPoint is null && descentGame.State.RespawnPoints.Count == 0,
    "Starting a new level must clear the mission-only respawn point.");
var respawnLevel = guardSections with
{
    Enemies = Array.Empty<EnemyDefinition>(),
    PlayerStart = new PlayerStartDefinition(20, 580f)
};
var respawnInputGame = new GameApi(CreateService(new FixedLevel(respawnLevel)));
respawnInputGame.Update(new GameInput(0, false, false, false, false, ActivateRespawnPoint: true), 0f);
Check(respawnInputGame.State.ActiveRespawnPoint is null,
    "A checkpoint must not activate when the player is too far away.");
WalkTo(respawnInputGame, 645f);
respawnInputGame.Update(new GameInput(0, false, false, false, false,
    Jump: true, ActivateRespawnPoint: true), 0.05f);
Check(respawnInputGame.State.ActiveRespawnPoint is null,
    "A checkpoint must not activate while the player is jumping.");
Advance(respawnInputGame, 60);
respawnInputGame.Update(new GameInput(0, false, false, false, false, ActivateRespawnPoint: true), 0f);
Check(respawnInputGame.State.ActiveRespawnPoint?.Floor == 20,
    "The player must explicitly activate a nearby checkpoint on the floor.");
var respawnProgress = new MemoryProgressRepository();
var respawnDeathLevel = respawnLevel with
{
    Doors = new[] { new DoorDefinition(20, 600f) },
    Enemies = new[] { new EnemyDefinition(20, 720f, 720f, 720f, false) }
};
var respawnDeathGame = new GameApi(new GameService(new FixedLevel(respawnDeathLevel), respawnProgress));
respawnDeathGame.Reset();
WalkTo(respawnDeathGame, 645f);
respawnDeathGame.Update(new GameInput(0, false, false, false, false, ActivateRespawnPoint: true), 0f);
var activatedRespawn = respawnDeathGame.State.ActiveRespawnPoint;
for (var frame = 0; frame < 180 && respawnDeathGame.State.Lives == 3; frame++)
    respawnDeathGame.Update(default, 1f / 60f);
Check(activatedRespawn is not null && respawnDeathGame.State.Lives == 2 &&
      respawnDeathGame.State.FloorPosition == activatedRespawn.Floor &&
      respawnDeathGame.State.PlayerX == activatedRespawn.RespawnX &&
      ReferenceEquals(respawnDeathGame.State.ActiveRespawnPoint, activatedRespawn) &&
      respawnDeathGame.State.Intel == 1 && respawnDeathGame.State.Score == 100 &&
      respawnDeathGame.State.Invulnerability > 0f &&
      respawnDeathGame.SavedCheckpoint == new RunCheckpoint(1, 2, 0),
    "Losing a life should keep current-session progress but save the level-start score for resume.");
var reloadedRespawnGame = new GameApi(new GameService(new FixedLevel(respawnDeathLevel), respawnProgress));
reloadedRespawnGame.ContinueSavedRun();
Check(reloadedRespawnGame.State.ActiveRespawnPoint is null && reloadedRespawnGame.State.Lives == 2 &&
      reloadedRespawnGame.State.PlayerX == respawnDeathLevel.PlayerStart.X &&
      reloadedRespawnGame.State.Score == 0,
    "Continuing should restart the level with its original score baseline, preventing repeated pickup points.");
Check(!generatedLevels.Load(1).Escalators.SequenceEqual(
        generatedLevels.Load(2).Escalators.Take(generatedLevels.Load(1).Escalators.Count)),
    "Different levels should not repeat the same stair layout.");
var rejectedInvalidEscalator = false;
try
{
    var invalidEscalator = escalatorLevel with
    {
        Escalators = new[] { new EscalatorDefinition(0, 400f, 600f) }
    };
    _ = CreateService(new FixedLevel(invalidEscalator));
}
catch (ArgumentException)
{
    rejectedInvalidEscalator = true;
}
Check(rejectedInvalidEscalator, "An escalator must not cross the elevator shaft.");
foreach (var floor in new[] { 0, 1 })
{
    var overlappingEntrance = escalatorLevel with
    {
        Enemies = new[] { new EnemyDefinition(floor, 200f, 200f, 200f, false) }
    };
    var rejectedOverlap = false;
    try { _ = CreateService(new FixedLevel(overlappingEntrance)); }
    catch (ArgumentException) { rejectedOverlap = true; }
    Check(rejectedOverlap, "Guard entrances must not overlap an escalator on either connected floor.");
}

game = new GameApi(CreateService(new FixedLevel(escalatorLevel)));
ReachElevatorRoof(game);
var roofOffset = GameRules.ElevatorRoofHeight / GameRules.FloorSpacing;
Check(game.State.IsOnElevatorRoof && Math.Abs(game.State.FloorPosition - roofOffset) < 0.001f,
    "The player should be able to jump from the floor above and land on the elevator roof.");
game.Update(new GameInput(0, true, false, false, false), (1f - roofOffset) / GameRules.ElevatorSpeed);
Check(game.State.IsOnElevatorRoof && Math.Abs(game.State.FloorPosition - 1f) < 0.001f,
    "A player on the roof should move with the elevator.");
game.Update(new GameInput(0, false, true, false, false), 0.05f);
Check(game.State.IsOnElevatorRoof &&
      Math.Abs(game.State.FloorPosition - game.State.ElevatorFloorPosition - roofOffset) < 0.001f,
    "A player should remain on the roof when the elevator moves down.");
game.Update(new GameInput(0, true, false, false, false), 0.05f);
game.Update(new GameInput(1, false, false, false, false), 0.2f);
Check(!game.State.IsOnElevatorRoof && game.State.FloorPosition == 1f &&
      game.State.PlayerX > GameRules.ElevatorX + 25f,
    "A player should be able to step off the roof when it reaches a floor.");

var roofWallLevel = escalatorLevel with { Walls = new[] { new WallDefinition(1, 650f) } };
var roofWallGame = new GameApi(CreateService(new FixedLevel(roofWallLevel)));
ReachElevatorRoof(roofWallGame);
roofWallGame.Update(new GameInput(0, true, false, false, false), (1f - roofOffset) / GameRules.ElevatorSpeed);
roofWallGame.Update(new GameInput(1, false, false, false, false), 3f);
Check(!roofWallGame.State.IsOnElevatorRoof && Math.Abs(roofWallGame.State.PlayerX - 628f) < 0.001f,
    "A large step off an elevator roof must not carry the player through a wall.");

game = new GameApi(CreateService(new FixedLevel(escalatorLevel)));
ReachElevatorRoof(game);
game.Update(new GameInput(0, true, false, false, false), 3.4f / GameRules.ElevatorSpeed);
Check(game.State.IsOnElevatorRoof && game.State.Lives == 3,
    "The player should not be crushed before reaching the shaft ceiling.");
game.Update(new GameInput(0, true, false, false, false), 0.06f / GameRules.ElevatorSpeed);
Check(game.State.Lives == 2 && !game.State.IsOnElevatorRoof && game.State.FloorPosition == 0f,
    "The elevator roof should crush a standing player against the shaft ceiling.");

foreach (var floorCount in new[] { 10, 15, 20 })
{
    var taller = new GameApi(CreateService(new FixedLevel(escalatorLevel with { FloorCount = floorCount })));
    ReachElevatorRoof(taller);
    taller.Update(new GameInput(0, true, false, false, false),
        (floorCount - 1.6f) / GameRules.ElevatorSpeed);
    Check(taller.State.IsOnElevatorRoof && taller.State.Lives == 3,
        "The elevator roof must remain safe below the taller building's ceiling.");
    taller.Update(new GameInput(0, true, false, false, false), 0.06f / GameRules.ElevatorSpeed);
    Check(taller.State.Lives == 2 && !taller.State.IsOnElevatorRoof,
        "The elevator roof must crush against the actual top of each taller building.");
}

game = new GameApi(CreateService(new FixedLevel(escalatorLevel)));
ReachElevatorRoof(game);
game.Update(new GameInput(0, true, false, false, true), 3.5f / GameRules.ElevatorSpeed);
Check(game.State.IsOnElevatorRoof && game.State.Lives == 3,
    "Crouching should leave more clearance beneath the shaft ceiling.");
game.Update(new GameInput(0, true, false, false, true), 0.3f / GameRules.ElevatorSpeed);
Check(game.State.Lives == 2 && !game.State.IsOnElevatorRoof,
    "A crouching player should still be crushed if the roof reaches the ceiling.");
game.Reset();
Check(!game.State.IsOnElevatorRoof && !game.State.IsFallingInElevatorShaft &&
      game.State.ElevatorFloorPosition == 0f && game.State.Lives == 3,
    "Reset should clear elevator roof and falling state.");

game = new GameApi(CreateService(new FixedLevel(emptyLevel)));
game.Update(new GameInput(1, false, false, false, false), 396f / 210f);
game.Update(new GameInput(0, true, false, false, false), 2f / GameRules.ElevatorSpeed);
game.Update(new GameInput(0, false, true, false, false), 2f / GameRules.ElevatorSpeed);
Check(game.State.Lives == 3 && game.State.FloorPosition == 0f && game.State.ElevatorFloorPosition == 0f,
    "A passenger inside the car should not be crushed when it travels down.");
game.Update(new GameInput(0, true, false, false, false),
    (GameRules.FloorCount - 1) / GameRules.ElevatorSpeed);
Check(game.State.Lives == 3 && game.State.FloorPosition == GameRules.FloorCount - 1 &&
      game.State.ElevatorFloorPosition == GameRules.FloorCount - 1,
    "A standing passenger should safely reach the top in the taller car.");

var crushingGuardLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 496f, 496f, 496f, false),
        new EnemyDefinition(0, 530f, 530f, 530f, false)
    },
    Array.Empty<LightDefinition>(),
    new[] { new EscalatorDefinition(0, 140f, 260f) });
game = new GameApi(CreateService(new FixedLevel(crushingGuardLevel)));
game.Update(new GameInput(1, false, false, false, false), 40f / 210f);
game.Update(new GameInput(0, true, false, false, false), 2f);
game.Update(new GameInput(1, false, false, false, false), 190f / 210f);
game.Update(new GameInput(0, true, false, false, false), 1f);
Check(game.State.ElevatorFloorPosition == 1f, "The car should respond to a call from beside the shaft.");
game.Update(new GameInput(-1, false, false, false, false), 190f / 210f);
game.Update(new GameInput(0, false, true, false, true), 2f);
game.Update(new GameInput(1, false, false, false, true), 310f / 115f);
game.Update(new GameInput(0, false, true, false, true), 1f);
Check(game.State.Enemies[0].Defeated && !game.State.Enemies[1].Defeated && game.State.Lives == 3 &&
      game.State.EnemiesDefeatedThisUpdate == 1,
    "A descending car should defeat a guard underneath and trigger one grunt.");
game.Update(new GameInput(-1, false, false, false, false), 200f / 210f);
Check(game.State.EnemiesDefeatedThisUpdate == 0, "A crush grunt must not replay on later updates.");
Advance(game, (int)((GameRules.RespawnDelay + 0.2f) * 60), crouch: true);
Check(!game.State.Enemies[0].Defeated && game.State.Enemies[0].X == 496f,
    "A guard crushed by the elevator should respawn at its own open entrance.");

var fallingGuardLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(3, 520f, 550f, 530f) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(fallingGuardLevel)));
for (var frame = 0; frame < 60 * 15 && game.State.ElevatorFloorPosition < 2f; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.ElevatorFloorPosition >= 2f, "A guard should call the elevator above the player.");
game.Update(new GameInput(1, false, false, false, false), 396f / 210f);
for (var frame = 0; frame < 60 * 8 && game.State.Lives == 3; frame++)
    game.Update(new GameInput(0, true, false, false, false), 1f / 60f);
Check(game.State.Lives == 2 && game.State.PlayerX == 100f,
    "A descending car should crush the player standing below it.");

game = new GameApi(CreateService(new FixedLevel(fallingGuardLevel)));
for (var frame = 0; frame < 60 * 15 && game.State.ElevatorFloorPosition < 2f; frame++)
    Advance(game, 1, crouch: true);
game.Update(new GameInput(1, false, false, false, false), 396f / 210f);
game.Update(new GameInput(0, true, false, false, true),
    (game.State.ElevatorFloorPosition - 0.5f) / GameRules.ElevatorSpeed);
Check(game.State.Lives == 3, "A crouching player should not be crushed before the car reaches them.");
game.Update(new GameInput(0, true, false, false, true), 0.2f);
Check(game.State.Lives == 2, "A descending car should also crush a crouching player.");

var roofGuardLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(1, 350f, 522f, 350f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(roofGuardLevel)));
for (var frame = 0; frame < 60 * 6 && !game.State.Enemies[0].IsOnElevatorRoof; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.Enemies[0].IsOnElevatorRoof, "A patrolling guard should be able to land on the roof.");
for (var frame = 0; frame < 60 * 6 && game.State.Enemies[0].IsOnElevatorRoof; frame++)
    Advance(game, 1, crouch: true);
Check(!game.State.Enemies[0].IsOnElevatorRoof && !game.State.Enemies[0].Defeated &&
      game.State.Enemies[0].FloorPosition == 1f,
    "A guard stranded on the roof should reach a floor and resume its patrol.");

var roofWallGuard = new GameApi(CreateService(new FixedLevel(roofGuardLevel with
{
    Enemies = new[] { new EnemyDefinition(1, 380f, 522f, 380f, false) },
    Walls = new[] { new WallDefinition(1, 335f) }
})));
for (var frame = 0; frame < 60 * 12 &&
     !(roofWallGuard.State.Enemies[0].IsOnElevatorRoof &&
       Math.Abs(roofWallGuard.State.Enemies[0].FloorPosition - 1f) < 0.02f); frame++)
    Advance(roofWallGuard, 1, crouch: true);
Check(roofWallGuard.State.Enemies[0].IsOnElevatorRoof &&
      Math.Abs(roofWallGuard.State.Enemies[0].FloorPosition - 1f) < 0.02f,
    "The guard should reach the wall floor on the elevator roof.");
roofWallGuard.Update(default, 3f);
Check(!roofWallGuard.State.Enemies[0].IsOnElevatorRoof && roofWallGuard.State.Enemies[0].X >= 357f,
    "A large step off an elevator roof must not carry a guard through a wall.");

game = new GameApi(CreateService(new FixedLevel(roofGuardLevel)));
for (var frame = 0; frame < 60 * 2 && game.State.PlayerX < GameRules.ElevatorX - 1f; frame++)
    game.Update(new GameInput(1, false, false, false, false), 1f / 60f);
for (var frame = 0; frame < 60 * 4 && !game.State.Enemies[0].IsOnElevatorRoof; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.Enemies[0].IsOnElevatorRoof && game.State.Lives == 3,
    "A guard can fall onto the car roof without harming a passenger inside.");
game.Update(new GameInput(0, true, false, false, false), 3.5f / GameRules.ElevatorSpeed);
Check(game.State.Enemies[0].Defeated && game.State.Lives == 3 &&
      game.State.EnemiesDefeatedThisUpdate == 1,
    "The elevator should crush a guard on its roof and trigger one grunt without hurting its passenger.");
game.Reset();
Check(game.State.EnemiesDefeatedThisUpdate == 0, "Resetting a mission must clear crush grunt events.");

var lightLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 250f, 250f, 250f, false),
        new EnemyDefinition(0, 700f, 700f, 700f, false),
        new EnemyDefinition(1, 200f, 200f, 200f, false)
    },
    new[] { new LightDefinition(0, 200f) }, Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(lightLevel)));
game.Update(new GameInput(0, false, false, true, false), 0.2f);
Check(!game.State.Lights.Single().Broken, "A ground-level shot should not hit a ceiling light.");
game.Reset();
game.Update(new GameInput(0, false, false, false, false, true), 0.24f);
game.Update(new GameInput(0, false, false, true, false), 0);
Advance(game, 10);
Check(game.State.Lights.Single().Broken, "A shot at ceiling height should break the light.");
Check(game.State.Enemies[0].Blinded > 0f, "A nearby guard should be blinded.");
Check(game.State.Enemies[1].Blinded == 0f && game.State.Enemies[2].Blinded == 0f,
    "Guards outside the radius or on another floor should not be blinded.");
Advance(game, 90);
Check(game.State.Shots.Count == 0 && game.State.Enemies[0].Blinded > 0f,
    "A blinded guard should not fire.");
Advance(game, 160);
Check(game.State.Enemies[0].Blinded == 0f, "Blindness should expire.");
Advance(game, 100);
Check(game.State.Lives == 2, "A guard should resume firing after blindness expires.");
game.Reset();
Check(!game.State.Lights.Single().Broken && game.State.Enemies.All(enemy => enemy.Blinded == 0f),
    "Restarting should restore lights and clear blindness.");

var movingGuardsLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 350f, 600f, 350f, false),
        new EnemyDefinition(0, 300f, 400f, 400f, false)
    },
    new[] { new LightDefinition(0, 200f) }, Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(movingGuardsLevel)));
game.Update(new GameInput(0, false, false, false, false, true), 0.24f);
Check(game.State.Enemies[0].Moving && !game.State.Enemies[1].Moving,
    "Guards should report actual movement rather than only their intended direction.");
Check(CharacterAnimation.Guard(game.State.Enemies[0], game.State.AnimationTime)?.Row == 1,
    "A moving guard should use the guard sheet's walking frames.");
game.Update(new GameInput(0, false, false, true, false), 0);
Advance(game, 9);
Check(game.State.Enemies[0].Blinded > 0f && game.State.Enemies[1].Blinded == 0f,
    "Only guards near the light at the moment it breaks should be blinded.");
Advance(game, 4);
Check(game.State.Enemies.All(enemy => enemy.Blinded == 0f),
    "Blindness should end on leaving the radius and not affect guards entering it later.");

var overlappingLightsLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(0, 260f, 600f, 260f, false) },
    new[] { new LightDefinition(0, 200f), new LightDefinition(0, 300f) },
    Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(overlappingLightsLevel)));
game.Update(new GameInput(0, false, false, false, false, true), 0.24f);
game.Update(new GameInput(0, false, false, true, false), 0);
Advance(game, 22);
game.Update(new GameInput(0, false, false, false, false, true), 0.24f);
game.Update(new GameInput(0, false, false, true, false), 0);
Advance(game, 20);
Check(game.State.Lights.All(light => light.Broken), "Both lights should be destructible.");
Advance(game, 80);
Check(game.State.Enemies[0].X > 375f && game.State.Enemies[0].Blinded > 0f,
    "A guard leaving one light's radius should remain blinded by another nearby light.");

var chandelierLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(0, 200f, 200f, 200f, false),
        new EnemyDefinition(0, 240f, 240f, 240f, false),
        new EnemyDefinition(1, 200f, 200f, 200f, false)
    },
    new[] { new LightDefinition(0, 200f, LightKind.Chandelier) }, Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(chandelierLevel)));
game.Update(new GameInput(0, false, false, false, false, true), 0.24f);
game.Update(new GameInput(0, false, false, true, false), 0);
Advance(game, 9);
Check(game.State.Lights.Single().Falling && game.State.Enemies[0].Blinded > 0f,
    "A shot chandelier should light the room, blind nearby guards, and begin falling.");
var chandelierDefeats = 0;
for (var frame = 0; frame < 25; frame++)
{
    game.Update(default, 1f / 60f);
    chandelierDefeats += game.State.EnemiesDefeatedThisUpdate;
}
Check(game.State.Enemies[0].Defeated && !game.State.Enemies[1].Defeated && !game.State.Enemies[2].Defeated,
    "A falling chandelier should defeat only guards beneath it on the same floor.");
Check(chandelierDefeats == 1, "A chandelier defeat should produce exactly one guard grunt event.");
Advance(game, 20);
Check(!game.State.Lights.Single().Falling && game.State.Lights.Single().Broken,
    "A fallen chandelier should remain broken.");
game.Update(new GameInput(0, false, false, true, false), 0.3f);
game.Update(new GameInput(1, false, false, false, false), 300f / 210f);
game.Update(new GameInput(0, false, false, false, true), GameRules.RespawnDelay + 0.1f);
Check(!game.State.Enemies[0].Defeated && game.State.Enemies[0].X == 200f,
    "A guard defeated by a chandelier should respawn at its own entrance.");
game.Reset();
Check(!game.State.Lights.Single().Broken && !game.State.Lights.Single().Falling &&
      game.State.Enemies.All(enemy => !enemy.Defeated),
    "Reset should restore the chandelier and defeated guards.");

var roamingLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(1, 470f, 522f, 500f) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(roamingLevel)));
var floorsVisited = new HashSet<int>();
var sawRide = false;
var previousGuardX = game.State.Enemies[0].X;
var previousGuardFloor = game.State.Enemies[0].FloorPosition;
for (var frame = 0; frame < 60 * 90 && floorsVisited.Count < GameRules.FloorCount; frame++)
{
    Advance(game, 1, crouch: true);
    var guard = game.State.Enemies[0];
    Check(!game.State.Lost, "The navigation check must not end the game early.");
    Check(Math.Abs(guard.X - previousGuardX) <= guard.Speed / 60f + 0.01f,
        "A guard should walk to and from the elevator without teleporting.");
    Check(Math.Abs(guard.FloorPosition - previousGuardFloor) <= 350f / GameRules.FloorSpacing / 60f + 0.001f,
        "A guard should travel smoothly between floors.");
    if (guard.IsRidingElevator)
    {
        sawRide = true;
        Check(Math.Abs(guard.FloorPosition - game.State.ElevatorFloorPosition) < 0.001f,
            "A riding guard must stay on the shared elevator.");
    }
    if (Math.Abs(guard.FloorPosition - Math.Round(guard.FloorPosition)) < 0.001f)
        floorsVisited.Add(guard.Floor);
    previousGuardX = guard.X;
    previousGuardFloor = guard.FloorPosition;
}
Check(sawRide && floorsVisited.Count == GameRules.FloorCount,
    "A roaming guard should use the elevator and reach every floor.");

game = new GameApi(CreateService(new LevelRepository()));
var productionGuardUsedEscalator = false;
for (var frame = 0; frame < 60 * 30; frame++)
{
    Advance(game, 1, crouch: true);
    Check(!game.State.Enemies.Any(enemy => enemy.IsRidingElevator),
        "Production guards should not frequently occupy the elevator.");
    productionGuardUsedEscalator |= game.State.Enemies.Any(enemy => enemy.IsOnEscalator);
}
Check(productionGuardUsedEscalator, "Production guards should use escalators.");

var rareLiftLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(0, 350f, 350f, 350f) },
    Array.Empty<LightDefinition>(), new[] { new EscalatorDefinition(0, 380f, 400f) })
{
    FloorCount = 2,
    TimeLimitSeconds = 600f
};
game = new GameApi(CreateService(new FixedLevel(rareLiftLevel)));
var escalatorTrips = 0;
var wasOnEscalator = false;
var tookRareLift = false;
for (var frame = 0; frame < 60 * 300 && !tookRareLift; frame++)
{
    Advance(game, 1, crouch: true);
    var guard = game.State.Enemies[0];
    if (guard.IsOnEscalator && !wasOnEscalator)
        escalatorTrips++;
    wasOnEscalator = guard.IsOnEscalator;
    tookRareLift = guard.IsRidingElevator;
    Check(!game.State.Lost, "The lift-frequency check must not end the game early.");
}
Check(tookRareLift && escalatorTrips == GameRules.EscalatorTripsPerElevatorTrip,
    "With an escalator available, a guard should take the lift only after 24 escalator trips.");

game = new GameApi(CreateService(new FixedLevel(roamingLevel)));
for (var frame = 0; frame < 60 * 30 && !game.State.Enemies[0].IsRidingElevator; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.Enemies[0].IsRidingElevator, "Guard should board the elevator.");
for (var frame = 0; frame < 100; frame++)
    game.Update(new GameInput(1, false, false, false, false), 1f / 60f);
Check(Math.Abs(game.State.PlayerX - GameRules.ElevatorX) is > 25f and < 60f,
    "Player should reach the safe call position beside the shaft.");
var carBeforeCall = game.State.ElevatorFloorPosition;
for (var frame = 0; frame < 60 * 8 && game.State.ElevatorFloorPosition > 0f; frame++)
    game.Update(new GameInput(0, true, false, false, true), 1f / 60f);
Check(carBeforeCall > 0f && game.State.ElevatorFloorPosition == 0f && game.State.Lives == 3,
    "The player should be able to call an away elevator safely from beside the shaft.");

var queueLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[]
    {
        new EnemyDefinition(1, 470f, 522f, 500f),
        new EnemyDefinition(2, 470f, 522f, 500f),
        new EnemyDefinition(3, 470f, 522f, 500f),
        new EnemyDefinition(4, 470f, 522f, 500f)
    },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(queueLevel)));
var guardsWhoRode = new HashSet<int>();
for (var frame = 0; frame < 60 * 90 && guardsWhoRode.Count < game.State.Enemies.Count; frame++)
{
    Advance(game, 1, crouch: true);
    for (var index = 0; index < game.State.Enemies.Count; index++)
        if (game.State.Enemies[index].IsRidingElevator)
            guardsWhoRode.Add(index);
}
Check(guardsWhoRode.Count == game.State.Enemies.Count,
    "Waiting guards should all get a turn on the elevator.");

var sharedCarLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(0, 800f, 900f, 850f) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(sharedCarLevel)));
for (var frame = 0; frame < 106; frame++)
    game.Update(new GameInput(1, false, false, false, false), 1f / 60f);
game.Update(new GameInput(1, false, false, false, false), 1f / 210f);
for (var frame = 0; frame < 60 * 15 && !game.State.Enemies[0].IsRidingElevator; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.Enemies[0].IsRidingElevator && game.State.Lives == 3,
    "A guard should be able to board the car while the player is aboard.");
game.Update(new GameInput(0, true, false, true, false), 1f / 60f);
Check(game.State.Enemies[0].Defeated && !game.State.Enemies[0].IsRidingElevator,
    "Defeating a guard on the elevator should release its place on the car.");
for (var frame = 0; frame < 20; frame++)
{
    game.Update(new GameInput(0, true, false, false, false), 1f / 60f);
    Check(Math.Abs(game.State.FloorPosition - game.State.ElevatorFloorPosition) < 0.001f,
        "The player should still be able to control the car after defeating a guard.");
}
var sharedFloor = game.State.FloorPosition;
game.Update(new GameInput(-1, false, false, false, false), 0.5f);
Check(Math.Abs(game.State.PlayerX - GameRules.ElevatorX) < 25f &&
      Math.Abs(game.State.FloorPosition - game.State.ElevatorFloorPosition) < 0.001f &&
      Math.Abs(game.State.FloorPosition - sharedFloor) <= GameRules.ElevatorSpeed * 0.5f,
    "The player should not step off or teleport while between floors.");

var takeoverLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(3, 520f, 550f, 530f) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
game = new GameApi(CreateService(new FixedLevel(takeoverLevel)));
for (var frame = 0; frame < 60 * 15 && game.State.ElevatorFloorPosition < 0.1f; frame++)
    Advance(game, 1, crouch: true);
Check(game.State.ElevatorFloorPosition >= 0.1f, "The car should respond to a guard's call.");
for (var frame = 0; frame < 106; frame++)
    game.Update(new GameInput(1, false, false, false, false), 1f / 60f);
game.Update(new GameInput(1, false, false, false, false), 1f / 210f);
for (var frame = 0; frame < 60 * 10 && !game.State.Enemies[0].IsRidingElevator; frame++)
    Advance(game, 1);
Check(game.State.Enemies[0].IsRidingElevator, "Guard should board before the player calls the car.");
var guardFloorBeforeCall = game.State.Enemies[0].FloorPosition;
for (var frame = 0; frame < 45; frame++)
{
    game.Update(new GameInput(0, true, false, false, false), 1f / 60f);
    Check(game.State.Enemies[0].IsRidingElevator &&
          Math.Abs(game.State.Enemies[0].FloorPosition - game.State.ElevatorFloorPosition) < 0.001f,
        "A guard already aboard should be carried when the player calls the car.");
}
Check(game.State.Enemies[0].FloorPosition < guardFloorBeforeCall,
    "The player should be able to redirect a guard's occupied car.");

var titleMenu = new TitleMenu();
Check(titleMenu.Confirm(Array.Empty<int>()).Action == TitleAction.NewGame,
    "The title menu should start with a new-game option.");
titleMenu.Move(1, Array.Empty<int>());
titleMenu.Confirm(Array.Empty<int>());
Check(titleMenu.IsLevelSelect && titleMenu.Confirm(Array.Empty<int>()).Action == TitleAction.None,
    "Level selection must not start any level when none are completed.");
Check(titleMenu.Back(), "Escape should return from level selection to the title menu.");
var completedForMenu = new[] { 1, 3 };
titleMenu.Confirm(completedForMenu);
Check(titleMenu.Confirm(completedForMenu) == new TitleSelection(TitleAction.PlaySelectedLevel, 3),
    "Level selection should initially highlight the latest completed level.");
titleMenu.Move(-1, completedForMenu);
Check(titleMenu.Confirm(completedForMenu) == new TitleSelection(TitleAction.PlaySelectedLevel, 1),
    "Navigation should select only actual completed levels, including nonconsecutive records.");
titleMenu.Show(true);
Check(titleMenu.Confirm(completedForMenu).Action == TitleAction.Resume,
    "Returning to the title during a mission should offer resume.");
titleMenu.Show(false, true);
Check(titleMenu.Confirm(completedForMenu).Action == TitleAction.Continue,
    "A saved run should be offered after signing in.");
foreach (var (canResume, hasSavedRun) in new[] { (false, false), (false, true), (true, false) })
{
    titleMenu.Show(canResume, hasSavedRun);
    Check(titleMenu.Options.Contains(TitleAction.HighScores),
        "High scores should be available on every title menu.");
    var highScoresIndex = titleMenu.Options.ToList().IndexOf(TitleAction.HighScores);
    for (var index = 0; index < highScoresIndex; index++)
        titleMenu.Move(1, completedForMenu);
    Check(titleMenu.Confirm(completedForMenu).Action == TitleAction.HighScores,
        "Selecting high scores should open the score board.");
    titleMenu.ShowHighScores();
    Check(titleMenu.IsShowingHighScores && titleMenu.Back() && !titleMenu.IsShowingHighScores,
        "The high-score board should return to the title menu.");
    titleMenu.Show(canResume, hasSavedRun);
    var creditsIndex = titleMenu.Options.ToList().IndexOf(TitleAction.Credits);
    Check(creditsIndex >= 0, "Credits should be available on every title menu.");
    for (var index = 0; index < creditsIndex; index++)
        titleMenu.Move(1, completedForMenu);
    Check(titleMenu.Confirm(completedForMenu).Action == TitleAction.Credits,
        "Selecting credits should open the credits screen.");
}
var cheatMenu = new TitleMenu();
var cheatMenuLevels = Enumerable.Range(1, 100).ToArray();
cheatMenu.Move(1, cheatMenuLevels);
cheatMenu.Confirm(cheatMenuLevels, startAtFirstLevel: true);
Check(cheatMenu.Confirm(cheatMenuLevels) == new TitleSelection(TitleAction.PlaySelectedLevel, 1),
    "The all-level selector should start at level one.");
cheatMenu.Move(10, cheatMenuLevels);
Check(cheatMenu.Confirm(cheatMenuLevels).LevelNumber == 11,
    "Page navigation should advance by ten levels.");
cheatMenu.Move(1000, cheatMenuLevels);
Check(cheatMenu.Confirm(cheatMenuLevels).LevelNumber == 100,
    "Page navigation must stop at the highest selectable level.");
cheatMenu.Move(-1000, cheatMenuLevels);
Check(cheatMenu.Confirm(cheatMenuLevels).LevelNumber == 1,
    "Page navigation must stop at level one.");

var loginForm = new LoginForm();
foreach (var character in "Al1!ce") loginForm.Type(character);
loginForm.Move(1);
foreach (var character in "PassWord1!") loginForm.Type(character);
Check(loginForm.Username == "AL1CE" && loginForm.Password == "PassWord1!",
    "The login form should normalize usernames while preserving password case.");
loginForm.ToggleMode();
Check(loginForm.Registering && loginForm.Password.Length == 0 && loginForm.Confirmation.Length == 0,
    "Switching account modes must clear entered passwords.");

var missionProgress = new MemoryProgressRepository();
var mission = new GameApi(new GameService(new UnopposedProductionLevels(), missionProgress));
var expectedRunScore = 0;
Check(mission.CompletedLevels.Count == 0, "A fresh player should have no selectable completed levels.");
var rejectedUncompleted = false;
try { mission.StartCompletedLevel(1); }
catch (InvalidOperationException) { rejectedUncompleted = true; }
Check(rejectedUncompleted, "Even level one must be completed before it can be selected for replay.");
for (var levelNumber = 1; levelNumber <= 3; levelNumber++)
{
    var state = mission.State;
    var expectedFloors = 10 + (levelNumber - 1) * 5;
    Check(state.LevelNumber == levelNumber && state.FloorCount == expectedFloors &&
          state.Lives == levelNumber + 2 && state.Intel == 0 &&
          state.FloorPosition == expectedFloors - 1 && state.IsIntroActive,
        "Each new level must grow by five floors and retain the rewarded lives.");
    Check(state.Doors.Count == state.RequiredIntel &&
          state.Doors.Select(door => door.Floor).Distinct().Count() == state.RequiredIntel,
        "The required files should be distributed across the building.");
    foreach (var floor in new[] { 0, expectedFloors / 2, expectedFloors - 1 })
    {
        var feet = GameRules.FloorY(floor);
        Check(Math.Abs(feet - 26f + WorldCamera.Offset(feet) - GameRules.ScreenHeight / 2f) < 0.001f,
            "The gameplay camera should center the hero on every floor.");
    }

    mission.Update(default, GameRules.IntroDuration);
    for (var floor = expectedFloors - 1; floor >= 0; floor--)
    {
        foreach (var door in state.Doors.Where(door => door.Floor == floor))
            WalkTo(mission, door.X);
        if (floor == 0)
            break;
        if (floor == 1)
        {
            var parkingElevator = state.Elevators.First(car => car.BottomFloor == 0 && car.TopFloor >= 1);
            WalkTo(mission, parkingElevator.X - 40f);
            mission.Update(new GameInput(0, false, true, false, false),
                Math.Abs(parkingElevator.FloorPosition - 1f) / GameRules.ElevatorSpeed + 0.01f);
            Check(Math.Abs(parkingElevator.FloorPosition - 1f) < 0.001f,
                "The parking elevator must respond to a call from the first floor.");
            WalkTo(mission, parkingElevator.X);
            mission.Update(new GameInput(0, false, true, false, false), 1f / GameRules.ElevatorSpeed + 0.01f);
            Check(state.FloorPosition == 0f, "The final descent to parking must be possible by elevator.");
            continue;
        }
        var escalator = state.Escalators.First(item => item.LowerFloor == floor - 1);
        WalkTo(mission, escalator.UpperX);
        mission.Update(new GameInput(0, false, true, false, false), 1f / 60f);
        Advance(mission, 121);
        Check(Math.Abs(state.FloorPosition - (floor - 1)) < 0.001f,
            "Adjacent floors above parking must be reachable by escalator.");
    }
    Check(state.Intel == state.RequiredIntel, "All required files must be collectible on the descent.");
    Check(!state.GetawayStartedThisUpdate, "The getaway cue must not start before the hero reaches the car.");
    WalkTo(mission, 880f);
    Check(state.IsGetawayActive && state.GetawayStartedThisUpdate && !state.Won &&
          state.Lives == levelNumber + 2 &&
          BackgroundMusic.Select(false, state.Lives, state.Won, state.Lost, state.IsGetawayActive) == MusicMode.None,
        "Entering the car should trigger the getaway cue and stop mission music before awarding a life.");
    Check(mission.CompletedLevels.Count == levelNumber - 1,
        "A level must not unlock merely by reaching the car.");
    var livesBeforeGetaway = state.Lives;
    mission.Update(new GameInput(-1, true, false, true, false), GameRules.GetawayDuration - 0.1f);
    Check(state.IsGetawayActive && !state.GetawayStartedThisUpdate && !state.Won &&
          state.Lives == livesBeforeGetaway,
        "The getaway cue must not restart while gameplay is paused for the escape.");
    mission.Update(default, 0.2f);
    expectedRunScore += state.RequiredIntel * GameRules.IntelScore + GameRules.LevelCompletionScore +
                        (int)MathF.Floor(state.LevelTimeRemaining) * GameRules.TimeBonusPerSecond +
                        livesBeforeGetaway * GameRules.LifeEfficiencyBonus;
    Check(state.Won && !state.IsGetawayActive && state.Lives == livesBeforeGetaway + 1 &&
          state.Score == expectedRunScore,
        "Completing the getaway must award exactly one life.");
    Check(mission.CompletedLevels.SequenceEqual(Enumerable.Range(1, levelNumber)),
        "The completed level should become selectable only after the getaway.");
    mission.Update(default, 1f);
    Check(state.Lives == livesBeforeGetaway + 1, "The completion reward must not repeat.");
    mission.NextLevel();
    Check(!state.GetawayStartedThisUpdate, "The next level must not replay the previous getaway cue.");
}
var continuedMission = new GameApi(new GameService(new UnopposedProductionLevels(), missionProgress));
Check(continuedMission.SavedCheckpoint == new RunCheckpoint(4, 6, expectedRunScore),
    "Completing a level should save the next level and bonus life together.");
continuedMission.ContinueSavedRun();
Check(continuedMission.State.LevelNumber == 4 && continuedMission.State.Lives == 6 &&
      continuedMission.State.Intel == 0 && continuedMission.State.Score == expectedRunScore &&
      continuedMission.State.IsIntroActive,
    "Continuing after a restart should begin the saved level with saved lives.");
mission.Reset();
Check(mission.State.LevelNumber == 1 && mission.State.FloorCount == 10 &&
      mission.State.Lives == 3 && mission.State.Intel == 0 && mission.State.IsIntroActive,
    "Restarting must return to the first level with the initial lives.");
Check(mission.CompletedLevels.SequenceEqual(new[] { 1, 2, 3 }),
    "Starting a new game must not erase completed-level unlocks.");
var restoredMission = new GameApi(new GameService(new UnopposedProductionLevels(), missionProgress));
restoredMission.StartCompletedLevel(2);
Check(restoredMission.State.LevelNumber == 2 && restoredMission.State.Lives == 3 &&
      restoredMission.State.Intel == 0 && restoredMission.State.IsIntroActive,
    "A completed level should be replayable after reloading progress with fresh lives.");
rejectedUncompleted = false;
try { restoredMission.StartCompletedLevel(4); }
catch (InvalidOperationException) { rejectedUncompleted = true; }
Check(rejectedUncompleted && restoredMission.State.LevelNumber == 2,
    "A level that has not been completed must remain locked without changing the current mission.");

var failureProgress = new MemoryProgressRepository { FailWrites = true };
var saveFailureGame = new GameApi(new GameService(new FixedLevel(new LevelDefinition(
    Enumerable.Range(0, 4).Select(_ => new DoorDefinition(0, 200f)).ToArray(),
    Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())),
    failureProgress));
WalkTo(saveFailureGame, 880f);
saveFailureGame.Update(default, GameRules.GetawayDuration);
Check(saveFailureGame.State.ProgressError is not null && !saveFailureGame.State.ProgressConflict &&
      !saveFailureGame.State.Won &&
      saveFailureGame.CompletedLevels.Count == 0 && saveFailureGame.State.Lives == 3 &&
      failureProgress.WriteAttempts == 1,
    "A failed save must be reported without falsely unlocking the level or awarding a life.");
saveFailureGame.Update(default, 1f);
Check(!saveFailureGame.State.Won && saveFailureGame.State.Lives == 3 && failureProgress.WriteAttempts == 1,
    "A failed save must pause completion until it is retried.");
failureProgress.FailWrites = false;
saveFailureGame.RetryProgressSave();
Check(saveFailureGame.State.ProgressError is null && saveFailureGame.State.Won &&
      saveFailureGame.State.Lives == 4 && failureProgress.WriteAttempts == 2 &&
      saveFailureGame.CompletedLevels.SequenceEqual(new[] { 1 }),
    "Retrying a successful save should unlock the level and award one life.");

var progressDirectory = Path.Combine(Path.GetTempPath(), "ElevatorChecks-" + Guid.NewGuid().ToString("N"));
var progressPath = Path.Combine(progressDirectory, "progress.json");
var conflictProgressPath = Path.Combine(progressDirectory, "conflict.json");
var legacyProgressPath = Path.Combine(progressDirectory, "legacy.json");
var highScoresPath = Path.Combine(progressDirectory, "high-scores.json");
try
{
    var fileProgress = new FileProgressRepository(progressPath);
    Check(fileProgress.LoadCompletedLevels().Count == 0, "A missing progress file should represent a new player.");
    fileProgress.RecordCompletedLevel(2);
    new FileProgressRepository(progressPath).RecordCompletedLevel(4);
    var rejectedStaleSave = false;
    try { fileProgress.RecordCompletedLevel(2); }
    catch (ProgressConflictException) { rejectedStaleSave = true; }
    Check(rejectedStaleSave, "A stale repository must not overwrite progress saved by another instance.");
    fileProgress.LoadProgress();
    fileProgress.RecordCompletedLevel(2);
    Check(new FileProgressRepository(progressPath).LoadCompletedLevels().SequenceEqual(new[] { 2, 4 }),
        "Reloaded progress should retain both completed levels and avoid duplicates.");
    fileProgress.SaveCheckpoint(new RunCheckpoint(4, 2, 9876));
    new FileProgressRepository(progressPath).RecordCompletedLevel(5, new RunCheckpoint(6, 3, 9876));
    var restoredProgress = new FileProgressRepository(progressPath).LoadProgress();
    Check(restoredProgress.CompletedLevels.SequenceEqual(new[] { 2, 4, 5 }) &&
          restoredProgress.Checkpoint == new RunCheckpoint(6, 3, 9876),
        "Completed levels and the next checkpoint must be stored together and survive reopening.");

    var seedProgress = new FileProgressRepository(conflictProgressPath);
    seedProgress.SaveCheckpoint(new RunCheckpoint(1, 3));
    var winningLevel = new LevelDefinition(
        Enumerable.Range(0, 4).Select(_ => new DoorDefinition(0, 200f)).ToArray(),
        Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
    var losingLevel = winningLevel with
    {
        Enemies = new[] { new EnemyDefinition(0, 100f, 100f, 100f, false) }
    };
    var firstInstance = new GameApi(new GameService(new FixedLevel(winningLevel),
        new FileProgressRepository(conflictProgressPath)));
    var staleInstance = new GameApi(new GameService(new FixedLevel(losingLevel),
        new FileProgressRepository(conflictProgressPath)));
    WalkTo(firstInstance, 880f);
    firstInstance.Update(default, GameRules.GetawayDuration);
    Check(firstInstance.State.Won, "The first instance should finish the level and save its checkpoint.");
    staleInstance.Update(default, 1f / 60f);
    Check(staleInstance.State.ProgressConflict && staleInstance.State.ProgressError is not null &&
          staleInstance.State.Lives == 2,
        "A stale instance losing a life should report a save conflict and pause.");
    staleInstance.RetryProgressSave();
    var conflictSaved = new FileProgressRepository(conflictProgressPath).LoadProgress();
    Check(staleInstance.State.ProgressConflict &&
          conflictSaved.Checkpoint == new RunCheckpoint(2, 4, firstInstance.State.Score) &&
          conflictSaved.CompletedLevels.SequenceEqual(new[] { 1 }),
        "Retrying a stale save must not overwrite the newer checkpoint or completed level.");
    var reloadedInstance = new GameApi(new GameService(new FixedLevel(winningLevel),
        new FileProgressRepository(conflictProgressPath)));
    Check(reloadedInstance.SavedCheckpoint == new RunCheckpoint(2, 4, firstInstance.State.Score) &&
          reloadedInstance.CompletedLevels.SequenceEqual(new[] { 1 }) && !reloadedInstance.State.ProgressConflict,
        "Signing in again should load the newer progress.");

    var sameValueA = new FileProgressRepository(conflictProgressPath);
    var sameValueB = new FileProgressRepository(conflictProgressPath);
    sameValueA.LoadProgress();
    sameValueB.LoadProgress();
    sameValueA.SaveCheckpoint(new RunCheckpoint(2, 4));
    rejectedStaleSave = false;
    try { sameValueB.SaveCheckpoint(new RunCheckpoint(1, 2)); }
    catch (ProgressConflictException) { rejectedStaleSave = true; }
    Check(rejectedStaleSave, "A new revision must invalidate stale saves even if its values did not change.");

    File.WriteAllText(legacyProgressPath, "[1,2]");
    var legacyA = new FileProgressRepository(legacyProgressPath);
    var legacyB = new FileProgressRepository(legacyProgressPath);
    Check(legacyA.LoadProgress().CompletedLevels.SequenceEqual(new[] { 1, 2 }),
        "Legacy progress arrays should still load.");
    legacyB.LoadProgress();
    legacyA.SaveCheckpoint(new RunCheckpoint(3, 3));
    rejectedStaleSave = false;
    try { legacyB.SaveCheckpoint(new RunCheckpoint(1, 2)); }
    catch (ProgressConflictException) { rejectedStaleSave = true; }
    Check(rejectedStaleSave, "Migrating legacy progress must still detect another instance's stale write.");

    File.WriteAllText(legacyProgressPath, "{\"CompletedLevels\":[1],\"Checkpoint\":{\"LevelNumber\":2,\"Lives\":3}}");
    var oldClientProgress = new FileProgressRepository(legacyProgressPath);
    Check(oldClientProgress.LoadProgress().Checkpoint == new RunCheckpoint(2, 3),
        "Older progress files without a score should resume with a zero score.");
    File.WriteAllText(legacyProgressPath, "{\"CompletedLevels\":[1],\"Checkpoint\":{\"LevelNumber\":2,\"Lives\":2}}");
    rejectedStaleSave = false;
    try { oldClientProgress.SaveCheckpoint(new RunCheckpoint(3, 4)); }
    catch (ProgressConflictException) { rejectedStaleSave = true; }
    Check(rejectedStaleSave, "Changes written without a revision must also be detected.");

    var fileHighScores = new FileHighScoreRepository(highScoresPath);
    for (var index = 0; index < 12; index++)
        fileHighScores.RecordHighScore(new HighScoreEntry($"PLAYER{index:00}", index * 100, index + 1));
    var idempotentEntry = new HighScoreEntry("PLAYER99", 1200, 15, Guid.NewGuid().ToString("N"));
    fileHighScores.RecordHighScore(idempotentEntry);
    fileHighScores.RecordHighScore(idempotentEntry);
    var loadedHighScores = new FileHighScoreRepository(highScoresPath).LoadHighScores();
    Check(loadedHighScores.Count == 10 && loadedHighScores[0] == idempotentEntry &&
          loadedHighScores.Count(entry => entry.RunId == idempotentEntry.RunId) == 1 &&
          loadedHighScores[^1] == new HighScoreEntry("PLAYER03", 300, 4),
        "The shared high-score file should persist the ten highest runs and ignore duplicate submissions.");

    var pendingSubmission = new HighScoreEntry("RETRY", 1234, 3, Guid.NewGuid().ToString("N"));
    var gameOverProgress = new FileProgressRepository(progressPath);
    gameOverProgress.LoadProgress();
    gameOverProgress.SaveGameOver(pendingSubmission);
    var interruptedSubmission = new FileProgressRepository(progressPath).LoadProgress();
    Check(interruptedSubmission.Checkpoint is null &&
          interruptedSubmission.PendingHighScore == pendingSubmission,
        "Game-over progress should atomically preserve a pending score before clearing the run.");
    var pendingProgress = new FileProgressRepository(progressPath);
    pendingProgress.LoadProgress();
    pendingProgress.ClearPendingHighScore(pendingSubmission.RunId);
    Check(new FileProgressRepository(progressPath).LoadProgress().PendingHighScore is null,
        "A completed leaderboard submission should clear its durable pending entry.");

    File.Delete(legacyProgressPath);
    var missingA = new FileProgressRepository(legacyProgressPath);
    var missingB = new FileProgressRepository(legacyProgressPath);
    missingA.LoadProgress();
    missingB.LoadProgress();
    missingA.SaveCheckpoint(null);
    rejectedStaleSave = false;
    try { missingB.SaveCheckpoint(null); }
    catch (ProgressConflictException) { rejectedStaleSave = true; }
    Check(rejectedStaleSave, "Creating a previously missing save must invalidate another instance's snapshot.");

    using (new FileStream(progressPath + ".lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
    {
        var rejectedLockedSave = false;
        try { fileProgress.RecordCompletedLevel(5); }
        catch (IOException) { rejectedLockedSave = true; }
        Check(rejectedLockedSave, "A concurrent progress write must be reported rather than overwrite another save.");
        rejectedLockedSave = false;
        try { fileProgress.SaveCheckpoint(new RunCheckpoint(2, 1)); }
        catch (IOException) { rejectedLockedSave = true; }
        Check(rejectedLockedSave, "A concurrent checkpoint write must also be reported.");
    }
    var sparseProgressGame = new GameApi(new GameService(new FixedLevel(emptyLevel),
        new FileProgressRepository(progressPath)));
    sparseProgressGame.StartCompletedLevel(4);
    rejectedUncompleted = false;
    try { sparseProgressGame.StartCompletedLevel(3); }
    catch (InvalidOperationException) { rejectedUncompleted = true; }
    Check(rejectedUncompleted && sparseProgressGame.State.LevelNumber == 4,
        "Uncompleted gaps in persisted progress must remain locked.");
    File.WriteAllText(progressPath, "not json");
    var rejectedCorruptProgress = false;
    try { fileProgress.LoadCompletedLevels(); }
    catch (InvalidDataException) { rejectedCorruptProgress = true; }
    Check(rejectedCorruptProgress, "Corrupt progress must be reported rather than silently erased.");
    File.WriteAllText(progressPath, "[1,0]");
    rejectedCorruptProgress = false;
    try { fileProgress.RecordCompletedLevel(3); }
    catch (InvalidDataException) { rejectedCorruptProgress = true; }
    Check(rejectedCorruptProgress && File.ReadAllText(progressPath) == "[1,0]",
        "Invalid level numbers must be reported without overwriting existing progress.");
    File.WriteAllText(progressPath, "{\"CompletedLevels\":[2],\"Checkpoint\":{\"LevelNumber\":2,\"Lives\":0}}");
    rejectedCorruptProgress = false;
    try { fileProgress.LoadProgress(); }
    catch (InvalidDataException) { rejectedCorruptProgress = true; }
    Check(rejectedCorruptProgress, "An invalid saved checkpoint must be reported rather than silently reset.");
}
finally
{
    File.Delete(progressPath);
    File.Delete(progressPath + ".lock");
    File.Delete(conflictProgressPath);
    File.Delete(conflictProgressPath + ".lock");
    File.Delete(legacyProgressPath);
    File.Delete(legacyProgressPath + ".lock");
    File.Delete(highScoresPath);
    File.Delete(highScoresPath + ".lock");
    if (Directory.Exists(progressDirectory))
        Directory.Delete(progressDirectory);
}

var gated = new GameApi(CreateService(new FixedLevel(new LevelDefinition(
    Array.Empty<DoorDefinition>(), Array.Empty<EnemyDefinition>(),
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>()))));
WalkTo(gated, 880f);
Check(!gated.State.IsGetawayActive && !gated.State.Won,
    "Reaching the car without four files must not start the getaway.");
var rejectedEarlyNext = false;
try { gated.NextLevel(); }
catch (InvalidOperationException) { rejectedEarlyNext = true; }
Check(rejectedEarlyNext, "The next level must not be available before completion.");

var timeoutLevel = new LevelDefinition(
    new[] { new DoorDefinition(0, 100f) },
    Array.Empty<EnemyDefinition>(), Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>())
{
    FloorCount = 2,
    RequiredIntel = 1
};
var deathPenaltyLevel = timeoutLevel with
{
    Doors = Array.Empty<DoorDefinition>(),
    Enemies = new[] { new EnemyDefinition(0, 100f, 100f, 100f, false) },
    TimeLimitSeconds = 300f
};
var scaledPenaltyGame = new GameApi(CreateService(new FixedLevel(deathPenaltyLevel with
{
    FloorCount = 10,
    TimeLimitSeconds = null
})));
scaledPenaltyGame.Update(default, 0f);
Check(scaledPenaltyGame.State.LevelTimeRemaining == 135f,
    "The first death on a ten-floor level should deduct 15 seconds from its 150-second limit.");

var deathPenaltyProgress = new MemoryProgressRepository();
deathPenaltyProgress.SaveCheckpoint(new RunCheckpoint(1, 5));
var deathPenaltyGame = new GameApi(new GameService(new FixedLevel(deathPenaltyLevel), deathPenaltyProgress));
deathPenaltyGame.ContinueSavedRun();
for (var death = 1; death <= 4; death++)
{
    var beforePenalty = deathPenaltyGame.State.LevelTimeRemaining;
    deathPenaltyGame.Update(default, 0f);
    Check(deathPenaltyGame.State.Lives == 5 - death && !deathPenaltyGame.State.Lost &&
          Math.Abs(deathPenaltyGame.State.LevelTimeRemaining -
                   (beforePenalty - 300f * Math.Min(death, 3) / 10f)) < 0.001f,
        "Each death must deduct the escalating percentage of the level's starting time.");
    if (death < 4)
        deathPenaltyGame.Update(default, 1.6f);
}
deathPenaltyGame.ContinueSavedRun();
deathPenaltyGame.Update(default, 0f);
Check(deathPenaltyGame.State.Lost && deathPenaltyGame.State.LevelTimeRemaining == 270f,
    "Continuing a saved level must reset the timer and restart penalties at 10%.");
Check(deathPenaltyGame.State.GameOverReason == GameOverReason.OutOfLives,
    "Losing the last life must show the out-of-lives screen.");

var nearPenaltyGame = new GameApi(CreateService(
    new FixedLevel(deathPenaltyLevel with { TimeLimitSeconds = 10f })));
nearPenaltyGame.Update(default, 8.9f);
Check(!nearPenaltyGame.State.Lost && nearPenaltyGame.State.Lives == 2 &&
      Math.Abs(nearPenaltyGame.State.LevelTimeRemaining - 0.1f) < 0.001f,
    "A penalty that leaves time on the clock should not end the run.");
nearPenaltyGame.Update(default, 0.2f);
Check(nearPenaltyGame.State.Lost && nearPenaltyGame.State.Lives == 2 &&
      nearPenaltyGame.State.LevelTimeRemaining == 0f &&
      nearPenaltyGame.State.GameOverReason == GameOverReason.OutOfTime,
    "Running out of time must end the run even when lives remain.");

var penaltyGameOverProgress = new MemoryProgressRepository();
penaltyGameOverProgress.SaveCheckpoint(new RunCheckpoint(1, 3, 500));
var penaltyGameOverBoard = new MemoryHighScoreRepository();
var penaltyGameOver = new GameApi(new GameService(
    new FixedLevel(deathPenaltyLevel with { TimeLimitSeconds = 10f }), penaltyGameOverProgress,
    playerName: "PENALTY", highScoreRepository: penaltyGameOverBoard));
penaltyGameOver.ContinueSavedRun();
penaltyGameOverProgress.FailWrites = true;
penaltyGameOver.Update(default, 9.5f);
Check(penaltyGameOver.State.Lost && penaltyGameOver.State.Lives == 2 &&
      penaltyGameOver.State.LevelTimeRemaining == 0f &&
      penaltyGameOver.State.GameOverReason == GameOverReason.OutOfTime &&
      penaltyGameOver.State.ProgressError is not null &&
      penaltyGameOver.SavedCheckpoint is not null,
    "A fatal time penalty must end the run but retain a failed game-over save for retry.");
penaltyGameOverProgress.FailWrites = false;
penaltyGameOver.RetryProgressSave();
Check(penaltyGameOver.State.ProgressError is null && penaltyGameOver.SavedCheckpoint is null &&
      penaltyGameOverBoard.LoadHighScores().Single().Score == 500,
    "Retrying must save the final score and clear the run before leaving the game-over screen.");
penaltyGameOver.Reset();
Check(penaltyGameOver.State.GameOverReason is null && !penaltyGameOver.State.Lost,
    "Starting a new run must clear its game-over reason.");

var timeoutProgress = new MemoryProgressRepository();
timeoutProgress.SaveCheckpoint(new RunCheckpoint(1, 2, 500));
var timeoutBoard = new MemoryHighScoreRepository();
var timeoutGame = new GameApi(new GameService(new FixedLevel(timeoutLevel), timeoutProgress,
    playerName: "TIMEOUT", highScoreRepository: timeoutBoard));
timeoutGame.ContinueSavedRun();
timeoutGame.Update(default, 0f);
Check(timeoutGame.State.Score == 600 && timeoutGame.State.Intel == 1,
    "Picking up intel during a level should award its fixed score.");
timeoutGame.Update(default, GameRules.LevelTimeLimit(2));
Check(timeoutGame.State.Lost && timeoutGame.State.GameOverReason == GameOverReason.OutOfTime &&
      timeoutGame.State.Lives == 2 && timeoutGame.State.Score == 600 &&
      timeoutGame.State.Intel == 1 && timeoutGame.SavedCheckpoint is null &&
      timeoutBoard.LoadHighScores().Single() is { PlayerName: "TIMEOUT", Score: 600 },
    "Running out of time must end the run and retain its earned score.");
timeoutGame.Update(new GameInput(1, true, false, true, false), 10f);
Check(timeoutGame.State.Lost && timeoutGame.State.Score == 600 &&
      timeoutGame.SavedCheckpoint is null && timeoutBoard.LoadHighScores().Count == 1,
    "A timed-out game must stay over and not start a new run automatically.");
var finalTimeoutProgress = new MemoryProgressRepository();
finalTimeoutProgress.SaveCheckpoint(new RunCheckpoint(1, 1, 700));
var finalTimeout = new GameApi(new GameService(new FixedLevel(timeoutLevel), finalTimeoutProgress));
finalTimeout.ContinueSavedRun();
finalTimeout.Update(default, GameRules.LevelTimeLimit(2));
Check(finalTimeout.State.Lost && finalTimeout.State.GameOverReason == GameOverReason.OutOfTime &&
      finalTimeout.State.Score == 700 &&
      finalTimeoutProgress.LoadProgress().Checkpoint is null,
    "Running out of time with the last life should show the time screen and clear its checkpoint.");

var scoreBoard = new MemoryHighScoreRepository();
var scoredLossLevel = new LevelDefinition(
    Enumerable.Range(0, 4).Select(_ => new DoorDefinition(0, 100f)).ToArray(),
    new[] { new EnemyDefinition(0, 100f, 100f, 100f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
var scoredLoss = new GameApi(new GameService(new FixedLevel(scoredLossLevel),
    new MemoryProgressRepository(), playerName: "SCORER", highScoreRepository: scoreBoard));
scoredLoss.Update(default, 0f);
for (var frame = 0; frame < 1000 && !scoredLoss.State.Lost; frame++)
    scoredLoss.Update(default, 1f / 60f);
Check(scoredLoss.State.Lost && scoreBoard.LoadHighScores().Single() is
      { PlayerName: "SCORER", Score: 400, LevelNumber: 1, RunId.Length: 32 },
    "A run should be submitted to the shared high-score board when all lives are lost.");
scoredLoss.Update(new GameInput(1, true, false, true, false), 10f);
Check(scoredLoss.State.Lost && scoredLoss.SavedCheckpoint is null &&
      scoreBoard.LoadHighScores().Count == 1,
    "A game lost by running out of lives must stay over until a new game is explicitly started.");
scoredLoss.RefreshHighScores();
Check(scoredLoss.HighScores.Single().PlayerName == "SCORER",
    "The current player should be able to refresh and view the shared high-score board.");
var failingScoreBoard = new MemoryHighScoreRepository { FailWrites = true };
var failedScoreProgress = new MemoryProgressRepository();
var failedScoreSave = new GameApi(new GameService(new FixedLevel(scoredLossLevel),
    failedScoreProgress, playerName: "RETRY", highScoreRepository: failingScoreBoard));
failedScoreSave.Update(default, 0f);
for (var frame = 0; frame < 1000 && !failedScoreSave.State.Lost; frame++)
    failedScoreSave.Update(default, 1f / 60f);
Check(failedScoreSave.State.ProgressError is not null && failingScoreBoard.WriteAttempts == 1 &&
      failedScoreProgress.LoadProgress() is { Checkpoint: null, PendingHighScore: not null },
    "A failed high-score save should be reported and durably queued before clearing the run.");
failingScoreBoard.FailWrites = false;
var recoveredScore = new GameApi(new GameService(new FixedLevel(scoredLossLevel),
    failedScoreProgress, playerName: "RETRY", highScoreRepository: failingScoreBoard));
Check(recoveredScore.State.ProgressError is null &&
      failingScoreBoard.LoadHighScores().Single() is { PlayerName: "RETRY", Score: 400, LevelNumber: 1 } &&
      failedScoreProgress.LoadProgress().PendingHighScore is null,
    "Signing in again should retry and clear a durable score submission exactly once.");
var sameTickBoard = new MemoryHighScoreRepository();
var sameTickProgress = new MemoryProgressRepository();
sameTickProgress.SaveCheckpoint(new RunCheckpoint(1, 1));
var sameTickLevel = new LevelDefinition(
    Array.Empty<DoorDefinition>(),
    new[] { new EnemyDefinition(0, 100f, 100f, 100f) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
var sameTickLoss = new GameApi(new GameService(new FixedLevel(sameTickLevel), sameTickProgress,
    playerName: "LASTTICK", highScoreRepository: sameTickBoard));
sameTickLoss.ContinueSavedRun();
sameTickLoss.Update(new GameInput(0, false, false, false, false, Interact: true), 0f);
Check(sameTickLoss.State.Lost && sameTickLoss.State.Score == GameRules.SealedEntranceScore &&
      sameTickBoard.LoadHighScores().Single().Score == sameTickLoss.State.Score,
    $"The final score submission should include all score earned in the game-over update " +
    $"(lost={sameTickLoss.State.Lost}, score={sameTickLoss.State.Score}, " +
    $"board={string.Join(",", sameTickBoard.LoadHighScores().Select(entry => entry.Score))}).");

var injured = new GameApi(CreateService(new FixedLevel(new LevelDefinition(
    Enumerable.Range(0, 4).Select(_ => new DoorDefinition(0, 200f)).ToArray(),
    new[] { new EnemyDefinition(0, 100f, 100f, 100f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>()))));
injured.Update(default, 1f / 60f);
Check(injured.State.Lives == 2, "The carryover check must first lose a life.");
for (var frame = 0; frame < 600 && !injured.State.IsGetawayActive; frame++)
    injured.Update(new GameInput(1, false, false, false, true), 1f / 60f);
Check(injured.State.IsGetawayActive && injured.State.Lives == 2,
    "The injured player should be able to reach the getaway.");
injured.Update(default, GameRules.GetawayDuration);
injured.NextLevel();
Check(injured.State.Lives == 3, "The next level must carry remaining lives plus one, not reset them.");

var checkpointLevel = new FixedLevel(new LevelDefinition(
    Array.Empty<DoorDefinition>(), new[] { new EnemyDefinition(0, 100f, 100f, 100f, false) },
    Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>()));
var checkpointProgress = new MemoryProgressRepository();
var checkpointGame = new GameApi(new GameService(checkpointLevel, checkpointProgress));
checkpointGame.Reset();
Check(checkpointProgress.LoadProgress().Checkpoint == new RunCheckpoint(1, 3),
    "Starting a new run should save its level and lives.");
checkpointProgress.FailWrites = true;
checkpointGame.Update(default, 1f / 60f);
Check(checkpointGame.State.Lives == 2 && checkpointGame.State.ProgressError is not null &&
      checkpointProgress.LoadProgress().Checkpoint == new RunCheckpoint(1, 3),
    "A failed life-loss save must report the error without overwriting the previous checkpoint.");
var pausedAnimation = checkpointGame.State.AnimationTime;
checkpointGame.Update(default, 1f);
Check(checkpointGame.State.AnimationTime == pausedAnimation,
    "Gameplay must pause while a checkpoint save has failed.");
checkpointProgress.FailWrites = false;
checkpointGame.RetryProgressSave();
Check(checkpointGame.State.Lives == 2 && checkpointGame.State.ProgressError is null &&
      checkpointProgress.LoadProgress().Checkpoint == new RunCheckpoint(1, 2),
    "Retrying a life-loss save should persist the remaining lives without losing another life.");
var reloadedCheckpoint = new GameApi(new GameService(checkpointLevel, checkpointProgress));
reloadedCheckpoint.ContinueSavedRun();
Check(reloadedCheckpoint.State.LevelNumber == 1 && reloadedCheckpoint.State.Lives == 2 &&
      reloadedCheckpoint.State.Intel == 0,
    "A saved run should restart the current level with its saved lives.");
checkpointGame.Update(default, 2f);
checkpointGame.Update(default, 1f / 60f);
Check(checkpointProgress.LoadProgress().Checkpoint == new RunCheckpoint(1, 1),
    "Each subsequent life loss should update the checkpoint.");
checkpointProgress.FailWrites = true;
checkpointGame.Update(default, 2f);
checkpointGame.Update(default, 1f / 60f);
Check(checkpointGame.State.Lost && checkpointGame.State.ProgressError is not null &&
      checkpointProgress.LoadProgress().Checkpoint == new RunCheckpoint(1, 1),
    "A failed game-over save must be reported without pretending the saved run was cleared.");
checkpointProgress.FailWrites = false;
checkpointGame.RetryProgressSave();
Check(checkpointGame.State.Lost && checkpointProgress.LoadProgress().Checkpoint is null,
    "Retrying the final life-loss save should clear the resumable run.");
var rejectedContinue = false;
try { checkpointGame.ContinueSavedRun(); }
catch (InvalidOperationException) { rejectedContinue = true; }
Check(rejectedContinue, "A finished run without lives must not be resumable.");

var profilesDirectory = Path.Combine(Path.GetTempPath(), "ElevatorProfiles-" + Guid.NewGuid().ToString("N"));
var aliceDirectory = Path.Combine(profilesDirectory, "p-ALICE");
var bobDirectory = Path.Combine(profilesDirectory, "p-BOB");
var cheaterDirectory = Path.Combine(profilesDirectory, "p-CHEATER");
try
{
    var accounts = new FileAccountRepository(profilesDirectory);
    var aliceProgress = accounts.Register("Alice", "Example-pass-1");
    aliceProgress.RecordCompletedLevel(2, new RunCheckpoint(3, 2));
    var bobProgress = accounts.Register("BOB", "Example-pass-2");
    bobProgress.SaveCheckpoint(new RunCheckpoint(1, 1));
    var aliceSaved = new FileAccountRepository(profilesDirectory).SignIn("alice", "Example-pass-1").LoadProgress();
    var bobSaved = accounts.SignIn("bob", "Example-pass-2").LoadProgress();
    Check(aliceSaved.CompletedLevels.SequenceEqual(new[] { 2 }) && aliceSaved.Checkpoint == new RunCheckpoint(3, 2) &&
          bobSaved.CompletedLevels.Count == 0 && bobSaved.Checkpoint == new RunCheckpoint(1, 1),
        "Each account should authenticate case-insensitively and retain separate progress.");
    var aliceGame = new AccountApi(new FileAccountRepository(profilesDirectory), new UnopposedProductionLevels())
        .SignIn("ALICE", "Example-pass-1");
    aliceGame.ContinueSavedRun();
    Check(aliceGame.State.LevelNumber == 3 && aliceGame.State.Lives == 2 &&
          aliceGame.CompletedLevels.SequenceEqual(new[] { 2 }) &&
          aliceGame.SelectableLevels.SequenceEqual(new[] { 2 }) && !aliceGame.HasCheatLevelAccess,
        "Signing in through the game API should restore that account's checkpoint and unlocks.");
    var rejectedNormalSelection = false;
    try { aliceGame.StartSelectedLevel(4); }
    catch (InvalidOperationException) { rejectedNormalSelection = true; }
    Check(rejectedNormalSelection && aliceGame.State.LevelNumber == 3,
        "Normal accounts must not select uncompleted levels.");
    var cheatAccounts = new AccountApi(accounts, new UnopposedProductionLevels());
    var cheatGame = cheatAccounts.Register("cheater", "Example-pass-3");
    Check(cheatGame.HasCheatLevelAccess && cheatGame.SelectableLevels.SequenceEqual(Enumerable.Range(1, 100)) &&
          cheatGame.CompletedLevels.Count == 0,
        "The CHEATER account should select levels 1 through 100 without marking them completed.");
    var productionCheatGame = new GameService(new LevelRepository(), new MemoryProgressRepository(), true);
    foreach (var level in cheatGame.SelectableLevels)
    {
        productionCheatGame.StartSelectedLevel(level);
        Check(productionCheatGame.State.LevelNumber == level,
            "Every CHEATER level should load with the production level generator.");
        foreach (var point in productionCheatGame.State.RespawnPoints)
        {
            Check(Math.Abs(point.RespawnX - point.X) >= 25f &&
                  productionCheatGame.State.SpawnPoints.All(spawn =>
                      spawn.Floor != point.Floor || Math.Abs(spawn.X - point.RespawnX) >= 30f) &&
                  productionCheatGame.State.Doors.All(door =>
                      door.Floor != point.Floor || Math.Abs(door.X - point.RespawnX) >= 30f) &&
                  productionCheatGame.State.Escalators.All(stair =>
                      (stair.LowerFloor != point.Floor ||
                       Math.Abs(stair.LowerX - point.RespawnX) > GameRules.EscalatorEntranceRadius) &&
                      (stair.LowerFloor + 1 != point.Floor ||
                       Math.Abs(stair.UpperX - point.RespawnX) > GameRules.EscalatorEntranceRadius)),
                "Respawn landings must avoid shafts, guard entrances, objectives, and escalator entrances.");
        }
    }
    cheatGame.StartSelectedLevel(100);
    Check(cheatGame.State.LevelNumber == 100 && cheatGame.State.FloorCount == 100 &&
          cheatGame.State.Lives == 3 && cheatGame.CompletedLevels.Count == 0,
        "The CHEATER account should start level 100 as a fresh run without a completion.");
    foreach (var level in new[] { 0, 101 })
    {
        var rejectedLevel = false;
        try { cheatGame.StartSelectedLevel(level); }
        catch (InvalidOperationException) { rejectedLevel = true; }
        Check(rejectedLevel && cheatGame.State.LevelNumber == 100,
            "The CHEATER selector must reject levels outside 1 through 100.");
    }
    var restoredCheat = cheatAccounts.SignIn("Cheater", "Example-pass-3");
    Check(restoredCheat.HasCheatLevelAccess && restoredCheat.SavedCheckpoint == new RunCheckpoint(100, 3) &&
          restoredCheat.CompletedLevels.Count == 0,
        "CHEATER access and its separate saved run should persist after signing in.");
    var bobGame = new AccountApi(accounts, checkpointLevel).SignIn("BOB", "Example-pass-2");
    bobGame.ContinueSavedRun();
    bobGame.Update(default, 1f / 60f);
    Check(bobGame.State.Lost && accounts.SignIn("bob", "Example-pass-2").LoadProgress().Checkpoint is null,
        "A game-over checkpoint change must persist through the real account repository.");
    bobGame.Reset();
    Check(accounts.SignIn("bob", "Example-pass-2").LoadProgress().Checkpoint == new RunCheckpoint(1, 3),
        "A restarted run must save through the real account repository.");
    Check(!File.ReadAllText(Path.Combine(aliceDirectory, "account.json")).Contains("Example-pass-1"),
        "Account files must not contain plaintext passwords.");
    var rejectedLogin = false;
    try { accounts.SignIn("ALICE", "Wrong-password"); }
    catch (InvalidOperationException) { rejectedLogin = true; }
    Check(rejectedLogin, "An incorrect password must not open another player's progress.");
    var rejectedDuplicate = false;
    try { accounts.Register("ALICE", "Another-pass-1"); }
    catch (InvalidOperationException) { rejectedDuplicate = true; }
    Check(rejectedDuplicate && accounts.SignIn("ALICE", "Example-pass-1").LoadProgress().Checkpoint == new RunCheckpoint(3, 2),
        "Registering an existing username must not replace its account or progress.");
    var rejectedName = false;
    try { accounts.Register("..\\bob", "Another-pass-1"); }
    catch (ArgumentException) { rejectedName = true; }
    Check(rejectedName, "Usernames must not escape the profile directory.");
}
finally
{
    foreach (var directory in new[] { aliceDirectory, bobDirectory, cheaterDirectory })
    {
        File.Delete(Path.Combine(directory, "account.json"));
        File.Delete(Path.Combine(directory, "progress.json"));
        File.Delete(Path.Combine(directory, "progress.json.lock"));
        if (Directory.Exists(directory))
            Directory.Delete(directory);
    }
    if (Directory.Exists(profilesDirectory))
        Directory.Delete(profilesDirectory);
}

Console.WriteLine("All gameplay checks passed.");

static void WalkTo(GameApi game, float destination)
{
    for (var frame = 0; frame < 1000 && Math.Abs(game.State.PlayerX - destination) > 0.01f; frame++)
    {
        var difference = destination - game.State.PlayerX;
        game.Update(new GameInput(Math.Sign(difference), false, false, false, false),
            Math.Min(1f / 60f, Math.Abs(difference) / 210f));
        if (game.State.IsGetawayActive)
            break;
    }
}

static LevelDefinition WallTestLevel(float playerX, IReadOnlyList<EnemyDefinition> enemies) =>
    new(Array.Empty<DoorDefinition>(), enemies, Array.Empty<LightDefinition>(),
        new[] { new EscalatorDefinition(0, 110f, 230f), new EscalatorDefinition(0, 800f, 680f) })
    {
        FloorCount = 3,
        PlayerStart = new PlayerStartDefinition(1, playerX),
        Elevators = new[] { new ElevatorDefinition(0, 2, 1, 335f) },
        Walls = new[] { new WallDefinition(1, 500f) }
    };

static bool AllLocationsReachable(LevelDefinition level)
{
    (int Floor, int Side) Node(int floor, float x) =>
        (floor, level.Walls.Any(wall => wall.Floor == floor && x > wall.X) ? 1 : 0);

    var edges = new Dictionary<(int Floor, int Side), List<(int Floor, int Side)>>();
    void Connect((int Floor, int Side) first, (int Floor, int Side) second)
    {
        if (!edges.ContainsKey(first))
            edges[first] = new();
        if (!edges.ContainsKey(second))
            edges[second] = new();
        edges[first].Add(second);
        edges[second].Add(first);
    }

    foreach (var stair in level.Escalators)
        Connect(Node(stair.LowerFloor, stair.LowerX), Node(stair.LowerFloor + 1, stair.UpperX));
    foreach (var car in level.Elevators)
        for (var floor = car.BottomFloor; floor < car.TopFloor; floor++)
            Connect(Node(floor, car.X), Node(floor + 1, car.X));

    var start = Node(level.PlayerStart.Floor, level.PlayerStart.X);
    var visited = new HashSet<(int Floor, int Side)> { start };
    var pending = new Queue<(int Floor, int Side)>();
    pending.Enqueue(start);
    while (pending.TryDequeue(out var current))
    {
        if (!edges.TryGetValue(current, out var neighbors))
            continue;
        foreach (var neighbor in neighbors)
            if (visited.Add(neighbor))
                pending.Enqueue(neighbor);
    }
    return visited.Contains(Node(0, 880f)) &&
           level.Doors.All(door => visited.Contains(Node(door.Floor, door.X)));
}

sealed class TestLevel(int enemyFloor, float enemyX) : ILevelRepository
{
    public LevelDefinition Load() => new(
        Array.Empty<DoorDefinition>(),
        new[] { new EnemyDefinition(enemyFloor, enemyX, enemyX, enemyX, false) },
        Array.Empty<LightDefinition>(), Array.Empty<EscalatorDefinition>());
}

sealed class FixedLevel(LevelDefinition level) : ILevelRepository
{
    public LevelDefinition Load() => level;
}

sealed class FixedRandom(double value) : Random
{
    public override double NextDouble() => value;
}

sealed class SequenceRandom(params double[] values) : Random
{
    private readonly Queue<double> _values = new(values);
    public int Calls { get; private set; }

    public override double NextDouble()
    {
        Calls++;
        return _values.Dequeue();
    }
}

sealed class MemoryProgressRepository : IProgressRepository
{
    private readonly SortedSet<int> _completed = new();
    private RunCheckpoint? _checkpoint;
    private HighScoreEntry? _pendingHighScore;
    public bool FailWrites { get; set; }
    public int WriteAttempts { get; private set; }

    public SavedProgress LoadProgress() => new(_completed.ToArray(), _checkpoint, _pendingHighScore);

    public void SaveCheckpoint(RunCheckpoint? checkpoint)
    {
        WriteAttempts++;
        if (FailWrites)
            throw new IOException("Progress storage is unavailable.");
        _checkpoint = checkpoint;
    }

    public IReadOnlyList<int> RecordCompletedLevel(int levelNumber, RunCheckpoint? nextCheckpoint = null)
    {
        WriteAttempts++;
        if (FailWrites)
            throw new IOException("Progress storage is unavailable.");
        _completed.Add(levelNumber);
        if (nextCheckpoint is not null)
            _checkpoint = nextCheckpoint;
        return _completed.ToArray();
    }

    public void SaveGameOver(HighScoreEntry? pendingHighScore)
    {
        WriteAttempts++;
        if (FailWrites)
            throw new IOException("Progress storage is unavailable.");
        _checkpoint = null;
        _pendingHighScore = pendingHighScore;
    }

    public void ClearPendingHighScore(string runId)
    {
        WriteAttempts++;
        if (FailWrites)
            throw new IOException("Progress storage is unavailable.");
        if (_pendingHighScore?.RunId != runId)
            throw new ProgressConflictException();
        _pendingHighScore = null;
    }
}

sealed class MemoryHighScoreRepository : IHighScoreRepository
{
    private readonly List<HighScoreEntry> _scores = new();
    public bool FailWrites { get; set; }
    public int WriteAttempts { get; private set; }

    public IReadOnlyList<HighScoreEntry> LoadHighScores() =>
        _scores.OrderByDescending(score => score.Score)
            .ThenByDescending(score => score.LevelNumber)
            .Take(10)
            .ToArray();

    public void RecordHighScore(HighScoreEntry entry)
    {
        WriteAttempts++;
        if (FailWrites)
            throw new IOException("High-score storage is unavailable.");
        if (entry.RunId.Length == 0 || _scores.All(score => score.RunId != entry.RunId))
            _scores.Add(entry);
    }
}

sealed class UnopposedProductionLevels : ILevelRepository
{
    private readonly LevelRepository _levels = new();
    public LevelDefinition Load() => Load(1);
    public LevelDefinition Load(int levelNumber) =>
        _levels.Load(levelNumber) with { Enemies = Array.Empty<EnemyDefinition>() };
}
