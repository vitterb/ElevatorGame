using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ElevatorAction.Api;
using ElevatorAction.Business;
using static ElevatorAction.Business.GameRules;

namespace ElevatorAction.Presentation;

public sealed class ElevatorGame : Game
{
    private const int GetawayCarX = 780;
    private static readonly Rectangle TitleButtonBounds = new(799, 498, 148, 29);
    private static readonly Rectangle[] WallSources =
    {
        new(20, 22, 166, 175), new(211, 22, 164, 175), new(401, 22, 163, 175)
    };
    private static readonly Rectangle[] WindowSources =
    {
        new(22, 391, 160, 164), new(244, 405, 95, 147), new(435, 391, 95, 164),
        new(581, 391, 169, 164), new(775, 391, 169, 164)
    };
    private static readonly int[] WindowPositions = { 105, 300, 680, 865 };
    private static readonly int[] FurniturePositions = { 150, 365, 625, 810 };
    private readonly GraphicsDeviceManager _graphics;
    private readonly AccountApi _accounts;
    private GameApi _api = null!;
    private float? _roofEntryX;
    private readonly TitleMenu _titleMenu = new();
    private readonly LoginForm _login = new();
    private SpriteBatch _spriteBatch = null!;
    private Texture2D _pixel = null!;
    private Texture2D _glow = null!;
    private Texture2D _heroSheet = null!;
    private Texture2D _guardSheet = null!;
    private Texture2D _getawayCarSheet = null!;
    private Texture2D _architectureSheet = null!;
    private Texture2D _objectsSheet = null!;
    private Texture2D _skyline = null!;
    private Texture2D _titleScreen = null!;
    private Texture2D _creditsScreen = null!;
    private Texture2D _levelCompleteScreen = null!;
    private Texture2D _levelCompleteFont = null!;
    private Texture2D _shiftOverScreen = null!;
    private Texture2D _timesUpScreen = null!;
    private SoundEffect _titleMusic = null!;
    private SoundEffectInstance _titleMusicPlayer = null!;
    private SoundEffect _levelMusic = null!;
    private SoundEffectInstance _levelMusicPlayer = null!;
    private SoundEffect _lastLifeMusic = null!;
    private SoundEffectInstance _lastLifeMusicPlayer = null!;
    private SoundEffect _getawayVictory = null!;
    private SoundEffectInstance _getawayVictoryPlayer = null!;
    private MusicMode? _currentMusic;
    private SoundEffect _gunshotSound = null!;
    private SoundEffect _enemyHurtSound = null!;
    private SoundEffect _intelSound = null!;
    private SoundEffect _allIntelSound = null!;
    private readonly Texture2D[] _propSheets = new Texture2D[3];
    private KeyboardState _previousKeyboard;
    private MouseState _previousMouse;
    private GamePadState _previousController;
    private bool _controllerWasActive;
    private float _cameraOffset;
    private bool _showCredits = true;
    private bool _showTitle = true;
    private bool _showLogin = true;
    private bool _missionStarted;
    private TitleSelection? _pendingStart;
    private GameState State => _api.State;

    public ElevatorGame(AccountApi accounts)
    {
        _accounts = accounts;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = ScreenWidth,
            PreferredBackBufferHeight = ScreenHeight,
            SynchronizeWithVerticalRetrace = true
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "ELEVATOR: NIGHT SHIFT";
        Window.TextInput += (_, input) =>
        {
            if (_showLogin && !_showCredits)
                _login.Type(input.Character);
        };
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
        const int size = 128;
        var glowPixels = new Color[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = (x - (size - 1) / 2f) / (size / 2f);
            var dy = (y - (size - 1) / 2f) / (size / 2f);
            var strength = Math.Max(0f, 1f - MathF.Sqrt(dx * dx + dy * dy));
            strength *= strength;
            glowPixels[y * size + x] = new Color(strength, strength, strength, strength);
        }
        _glow = new Texture2D(GraphicsDevice, size, size);
        _glow.SetData(glowPixels);
        _heroSheet = LoadSpriteSheet("hero-sheet.png", 1024, 768);
        _guardSheet = LoadSpriteSheet("enemy-sheet.png", 1024, 768);
        _getawayCarSheet = LoadSpriteSheet("getaway-car-sheet.png", 2172, 724);
        _architectureSheet = LoadSpriteSheet("architecture-sheet.png", 960, 768);
        _objectsSheet = LoadSpriteSheet("objects-sheet.png", 960, 768);
        _skyline = LoadSpriteSheet("city-skyline.png", 2172, 724);
        _titleScreen = LoadSpriteSheet("title-screen.png", 1365, 768);
        _creditsScreen = LoadSpriteSheet("credits-screen.png", 1365, 768);
        _levelCompleteScreen = LoadSpriteSheet("level-complete.png", 1365, 768);
        _levelCompleteFont = LoadSpriteSheet("level-complete-font.png", 608, 40);
        _shiftOverScreen = LoadSpriteSheet("shift-over.png", 1365, 768);
        _timesUpScreen = LoadSpriteSheet("times-up.png", 1365, 768);
        for (var index = 0; index < _propSheets.Length; index++)
            _propSheets[index] = LoadSpriteSheet($"props-sheet-{index + 1}.png", 1152, 768);
        _titleMusic = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "Midnight-on-the-Avenue.wav"));
        _levelMusic = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "Shadows-on-Every-Floor.wav"));
        _lastLifeMusic = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "One-Last-Chance.wav"));
        _getawayVictory = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "Getaway-Victory.wav"));
        _gunshotSound = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "Noir-Pistol-Shot.wav"));
        _enemyHurtSound = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "Mafioso-Hurt-Grunt.wav"));
        _intelSound = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "Intel-Retrieved-Ding.wav"));
        _allIntelSound = SoundEffect.FromFile(Path.Combine(AppContext.BaseDirectory, "Content", "Audio",
            "All-Intel-Retrieved.wav"));
        _titleMusicPlayer = _titleMusic.CreateInstance();
        _titleMusicPlayer.IsLooped = true;
        _titleMusicPlayer.Volume = BackgroundMusic.TitleVolume(_showCredits);
        _levelMusicPlayer = _levelMusic.CreateInstance();
        _levelMusicPlayer.IsLooped = true;
        _levelMusicPlayer.Volume = 0.5f;
        _lastLifeMusicPlayer = _lastLifeMusic.CreateInstance();
        _lastLifeMusicPlayer.IsLooped = true;
        _lastLifeMusicPlayer.Volume = 0.5f;
        _getawayVictoryPlayer = _getawayVictory.CreateInstance();
        _getawayVictoryPlayer.Volume = 0.5f;
        UpdateMusic();
    }

    protected override void UnloadContent()
    {
        _spriteBatch?.Dispose();
        _pixel?.Dispose();
        _glow?.Dispose();
        _heroSheet?.Dispose();
        _guardSheet?.Dispose();
        _getawayCarSheet?.Dispose();
        _architectureSheet?.Dispose();
        _objectsSheet?.Dispose();
        _skyline?.Dispose();
        _titleScreen?.Dispose();
        _creditsScreen?.Dispose();
        _levelCompleteScreen?.Dispose();
        _levelCompleteFont?.Dispose();
        _shiftOverScreen?.Dispose();
        _timesUpScreen?.Dispose();
        foreach (var sheet in _propSheets)
            sheet?.Dispose();
        _titleMusicPlayer?.Dispose();
        _titleMusic?.Dispose();
        _levelMusicPlayer?.Dispose();
        _levelMusic?.Dispose();
        _lastLifeMusicPlayer?.Dispose();
        _lastLifeMusic?.Dispose();
        _getawayVictoryPlayer?.Dispose();
        _getawayVictory?.Dispose();
        _gunshotSound?.Dispose();
        _enemyHurtSound?.Dispose();
        _intelSound?.Dispose();
        _allIntelSound?.Dispose();
        base.UnloadContent();
    }

    private Texture2D LoadSpriteSheet(string name, int width, int height)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", name);
        using var stream = File.OpenRead(path);
        var texture = Texture2D.FromStream(GraphicsDevice, stream);
        if (texture.Width != width || texture.Height != height)
        {
            texture.Dispose();
            throw new InvalidDataException($"Sprite sheet '{name}' must be {width} by {height} pixels.");
        }
        return texture;
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        var mouse = Mouse.GetState();
        var previousMouse = _previousMouse;
        _previousMouse = mouse;
        var controller = IsActive ? GamePad.GetState(PlayerIndex.One, GamePadDeadZone.None) : default;
        var previousController = _controllerWasActive ? _previousController : controller;
        _controllerWasActive = IsActive;
        _previousController = controller;
        var controllerMenu = ControllerControls.ReadMenu(controller, previousController);
        if (_showCredits)
        {
            if (Pressed(keyboard, Keys.Enter) || controllerMenu.Confirm)
                _showCredits = false;
            else if (Pressed(keyboard, Keys.Escape) || controllerMenu.Back)
            {
                if (_showLogin)
                    Exit();
                else
                    _showCredits = false;
            }
            UpdateMusic();
            _previousKeyboard = keyboard;
            base.Update(gameTime);
            return;
        }
        if (_showTitle)
        {
            if (_showLogin)
                UpdateLogin(keyboard);
            else
                UpdateTitle(keyboard, controllerMenu);
            UpdateMusic();
            _previousKeyboard = keyboard;
            base.Update(gameTime);
            return;
        }

        var completionClick = State.Won
            ? LevelCompleteScreen.Click(mouse, previousMouse)
            : LevelCompleteAction.None;
        var gameOverClick = State.Lost
            ? GameOverScreen.Click(mouse, previousMouse)
            : GameOverAction.None;
        var titleButtonPressed = State.Won
            ? completionClick == LevelCompleteAction.TitleMenu
            : mouse.LeftButton == ButtonState.Pressed &&
              previousMouse.LeftButton == ButtonState.Released && TitleButtonBounds.Contains(mouse.Position);

        if (keyboard.IsKeyDown(Keys.Escape))
            Exit();
        else if (State.ProgressError is not null)
        {
            if (State.ProgressConflict && (Pressed(keyboard, Keys.M) || controllerMenu.Pause))
            {
                StartSelectedMission(new TitleSelection(TitleAction.LogOut));
                _showTitle = true;
            }
            else if (!State.ProgressConflict && (Pressed(keyboard, Keys.Enter) || controllerMenu.Confirm))
                _api.RetryProgressSave();
            UpdateMusic();
            _previousKeyboard = keyboard;
            base.Update(gameTime);
            return;
        }
        else if (State.Lost)
        {
            if (Pressed(keyboard, Keys.M) || controllerMenu.Pause || gameOverClick == GameOverAction.TitleMenu)
            {
                _missionStarted = false;
                _titleMenu.Show(false, _api.SavedCheckpoint is not null);
                _api.RefreshHighScores();
                _titleMenu.ShowHighScores();
                _showTitle = true;
            }
            else if (Pressed(keyboard, Keys.Enter) || controllerMenu.Confirm ||
                     gameOverClick == GameOverAction.TryAgain)
            {
                _api.Reset();
                _missionStarted = true;
            }
            UpdateMusic();
            _previousKeyboard = keyboard;
            base.Update(gameTime);
            return;
        }
        else if (Pressed(keyboard, Keys.M) || controllerMenu.Pause || titleButtonPressed)
        {
            _titleMenu.Show(_missionStarted, _api.SavedCheckpoint is not null);
            _showTitle = true;
            if (_getawayVictoryPlayer.State == SoundState.Playing)
                _getawayVictoryPlayer.Pause();
            UpdateMusic();
            _previousKeyboard = keyboard;
            base.Update(gameTime);
            return;
        }

        if (State.Won && LevelCompleteScreen.CanContinue(_getawayVictoryPlayer.State) &&
            (Pressed(keyboard, Keys.Enter) || controllerMenu.Confirm ||
             completionClick == LevelCompleteAction.NextLevel))
        {
            _getawayVictoryPlayer.Stop();
            _api.NextLevel();
            previousController = controller;
        }
        _api.Update(GameplayControls.Read(keyboard, _previousKeyboard, controller, previousController),
            (float)gameTime.ElapsedGameTime.TotalSeconds);
        UpdateMusic();
        if (State.GetawayStartedThisUpdate)
            _getawayVictoryPlayer.Play();
        for (var shot = 0; shot < State.ShotsFiredThisUpdate; shot++)
        {
            if (!_gunshotSound.Play(0.5f, 0f, 0f))
                Console.Error.WriteLine("Unable to play gunshot: the sound effect limit was reached.");
        }
        for (var hit = 0; hit < State.EnemiesDefeatedThisUpdate; hit++)
        {
            if (!_enemyHurtSound.Play(0.5f, 0f, 0f))
                Console.Error.WriteLine("Unable to play enemy grunt: the sound effect limit was reached.");
        }
        var normalIntelPickups = State.IntelCollectedThisUpdate - (State.AllIntelCollectedThisUpdate ? 1 : 0);
        for (var intel = 0; intel < normalIntelPickups; intel++)
        {
            if (!_intelSound.Play(0.5f, 0f, 0f))
                Console.Error.WriteLine("Unable to play intel sound: the sound effect limit was reached.");
        }
        if (State.AllIntelCollectedThisUpdate && !_allIntelSound.Play(0.5f, 0f, 0f))
            Console.Error.WriteLine("Unable to play all-intel sound: the sound effect limit was reached.");

        _previousKeyboard = keyboard;
        base.Update(gameTime);
    }

    private void UpdateMusic()
    {
        _titleMusicPlayer.Volume = BackgroundMusic.TitleVolume(_showCredits);
        var music = _showLogin ? MusicMode.Title :
            BackgroundMusic.Select(_showTitle, State.Lives, State.Won, State.Lost, State.IsGetawayActive);
        if (_currentMusic == music)
            return;

        _titleMusicPlayer.Stop();
        _levelMusicPlayer.Stop();
        _lastLifeMusicPlayer.Stop();
        if (music == MusicMode.Title)
            _titleMusicPlayer.Play();
        else if (music == MusicMode.Level)
            _levelMusicPlayer.Play();
        else if (music == MusicMode.LowLives)
            _lastLifeMusicPlayer.Play();
        _currentMusic = music;
    }

    private void UpdateLogin(KeyboardState keyboard)
    {
        if (Pressed(keyboard, Keys.Escape))
        {
            Exit();
            return;
        }
        if (Pressed(keyboard, Keys.F2))
            _login.ToggleMode();
        else if (Pressed(keyboard, Keys.Tab) || Pressed(keyboard, Keys.Down))
            _login.Move(1);
        else if (Pressed(keyboard, Keys.Up))
            _login.Move(-1);
        else if (Pressed(keyboard, Keys.Back))
            _login.Backspace();
        else if (Pressed(keyboard, Keys.Enter))
        {
            if (_login.Registering && _login.Password != _login.Confirmation)
            {
                _login.ClearPasswords();
                _login.ShowError("PASSWORDS DO NOT MATCH");
                return;
            }
            try
            {
                _api = _login.Registering
                    ? _accounts.Register(_login.Username, _login.Password)
                    : _accounts.SignIn(_login.Username, _login.Password);
                _roofEntryX = _api.State.IsIntroActive ? _api.State.PlayerX : null;
                _missionStarted = false;
                _titleMenu.Show(false, _api.SavedCheckpoint is not null);
                _showLogin = false;
            }
            catch (ArgumentException exception)
            {
                _login.ShowError(exception.Message);
            }
            catch (InvalidOperationException exception)
            {
                _login.ShowError(exception.Message);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Console.Error.WriteLine($"Unable to open account or progress: {exception.Message}");
                _login.ShowError("ACCOUNT OR PROGRESS FILE ERROR");
            }
            finally
            {
                _login.ClearPasswords();
            }
        }
    }

    private void UpdateTitle(KeyboardState keyboard, ControllerMenuInput controller)
    {
        if (_pendingStart is TitleSelection pending)
        {
            if (Pressed(keyboard, Keys.Escape) || Pressed(keyboard, Keys.N) || controller.Back)
                _pendingStart = null;
            else if (Pressed(keyboard, Keys.Enter) || Pressed(keyboard, Keys.Y) || controller.Confirm)
            {
                _pendingStart = null;
                StartSelectedMission(pending);
            }
            return;
        }
        if (State.ProgressError is not null)
        {
            if (State.ProgressConflict && (Pressed(keyboard, Keys.M) || controller.Pause))
                StartSelectedMission(new TitleSelection(TitleAction.LogOut));
            else if (!State.ProgressConflict && (Pressed(keyboard, Keys.Enter) || controller.Confirm))
                _api.RetryProgressSave();
            return;
        }
        if (Pressed(keyboard, Keys.Escape) || controller.Back)
        {
            if (!_titleMenu.Back())
                Exit();
            return;
        }
        var selectable = _api.SelectableLevels;
        if (_titleMenu.IsLevelSelect && (Pressed(keyboard, Keys.PageUp) || controller.Page < 0))
            _titleMenu.Move(-10, selectable);
        else if (_titleMenu.IsLevelSelect && (Pressed(keyboard, Keys.PageDown) || controller.Page > 0))
            _titleMenu.Move(10, selectable);
        else if (Pressed(keyboard, Keys.Up) || Pressed(keyboard, Keys.W) || controller.Vertical < 0 ||
            (_titleMenu.IsLevelSelect &&
             (Pressed(keyboard, Keys.Left) || Pressed(keyboard, Keys.A) || controller.Horizontal < 0)))
            _titleMenu.Move(-1, selectable);
        else if (Pressed(keyboard, Keys.Down) || Pressed(keyboard, Keys.S) || controller.Vertical > 0 ||
                 (_titleMenu.IsLevelSelect &&
                  (Pressed(keyboard, Keys.Right) || Pressed(keyboard, Keys.D) || controller.Horizontal > 0)))
            _titleMenu.Move(1, selectable);
        if (!Pressed(keyboard, Keys.Enter) && !controller.Confirm)
            return;
        var selection = _titleMenu.Confirm(selectable, _api.HasCheatLevelAccess);
        if ((selection.Action == TitleAction.NewGame || selection.Action == TitleAction.PlaySelectedLevel) &&
            _api.SavedCheckpoint is not null)
        {
            _pendingStart = selection;
            return;
        }
        StartSelectedMission(selection);
    }

    private void StartSelectedMission(TitleSelection selection)
    {
        switch (selection.Action)
        {
            case TitleAction.NewGame:
                _getawayVictoryPlayer.Stop();
                _api.Reset();
                _missionStarted = true;
                _showTitle = false;
                break;
            case TitleAction.Continue:
                _getawayVictoryPlayer.Stop();
                _api.ContinueSavedRun();
                _missionStarted = true;
                _showTitle = false;
                break;
            case TitleAction.PlaySelectedLevel:
                _getawayVictoryPlayer.Stop();
                _api.StartSelectedLevel(selection.LevelNumber);
                _missionStarted = true;
                _showTitle = false;
                break;
            case TitleAction.Resume:
                _showTitle = false;
                if (_getawayVictoryPlayer.State == SoundState.Paused)
                    _getawayVictoryPlayer.Resume();
                break;
            case TitleAction.HighScores:
                _api.RefreshHighScores();
                _titleMenu.ShowHighScores();
                break;
            case TitleAction.Credits:
                _showCredits = true;
                break;
            case TitleAction.LogOut:
                _getawayVictoryPlayer.Stop();
                _login.Reset();
                _api = null!;
                _roofEntryX = null;
                _missionStarted = false;
                _pendingStart = null;
                _showLogin = true;
                break;
            case TitleAction.Exit:
                Exit();
                break;
        }
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(8, 14, 29));
        if (_showCredits)
        {
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
            DrawCredits();
            _spriteBatch.End();
            base.Draw(gameTime);
            return;
        }
        if (_showTitle)
        {
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
            DrawTitle();
            _spriteBatch.End();
            base.Draw(gameTime);
            return;
        }
        if (State.Won && State.ProgressError is null)
        {
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
            DrawLevelComplete();
            _spriteBatch.End();
            base.Draw(gameTime);
            return;
        }
        if (State.Lost)
        {
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
            var screen = State.GameOverReason == GameOverReason.OutOfTime ? _timesUpScreen : _shiftOverScreen;
            _spriteBatch.Draw(screen, new Rectangle(0, 0, ScreenWidth, ScreenHeight), Color.White);
            if (State.ProgressError is not null)
                DrawOverlay(State.ProgressConflict ? "SAVE CONFLICT" : "SAVE FAILED",
                    State.ProgressConflict ? "M / START DISCARD AND SIGN IN  -  ESC QUIT" :
                        "ENTER / A RETRY  -  ESC TO QUIT");
            _spriteBatch.End();
            base.Draw(gameTime);
            return;
        }
        _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
        DrawSkyline();
        _spriteBatch.End();
        var introFrame = ParachuteIntro.Frame(State.IntroElapsed, State.PlayerX, State.FloorCount);
        var cameraOffset = State.IsIntroActive ? introFrame.CameraOffset :
            WorldCamera.Offset(PlayerY - State.JumpHeight);
        _cameraOffset = cameraOffset;
        var worldTransform = Matrix.CreateTranslation(0f, cameraOffset, 0f);
        _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: worldTransform);
        DrawBuilding();
        DrawRoofEntry();
        DrawElevator();
        DrawEscalators();
        DrawWalls();
        DrawSpawnPoints();
        DrawDoors();
        DrawLights();
        DrawRespawnPoints();
        DrawGetawayCar();
        DrawWorldPrompts();
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: worldTransform);
        DrawEnemies();
        DrawPlayer(introFrame);
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: worldTransform);
        DrawLightEffects();
        DrawFallingChandeliers();
        DrawShots();
        if (State.IsIntroActive && introFrame.ParachuteVisible)
            DrawParachute((int)introFrame.X, (int)introFrame.Y);
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
        DrawHud();

        if (State.ProgressError is not null)
        {
            if (State.ProgressConflict)
                DrawOverlay("SAVE CONFLICT", "M / START DISCARD AND SIGN IN  -  ESC QUIT");
            else
                DrawOverlay("SAVE FAILED", "ENTER / A RETRY  -  ESC TO QUIT");
        }
        if (State.ProgressError is null)
            DrawTitleButton();

        _spriteBatch.End();
        base.Draw(gameTime);
    }

    private void DrawCredits()
    {
        _spriteBatch.Draw(_creditsScreen, new Rectangle(0, 0, ScreenWidth, ScreenHeight), Color.White);
        var heading = new Color(235, 182, 101);
        var name = new Color(255, 227, 181);
        CreditsText("CONCEPT / GAME DESIGN / QA", 190, heading);
        CreditsText("BERT VAN ITTERBEECK", 217, name);
        CreditsText("CODING", 273, heading);
        CreditsText("COPILOT", 300, name);
        CreditsText("ART / MUSIC", 356, heading);
        CreditsText("CHATGPT 6.2 SOL MEDIUM", 383, name);
        CreditsText("ENTER / A TO CONTINUE", 453, new Color(112, 225, 222));
    }

    private void CreditsText(string value, int y, Color color) =>
        Text(value, 223 - (value.Length * 6 - 1), y, 2, color);

    private void DrawTitle()
    {
        _spriteBatch.Draw(_titleScreen, new Rectangle(0, 0, ScreenWidth, ScreenHeight), Color.White);
        if (_showLogin)
        {
            DrawLogin();
            return;
        }
        Fill(690, 500, 250, 27, new Color(5, 12, 24, 215));
        Text($"PLAYER {_login.Username}", 700, 510, 1, new Color(174, 193, 195));
        if (State.ProgressError is not null)
            Text(State.ProgressConflict ? "SCORE SAVE CONFLICT - M SIGN IN" : "SCORE SAVE FAILED - ENTER RETRY",
                25, 238, 1, new Color(240, 121, 105));
        Fill(25, 265, 325, 210, new Color(5, 12, 24, 215));
        if (_pendingStart is not null)
        {
            Text("REPLACE SAVED RUN?", 45, 283, 2, new Color(238, 198, 129));
            Text("CURRENT LEVEL AND LIVES RESET", 45, 330, 1, Color.White);
            Text("COMPLETED LEVELS STAY SAVED", 45, 350, 1, Color.White);
            Text("ENTER / A YES  ESC / B NO", 45, 420, 1, new Color(174, 193, 195));
            return;
        }
        if (_titleMenu.IsLevelSelect)
        {
            Text(_api.HasCheatLevelAccess ? "ALL LEVELS" : "COMPLETED LEVELS",
                45, 283, 2, new Color(238, 198, 129));
            if (_api.SelectableLevels.Count == 0)
                Text("NO COMPLETED LEVELS", 45, 326, 1, Color.White);
            else
            {
                var level = _api.SelectableLevels[_titleMenu.SelectedLevelIndex];
                Text($"LEVEL {level}", 45, 324, 3, new Color(255, 213, 135));
                Text("UP DOWN / DPAD TO SELECT", 45, 374, 1, new Color(217, 210, 192));
                Text("PGUP PGDN / LB RB CHANGE 10", 45, 394, 1, new Color(217, 210, 192));
                Text("ENTER / A TO PLAY", 45, 414, 1, new Color(217, 210, 192));
            }
            Text("ESC / B TO BACK", 45, 446, 1, new Color(174, 193, 195));
            return;
        }
        if (_titleMenu.IsShowingHighScores)
        {
            DrawHighScores();
            return;
        }

        for (var index = 0; index < _titleMenu.Options.Count; index++)
        {
            var selected = index == _titleMenu.SelectedOption;
            var color = selected ? new Color(255, 202, 112) : new Color(225, 224, 206);
            var label = _titleMenu.Options[index] switch
            {
                TitleAction.Resume => "RESUME",
                TitleAction.Continue => "CONTINUE",
                TitleAction.NewGame => "START GAME",
                TitleAction.LevelSelect => "LEVEL SELECT",
                TitleAction.HighScores => "HIGH SCORES",
                TitleAction.Credits => "CREDITS",
                TitleAction.LogOut => "LOG OUT",
                TitleAction.Exit => "EXIT GAME",
                _ => throw new InvalidOperationException("Invalid title menu option.")
            };
            if (selected)
                Text(">", 45, 283 + index * 25, 2, color);
            Text(label, 65, 283 + index * 25, 2, color);
        }
        Text("UP DOWN / DPAD   ENTER / A", 45, 456, 1, new Color(174, 193, 195));
    }

    private void DrawHighScores()
    {
        Fill(145, 85, 670, 400, new Color(5, 12, 24, 235));
        Text("HIGH SCORES", 355, 108, 3, new Color(238, 198, 129));
        Text("RANK", 190, 145, 1, new Color(112, 225, 222));
        Text("PLAYER", 226, 145, 1, new Color(112, 225, 222));
        Text("SCORE", 520, 145, 1, new Color(112, 225, 222));
        Text("LEVEL", 740, 145, 1, new Color(112, 225, 222));
        if (State.HighScoreError is not null)
            Text("HIGH SCORES UNAVAILABLE", 300, 225, 2, new Color(240, 121, 105));
        else if (State.HighScores.Count == 0)
            Text("NO SCORES YET", 390, 225, 2, Color.White);
        else
        {
            for (var index = 0; index < State.HighScores.Count; index++)
            {
                var entry = State.HighScores[index];
                var y = 172 + index * 27;
                if (string.Equals(entry.PlayerName, _login.Username, StringComparison.OrdinalIgnoreCase))
                {
                    Fill(177, y - 5, 610, 21, new Color(24, 91, 99, 240));
                    Text(">", 179, y, 1, new Color(112, 225, 222));
                }
                Text($"{index + 1,2}.", 190, y, 1, Color.White);
                Text(entry.PlayerName, 226, y, 1, Color.White);
                Text(entry.Score.ToString(), 520, y, 1, new Color(255, 213, 135));
                Text(entry.LevelNumber.ToString(), 740, y, 1, new Color(255, 213, 135));
            }
        }
        Text("ESC / B TO BACK", 390, 457, 1, new Color(174, 193, 195));
    }

    private void DrawLogin()
    {
        Fill(25, 250, 560, 270, new Color(5, 12, 24, 235));
        Text(_login.Registering ? "CREATE ACCOUNT" : "SIGN IN", 42, 265, 2, new Color(238, 198, 129));
        DrawLoginField(0, "USERNAME", _login.Username);
        DrawLoginField(1, "PASSWORD", new string('*', _login.Password.Length));
        if (_login.Registering)
            DrawLoginField(2, "CONFIRM", new string('*', _login.Confirmation.Length));
        Text("USERNAME 3 TO 16 LETTERS OR DIGITS", 42, 406, 1, new Color(174, 193, 195));
        Text("PASSWORD 8 TO 64 PRINTABLE CHARACTERS", 42, 420, 1, new Color(174, 193, 195));
        Text(_login.Message, 42, 447, 1, new Color(240, 121, 105));
        Text(_login.Registering ? "TAB FIELD  F2 SIGN IN  ENTER CONFIRM  ESC EXIT" :
            "TAB FIELD  F2 CREATE  ENTER SIGN IN  ESC EXIT", 42, 494, 1, new Color(174, 193, 195));
    }

    private void DrawLoginField(int index, string label, string value)
    {
        var y = 296 + index * 32;
        Text(label, 42, y + 8, 1, new Color(225, 224, 206));
        Fill(142, y, 416, 24, _login.SelectedField == index
            ? new Color(238, 198, 129) : new Color(92, 102, 110));
        Fill(143, y + 1, 414, 22, new Color(9, 16, 30));
        Text(value, 150, y + 8, 1, Color.White);
    }

    private void DrawSkyline()
    {
        var sourceWidth = _skyline.Height * ScreenWidth / ScreenHeight;
        var offset = (int)(((long)State.LevelNumber - 1) * 173 % (_skyline.Width - sourceWidth + 1));
        _spriteBatch.Draw(_skyline, new Rectangle(0, 0, ScreenWidth, ScreenHeight),
            new Rectangle(offset, 0, sourceWidth, _skyline.Height), Color.White);
    }

    private void DrawBuilding()
    {
        var roofY = (int)GameRules.RoofY(State.FloorCount);
        Fill(22, roofY, 916, 491 - roofY, new Color(5, 11, 22));
        Fill(28, roofY, 904, 489 - roofY, new Color(31, 37, 46));
        DrawSprite(_architectureSheet, new Rectangle(770, 246, 180, 77),
            new Rectangle(410, roofY - 24, 140, 38));
        for (var floor = 0; floor < State.FloorCount; floor++)
        {
            var y = (int)FloorY(floor);
            if (!IsVisible(y))
                continue;
            if (floor == 0)
            {
                DrawParkingLevel(y);
                continue;
            }
            for (var tile = 0; tile < 8; tile++)
            {
                DrawSprite(_architectureSheet, WallSources[Variation(floor, tile, WallSources.Length)],
                    new Rectangle(36 + tile * 111, y - 78, 111, 88));
            }
            for (var window = 0; window < WindowPositions.Length; window++)
            {
                var source = WindowSources[Variation(floor, window + 8, WindowSources.Length)];
                var width = source.Width * 66 / source.Height;
                DrawSprite(_architectureSheet, source,
                    new Rectangle(WindowPositions[window] - width / 2, y - 72, width, 66));
            }
            DrawFurniture(floor, y);
            for (var tile = 0; tile < 8; tile++)
                DrawSprite(_architectureSheet, new Rectangle(16, 274, 168, 43),
                    new Rectangle(36 + tile * 111, y - 2, 111, 14));
        }

    }

    private void DrawParkingLevel(int y)
    {
        Fill(36, y - 78, 888, 88, new Color(41, 48, 49));
        Fill(36, y - 73, 888, 42, new Color(52, 59, 58));
        Fill(36, y - 30, 888, 26, new Color(35, 44, 44));
        Fill(36, y - 29, 888, 3, new Color(149, 124, 69));
        Fill(36, y - 78, 888, 5, new Color(24, 31, 33));
        for (var x = 70; x <= 890; x += 205)
        {
            Fill(x - 7, y - 74, 14, 74, new Color(69, 75, 72));
            Fill(x - 7, y - 18, 14, 18, new Color(183, 151, 65));
            for (var stripe = 0; stripe < 3; stripe++)
                Fill(x - 7, y - 17 + stripe * 6, 14, 3, new Color(39, 43, 39));
        }
        Fill(90, y - 65, 110, 21, new Color(17, 26, 29));
        Text("PARKING", 103, y - 60, 2, new Color(224, 192, 119));
        Fill(813, y - 68, 87, 18, new Color(19, 30, 29));
        Text("EXIT >", 823, y - 63, 1, new Color(147, 226, 169));
        Fill(36, y - 3, 888, 7, new Color(115, 111, 91));
        Fill(0, y + 4, ScreenWidth, ScreenHeight, new Color(25, 31, 34));
        Fill(0, y + 4, ScreenWidth, 5, new Color(74, 77, 70));
        for (var x = 90; x < ScreenWidth; x += 180)
        {
            Line(x, y + 18, x - 60, y + 130, new Color(133, 129, 99));
            Line(x + 1, y + 18, x - 59, y + 130, new Color(133, 129, 99));
        }
        Fill(0, y + 135, ScreenWidth, 3, new Color(75, 78, 72));
    }

    private void DrawFurniture(int floor, int y)
    {
        for (var slot = 0; slot < FurniturePositions.Length; slot++)
        {
            var x = FurniturePositions[slot];
            if (State.Elevators.Any(car => floor >= car.BottomFloor && floor <= car.TopFloor &&
                                           Math.Abs(car.X - x) < 70f) ||
                State.Doors.Any(door => door.Floor == floor && Math.Abs(door.X - x) < 55f) ||
                State.SpawnPoints.Any(point => point.Floor == floor && Math.Abs(point.X - x) < 45f) ||
                State.Walls.Any(wall => wall.Floor == floor && Math.Abs(wall.X - x) < 45f) ||
                State.Escalators.Any(stair => (stair.LowerFloor == floor || stair.LowerFloor + 1 == floor) &&
                    x >= Math.Min(stair.LowerX, stair.UpperX) - 25f &&
                    x <= Math.Max(stair.LowerX, stair.UpperX) + 25f))
                continue;
            var sheet = _propSheets[Variation(floor, slot + 20, _propSheets.Length)];
            var kind = Variation(floor, slot + 30, 24);
            var row = kind / 6;
            var column = kind % 6;
            var sourceY = row switch { 0 => 0, 1 => 217, 2 => 390, _ => 585 };
            var sourceHeight = row switch { 0 => 211, 1 => 173, 2 => 192, _ => 183 };
            var source = new Rectangle(column * 192, sourceY, 192, sourceHeight);
            if (row == 1)
            {
                DrawSprite(sheet, new Rectangle(384, 0, 192, 211),
                    new Rectangle(x - 30, y - 40, 60, 40));
                DrawSprite(sheet, source, new Rectangle(x - 16, y - 63, 32, 25));
            }
            else
            {
                var wallHanging = row == 2 && column >= 3;
                var height = wallHanging ? 39 : 61;
                var bottom = wallHanging ? y - 18 : y;
                DrawSprite(sheet, source, new Rectangle(x - 32, bottom - height, 64, height));
            }
        }
    }

    private int Variation(int floor, int slot, int count)
    {
        var value = unchecked((uint)State.LevelNumber * 2654435761u + (uint)floor * 2246822519u +
                              (uint)slot * 3266489917u);
        value ^= value >> 16;
        value *= 2246822519u;
        value ^= value >> 13;
        return (int)(value % (uint)count);
    }

    private void DrawRoofEntry()
    {
        if (_roofEntryX is not float entryX)
            return;

        var x = (int)entryX;
        var y = (int)GameRules.RoofY(State.FloorCount);
        Fill(x - 25, y - 4, 50, 4, new Color(93, 113, 111));
        Fill(x - 20, y - 7, 40, 4, new Color(9, 20, 29));
        Fill(x - 20, y - 12, 4, 5, new Color(127, 150, 139));
        Fill(x + 16, y - 12, 4, 5, new Color(127, 150, 139));
    }

    private void DrawParachute(int x, int feetY)
    {
        var top = feetY - (int)ParachuteIntro.CanopyOffset;
        var edge = new Color(38, 67, 75);
        var canopy = new Color(96, 188, 177);
        var highlight = new Color(163, 225, 203);
        Glow(x, top + 20, 140, 70, new Color(68, 177, 174) * 0.25f);
        Fill(x - 27, top, 54, 4, edge);
        Fill(x - 39, top + 4, 78, 4, edge);
        Fill(x - 47, top + 8, 94, 7, edge);
        Fill(x - 51, top + 15, 102, 14, edge);
        Fill(x - 26, top + 3, 52, 4, highlight);
        Fill(x - 38, top + 7, 76, 5, canopy);
        Fill(x - 46, top + 12, 92, 14, canopy);
        Fill(x - 50, top + 25, 100, 3, highlight);
        Fill(x - 20, top + 7, 4, 20, highlight);
        Fill(x + 16, top + 7, 4, 20, highlight);
        Line(x - 45, top + 27, x - 9, feetY - 45, new Color(197, 212, 195));
        Line(x + 45, top + 27, x + 9, feetY - 45, new Color(197, 212, 195));
        Line(x - 18, top + 27, x - 5, feetY - 43, new Color(117, 153, 151));
        Line(x + 18, top + 27, x + 5, feetY - 43, new Color(117, 153, 151));
    }

    private void Line(int x1, int y1, int x2, int y2, Color color)
    {
        var difference = new Vector2(x2 - x1, y2 - y1);
        _spriteBatch.Draw(_pixel, new Vector2(x1, y1), null, color,
            MathF.Atan2(difference.Y, difference.X), Vector2.Zero,
            new Vector2(difference.Length(), 1f), SpriteEffects.None, 0f);
    }

    private void DrawElevator()
    {
        var roofHeight = (int)ElevatorRoofHeight;
        foreach (var car in State.Elevators)
        {
            var x = (int)car.X;
            var shaftTop = (int)GameRules.ElevatorShaftTopY(car.TopFloor + 1);
            var shaftBottom = (int)FloorY(car.BottomFloor) + 6;
            Fill(x - 40, shaftTop, 80, shaftBottom - shaftTop, new Color(10, 20, 32, 180));
            for (var floor = car.BottomFloor; floor <= car.TopFloor; floor++)
            {
                var floorY = (int)FloorY(floor);
                if (!IsVisible(floorY))
                    continue;
                DrawSprite(_architectureSheet, new Rectangle(425, 575, 110, 172),
                    new Rectangle(x - 40, floorY - 78, 80, 88));
                var button = new Rectangle(438, 612, 82, 140);
                DrawSprite(_objectsSheet, button, new Rectangle(x - 53, floorY - 36, 10, 19));
                DrawSprite(_objectsSheet, button, new Rectangle(x + 43, floorY - 36, 10, 19));
            }
            var y = (int)FloorY(car.FloorPosition);
            if (!IsVisible(y))
                continue;
            var elevatorSource = Math.Abs(car.FloorPosition - MathF.Round(car.FloorPosition)) < 0.02f
                ? new Rectangle(402, 218, 159, 200) : new Rectangle(32, 218, 159, 200);
            DrawSprite(_objectsSheet, elevatorSource,
                new Rectangle(x - 34, y - roofHeight, 68, roofHeight));
            Fill(x - 34, y, 68, 3, new Color(181, 150, 89));
        }
    }

    private void DrawEscalators()
    {
        foreach (var escalator in State.Escalators)
        {
            if (!IsVisible(FloorY(escalator.LowerFloor)))
                continue;
            var source = escalator.UpperX > escalator.LowerX
                ? new Rectangle(15, 574, 169, 176) : new Rectangle(207, 574, 169, 176);
            var left = (int)Math.Min(escalator.LowerX, escalator.UpperX) - 7;
            var width = (int)Math.Abs(escalator.UpperX - escalator.LowerX) + 14;
            DrawSprite(_architectureSheet, source,
                new Rectangle(left, (int)FloorY(escalator.LowerFloor + 1) - 18, width, (int)FloorSpacing + 20));

            if (!State.IsOnEscalator && State.JumpHeight == 0f)
            {
                if (Math.Abs(State.FloorPosition - escalator.LowerFloor) < 0.001f &&
                    Math.Abs(State.PlayerX - escalator.LowerX) <= EscalatorEntranceRadius)
                    Text("W UP", (int)escalator.LowerX - 12, (int)FloorY(escalator.LowerFloor) - 62, 1, Color.White);
                else if (Math.Abs(State.FloorPosition - (escalator.LowerFloor + 1)) < 0.001f &&
                         Math.Abs(State.PlayerX - escalator.UpperX) <= EscalatorEntranceRadius)
                    Text("S DOWN", (int)escalator.UpperX - 18, (int)FloorY(escalator.LowerFloor + 1) - 62, 1, Color.White);
            }
        }
    }

    private void DrawSpawnPoints()
    {
        foreach (var point in State.SpawnPoints)
        {
            if (!IsVisible(FloorY(point.Floor)))
                continue;
            var x = (int)point.X;
            var y = (int)FloorY(point.Floor);
            var doorSource = point.Closed
                ? new Rectangle(46, 10, 138, 195) : new Rectangle(232, 10, 135, 195);
            DrawSprite(_objectsSheet, doorSource, new Rectangle(x - 13, y - 49, 26, 49));
            if (point.Closed)
            {
                for (var offset = 0; offset < 36; offset += 7)
                    Fill(x - 9, y - 39 + offset, 18, 3, new Color(139, 112, 62));
            }

            else if (point.CanSeal)
            {
                Glow(x, y - 48, 28, 20, new Color(239, 96, 71) * 0.6f);
            }
            else
                Glow(x, y - 48, 28, 20, new Color(162, 139, 218) * 0.6f);
            Fill(x - 5, y - 48, 10, 3,
                point.Closed ? new Color(111, 201, 164) :
                point.CanSeal ? new Color(238, 105, 78) : new Color(177, 154, 235));

            if (!point.Closed && State.JumpHeight < 25f &&
                Math.Abs(State.FloorPosition - point.Floor) < 0.2f &&
                Math.Abs(State.PlayerX - point.X) <= SpawnInteractionRadius)
            {
                var prompt = point.CanSeal
                    ? _previousController.IsConnected ? "Y / E SEAL" : "E SEAL"
                    : "CANNOT SEAL";
                Text(prompt, x - prompt.Length * 3, y - 62, 1,
                    point.CanSeal ? new Color(245, 206, 132) : new Color(190, 172, 235));
            }
        }
    }

    private void DrawWalls()
    {
        foreach (var wall in State.Walls)
        {
            var x = (int)wall.X;
            var y = (int)FloorY(wall.Floor);
            if (!IsVisible(y))
                continue;
            var width = (int)GameRules.WallHalfWidth;
            var height = (int)GameRules.CeilingHeight;
            Fill(x - width, y - height, width * 2, height, new Color(22, 30, 37));
            Fill(x - width + 2, y - height + 2, width * 2 - 4, height - 4, new Color(83, 87, 79));
            Fill(x - width + 5, y - height + 4, width * 2 - 10, height - 8, new Color(46, 55, 59));
            Fill(x - width + 2, y - height + 12, width * 2 - 4, 2, new Color(189, 155, 87));
            Fill(x - width + 2, y - 14, width * 2 - 4, 2, new Color(189, 155, 87));
        }
    }

    private void DrawDoors()
    {
        foreach (var door in State.Doors)
        {
            var y = FloorY(door.Floor);
            if (!IsVisible(y))
                continue;
            var x = (int)door.X;
            if (!door.Collected)
                Glow(x, (int)y - 25, 85, 85, new Color(228, 107, 64) * 0.35f);
            var source = door.Collected
                ? new Rectangle(600, 10, 135, 195) : new Rectangle(414, 10, 138, 195);
            DrawSprite(_objectsSheet, source, new Rectangle(x - 21, (int)y - 58, 42, 58));
            if (!door.Collected)
            {
                Glow(x, (int)y - 27, 38, 38, new Color(255, 197, 82) * 0.7f);
                DrawSprite(_objectsSheet, new Rectangle(34, 627, 150, 120),
                    new Rectangle(x - 8, (int)y - 35, 16, 13));
                Text("INTEL", x - 15, (int)y - 73, 1, new Color(255, 232, 145));
            }
        }
    }

    private void DrawRespawnPoints()
    {
        foreach (var point in State.RespawnPoints)
        {
            var y = (int)FloorY(point.Floor);
            if (!IsVisible(y))
                continue;
            var x = (int)point.X;
            var active = ReferenceEquals(State.ActiveRespawnPoint, point);
            var color = active ? new Color(111, 226, 166) : new Color(255, 202, 112);
            Glow(x, y - 64, 46, 28, color * 0.6f);
            Fill(x - 10, y - 72, 20, 13, new Color(9, 20, 29));
            Fill(x - 10, y - 72, 20, 2, color);
            Text(_previousController.IsConnected ? "RB" : "F",
                x - (_previousController.IsConnected ? 6 : 2), y - 68, 1, color);
            Text(active ? "CHECKPOINT ACTIVE" : "CHECKPOINT", x - 46, y - 83, 1, color);
        }
    }

    private void DrawLights()
    {
        foreach (var light in State.Lights)
        {
            var y = (int)FloorY(light.Floor);
            if (!IsVisible(y))
                continue;
            var x = (int)light.X;
            if (light.Kind == LightKind.Chandelier)
            {
                if (!light.Broken)
                    DrawChandelier(x, y - (int)LightHeight, true);
            }
            else
            {
                var source = light.Broken
                    ? new Rectangle(60, 450, 104, 130) : new Rectangle(245, 450, 104, 130);
                DrawSprite(_objectsSheet, source, new Rectangle(x - 7, y - 78, 14, 20));
            }
        }
    }

    private void DrawLightEffects()
    {
        foreach (var light in State.Lights)
        {
            var y = (int)FloorY(light.Floor);
            if (!IsVisible(y))
                continue;
            var x = (int)light.X;
            if (!light.Broken)
            {
                if (light.Kind == LightKind.Chandelier)
                    Glow(x, y - (int)LightHeight + 6, 110, 75, new Color(255, 195, 110) * 0.4f);
                else
                    Glow(x, y - 60, 70, 50, new Color(239, 177, 103) * 0.3f);
            }
            if (light.Flash > 0f)
                Glow(x, y - 63, 130, 110, Color.White * (light.Flash / 0.35f));
        }
    }

    private void DrawEnemies()
    {
        foreach (var enemy in State.Enemies)
        {
            if (!IsVisible(FloorY(enemy.FloorPosition)))
                continue;
            var frame = CharacterAnimation.Guard(enemy, State.AnimationTime);
            if (frame is null)
                continue;

            var y = FloorY(enemy.FloorPosition);
            var x = (int)enemy.X;
            Fill(x - 14, (int)y - 3, 28, 3, new Color(8, 17, 27, 125));
            var tint = enemy.Blinded > 0f ? new Color(255, 221, 153) : Color.White;
            DrawCharacter(_guardSheet, x, (int)y, enemy.Facing, tint, frame.Value);
            if (!enemy.Defeated && enemy.Blinded > 0f)
                Text("BLIND", x - 15, (int)y - 67, 1, new Color(255, 220, 136));
        }
    }

    private void DrawFallingChandeliers()
    {
        foreach (var light in State.Lights)
        {
            if (light.Kind == LightKind.Chandelier && light.Falling)
                DrawChandelier((int)light.X, (int)(FloorY(light.Floor) - light.FallHeight), false);
        }
    }

    private void DrawChandelier(int x, int y, bool lit)
    {
        var source = lit ? new Rectangle(400, 450, 160, 130) : new Rectangle(590, 450, 160, 130);
        DrawSprite(_objectsSheet, source, new Rectangle(x - 15, y - 10, 30, 24));
    }

    private void DrawShots()
    {
        foreach (var shot in State.Shots)
        {
            var y = FloorY(shot.Floor) - shot.Height;
            var glow = shot.Owner == ShotOwner.Enemy ? new Color(255, 83, 75) : new Color(255, 181, 79);
            var core = shot.Owner == ShotOwner.Enemy ? new Color(255, 132, 112) : new Color(255, 210, 117);
            Glow((int)shot.X, (int)y, 36, 24, glow * 0.8f);
            Fill((int)shot.X - 8, (int)y - 2, 16, 4, core);
            Fill((int)shot.X - 3, (int)y - 1, 7, 2, new Color(255, 249, 216));
        }
    }

    private void DrawPlayer(ParachuteFrame introFrame)
    {
        if (State.IsIntroActive)
        {
            DrawCharacter(_heroSheet, (int)introFrame.X, (int)introFrame.Y, 1, Color.White,
                new CharacterFrame(0, 0, CharacterPose.Standing));
            return;
        }

        if (State.GetawayElapsed.HasValue ||
            (State.Invulnerability > 0f && (int)(State.Invulnerability * 12) % 2 == 0))
            return;

        var x = (int)State.PlayerX;
        var floorY = (int)PlayerY;
        var y = floorY - (int)State.JumpHeight;
        Fill(x - 15, floorY - 3, 30, 3, new Color(8, 17, 27, 140));
        DrawCharacter(_heroSheet, x, y, State.Facing, Color.White, CharacterAnimation.Player(State));
    }

    private void DrawCharacter(Texture2D texture, int x, int floorY, int facing, Color tint, CharacterFrame frame)
    {
        var (top, sourceHeight, width, height) = frame.Pose switch
        {
            CharacterPose.Standing => (8, 116, 64, CharacterAnimation.StandingHeight),
            CharacterPose.Crouching => (40, 84, 37, 24),
            CharacterPose.Jumping => (0, 90, 50, 35),
            CharacterPose.Defeated => (0, 116, 64, CharacterAnimation.StandingHeight),
            _ => throw new ArgumentOutOfRangeException(nameof(frame))
        };
        var source = new Rectangle(frame.Column * 128, frame.Row * 128 + top, 128, sourceHeight);
        var effects = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        _spriteBatch.Draw(texture, new Rectangle(x - width / 2, floorY - height, width, height),
            source, tint, 0f, Vector2.Zero, effects, 0f);
    }

    private void DrawHud()
    {
        Fill(0, 0, ScreenWidth, 45, new Color(9, 16, 30, 235));
        Text("ELEVATOR: NIGHT SHIFT", 22, 13, 2, new Color(112, 225, 222));
        Text($"LEVEL {State.LevelNumber}", 285, 17, 1, new Color(112, 225, 222));
        Text($"TIME {Math.Ceiling(State.LevelTimeRemaining):0}S", 375, 17, 1,
            State.LevelTimeRemaining <= 30f ? new Color(240, 121, 105) : new Color(255, 213, 135));
        Text($"INTEL {State.Intel}/{State.RequiredIntel}", 470, 17, 1, new Color(238, 198, 129));
        Text($"SCORE {State.Score}", 585, 17, 1, new Color(255, 213, 135));
        Text($"LIVES {State.Lives}", 690, 17, 1, new Color(240, 121, 105));

        var floor = (int)Math.Round(State.FloorPosition);
        Text($"FLOOR {floor + 1}/{State.FloorCount}", 24, 62, 1, new Color(115, 196, 209));
        if (State.ActiveRespawnPoint is { } activePoint)
            Text($"RESPAWN FLOOR {activePoint.Floor + 1}", 250, 62, 1, new Color(111, 226, 166));
        if (State.Intel < State.RequiredIntel)
            Text("FIND THE GOLD FILES", 690, 62, 1, new Color(198, 157, 111));
        else
            Text("REACH THE GETAWAY CAR", 690, 62, 1, new Color(112, 225, 222));

        if (State.Doors.Any(door => !door.Collected &&
                                    FloorY(door.Floor) + _cameraOffset > 45f &&
                                    FloorY(door.Floor) + _cameraOffset - 58f < ScreenHeight))
            Text("INTEL IN VIEW", 690, 80, 1, new Color(255, 225, 120));

        if (!State.IsOnEscalator && floor > 0 &&
            !State.Elevators.Any(car => car.BottomFloor < floor && car.TopFloor >= floor))
            Text("STAIRS DOWN TO NEXT LIFT", 24, 80, 1, new Color(238, 198, 129));
        else if (!State.IsOnEscalator && floor < State.FloorCount - 1 &&
                 !State.Elevators.Any(car => car.BottomFloor <= floor && car.TopFloor > floor))
            Text("STAIRS UP TO NEXT LIFT", 24, 80, 1, new Color(238, 198, 129));

        if (!State.IsOnEscalator && !State.IsOnElevatorRoof && !State.IsFallingInElevatorShaft &&
            State.JumpHeight == 0f && State.RespawnPoints.Any(point =>
                Math.Abs(State.FloorPosition - point.Floor) < 0.05f &&
                Math.Abs(State.PlayerX - point.X) <= RespawnPointInteractionRadius))
            Text(_previousController.IsConnected ? "F / RB SET CHECKPOINT" : "F SET CHECKPOINT",
                24, 98, 1, new Color(255, 202, 112));

        if (State.IsOnElevatorRoof)
            Text(_previousController.IsConnected ? "ROOF: STICK LIFT / EXIT AT FLOOR" :
                "ROOF: W/S LIFT  A/D EXIT AT FLOOR", 24, 492, 1, new Color(238, 198, 129));

        Text(_previousController.IsConnected
                ? "STICK/DPAD MOVE/LIFT  B JUMP  X FIRE  A CROUCH  Y SEAL  RB CHECKPOINT"
                : "A/D MOVE   W/S LIFT/STAIRS   ALT JUMP   SPACE FIRE   C/CTRL CROUCH   E SEAL",
            24, 510, 1, new Color(119, 145, 165));
        Text($"PLAYER {_login.Username}", 545, 510, 1, new Color(119, 145, 165));
    }

    private void DrawTitleButton()
    {
        var hovered = TitleButtonBounds.Contains(_previousMouse.Position);
        Fill(TitleButtonBounds.X, TitleButtonBounds.Y, TitleButtonBounds.Width, TitleButtonBounds.Height,
            hovered ? new Color(200, 159, 93) : new Color(116, 100, 74));
        Fill(TitleButtonBounds.X + 1, TitleButtonBounds.Y + 1, TitleButtonBounds.Width - 2,
            TitleButtonBounds.Height - 2, new Color(9, 16, 30));
        Text(_previousController.IsConnected ? "MENU M / START" : "TITLE MENU  M",
            TitleButtonBounds.X + 34, TitleButtonBounds.Y + 11, 1,
            hovered ? new Color(255, 213, 135) : new Color(217, 210, 192));
    }

    private void DrawWorldPrompts()
    {
        var floor = (int)Math.Round(State.FloorPosition);
        var shaftX = State.CurrentElevator.X;
        var shaftDistance = Math.Abs(State.PlayerX - shaftX);
        if (!State.IsOnElevatorRoof && !State.IsFallingInElevatorShaft &&
            shaftDistance >= 25f && shaftDistance < ElevatorCallRadius &&
            Math.Abs(State.FloorPosition - floor) < 0.001f)
            Text(_previousController.IsConnected ? "STICK / W/S CALL" : "W/S CALL",
                (int)shaftX - 24, (int)FloorY(floor) - 65, 1, Color.White);
    }

    private void DrawGetawayCar()
    {
        const int frameWidth = 543;
        const int frameHeight = 241;
        const int width = 180;
        const int height = 80;
        var elapsed = State.GetawayElapsed ?? 0f;
        var x = GetawayCarX + (int)(Math.Max(0f, elapsed - GetawayEntryDuration) * 190f);
        var y = (int)FloorY(0) - 68;
        var frame = GetawayCarAnimation.Frame(State.GetawayElapsed);
        var source = new Rectangle(frame.Column * frameWidth, frame.Row * frameHeight, frameWidth, frameHeight);
        var destination = new Rectangle(x, y, width, height);
        _spriteBatch.Draw(_getawayCarSheet, destination, source, Color.White, 0f, Vector2.Zero,
            SpriteEffects.FlipHorizontally, 0f);
    }

    private void DrawOverlay(string title, string subtitle)
    {
        Fill(0, 0, ScreenWidth, ScreenHeight, new Color(4, 8, 18, 215));
        Text(title, 278, 225, 3, new Color(112, 225, 222));
        Text(subtitle, 258, 278, 1, new Color(232, 198, 139));
    }

    private void DrawLevelComplete()
    {
        _spriteBatch.Draw(_levelCompleteScreen, new Rectangle(0, 0, ScreenWidth, ScreenHeight), Color.White);
        DrawLevelCompleteText(LevelCompleteScreen.CaseHeading(State.LevelNumber), 330, 289, 390, false);
        DrawLevelCompleteText(LevelCompleteScreen.IntelCount(State.Intel, State.RequiredIntel), 560, 366, 100, true);
        var scoreText = $"SCORE {State.Score}";
        Text(scoreText, 232 - scoreText.Length * 9, 232, 3, new Color(255, 213, 135));
        if (_previousController.IsConnected)
            Text("A NEXT   START MENU", 165, 467, 1, new Color(238, 198, 129));
        if (!LevelCompleteScreen.CanContinue(_getawayVictoryPlayer.State))
        {
            var button = LevelCompleteScreen.NextButton;
            Fill(button.X + 4, button.Y + 4, button.Width - 8, button.Height - 8, new Color(4, 8, 18, 230));
            Text("PLEASE WAIT", 164, 386, 2, new Color(255, 213, 135));
        }
    }

    private void DrawLevelCompleteText(string value, float anchorX, float y, float maxWidth, bool alignRight)
    {
        const string characters = "0123456789/ACDELOS ";
        float Advance(char character) => character switch
        {
            >= '0' and <= '9' => 16.685f,
            '/' or ' ' => 8.335f,
            'A' or 'C' or 'D' => 21.665f,
            'E' or 'S' => 20.01f,
            'L' => 18.325f,
            'O' => 23.335f,
            _ => throw new InvalidOperationException($"Unsupported completion-screen character: {character}")
        };

        var width = value.Sum(Advance);
        var scale = Math.Min(1f, maxWidth / width);
        var x = anchorX - width * scale * (alignRight ? 1f : 0.5f);
        var imageScale = new Vector2(ScreenWidth / 1365f, ScreenHeight / 768f);
        var color = new Color(245, 188, 100);
        foreach (var character in value)
        {
            var index = characters.IndexOf(character);
            var source = new Rectangle(index * 32, 0, 32, 40);
            _spriteBatch.Draw(_levelCompleteFont, new Vector2(x * imageScale.X, y * imageScale.Y),
                source, color, 0f, Vector2.Zero, imageScale * scale, SpriteEffects.None, 0f);
            x += Advance(character) * scale;
        }
    }

    private void Text(string value, int x, int y, int scale, Color color)
    {
        var cursor = x;
        foreach (var character in value.ToUpperInvariant())
        {
            if (Glyphs.TryGetValue(character, out var glyph))
            {
                for (var row = 0; row < glyph.Length; row++)
                for (var column = 0; column < glyph[row].Length; column++)
                    if (glyph[row][column] == '1')
                        Fill(cursor + column * scale, y + row * scale, scale, scale, color);
            }
            cursor += 6 * scale;
        }
    }

    private void Fill(int x, int y, int width, int height, Color color)
    {
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, width, height), color);
    }

    private void DrawSprite(Texture2D texture, Rectangle source, Rectangle destination) =>
        _spriteBatch.Draw(texture, destination, source, Color.White);

    private void Glow(int x, int y, int width, int height, Color color)
    {
        _spriteBatch.Draw(_glow, new Rectangle(x - width / 2, y - height / 2, width, height), color);
    }

    private float PlayerY => FloorY(State.FloorPosition);

    private bool IsVisible(float worldY) =>
        worldY + _cameraOffset >= -FloorSpacing - 100f && worldY + _cameraOffset <= ScreenHeight + FloorSpacing + 100f;

    private bool Pressed(KeyboardState keyboard, Keys key) =>
        keyboard.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
        ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
        ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
        ['C'] = new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
        ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
        ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
        ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
        ['G'] = new[] { "01111", "10000", "10000", "10111", "10001", "10001", "01111" },
        ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
        ['I'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "11111" },
        ['J'] = new[] { "00111", "00010", "00010", "00010", "10010", "10010", "01100" },
        ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
        ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
        ['M'] = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
        ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
        ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
        ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
        ['Q'] = new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" },
        ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
        ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
        ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
        ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
        ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" },
        ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "10101", "01010" },
        ['X'] = new[] { "10001", "10001", "01010", "00100", "01010", "10001", "10001" },
        ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
        ['Z'] = new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" },
        ['*'] = new[] { "00000", "10101", "01110", "11111", "01110", "10101", "00000" },
        ['?'] = new[] { "01110", "10001", "00001", "00010", "00100", "00000", "00100" },
        ['.'] = new[] { "00000", "00000", "00000", "00000", "00000", "00110", "00110" },
        [':'] = new[] { "00000", "00100", "00100", "00000", "00100", "00100", "00000" },
        ['0'] = new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" },
        ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
        ['2'] = new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" },
        ['3'] = new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" },
        ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
        ['5'] = new[] { "11111", "10000", "10000", "11110", "00001", "00001", "11110" },
        ['6'] = new[] { "01110", "10000", "10000", "11110", "10001", "10001", "01110" },
        ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
        ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
        ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00001", "01110" },
        ['-'] = new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" },
        ['>'] = new[] { "10000", "01000", "00100", "00010", "00100", "01000", "10000" },
        ['/'] = new[] { "00001", "00010", "00010", "00100", "01000", "01000", "10000" }
    };

}
