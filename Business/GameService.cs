namespace ElevatorAction.Business;

public sealed class GameService
{
    private static readonly IReadOnlyList<int> CheatLevels = Array.AsReadOnly(Enumerable.Range(1, 100).ToArray());
    private readonly GameState _state = new();
    private readonly Dictionary<ElevatorCar, TransportController> _transports = new();
    private readonly ILevelRepository _levelRepository;
    private readonly IProgressRepository _progressRepository;
    private readonly Random _random;
    private readonly bool _allowCheatLevels;
    private IReadOnlyList<int> _completedLevels;
    private RunCheckpoint? _checkpoint;
    private RunCheckpoint? _pendingCheckpoint;
    private PendingSave _pendingSave;
    private HighScoreEntry? _pendingHighScore;
    private int _levelStartScore;
    private float _levelStartingTime;
    private int _deathsThisLevel;
    private bool _gameOverPersisted;
    private PlayerStartDefinition _playerStart;
    private Escalator? _playerEscalator;
    private ElevatorCar? _playerFallingElevator;
    private float _escalatorProgress;
    private int _escalatorDirection;
    private float _shotCooldown;
    private float _jumpVelocity;
    private float _shaftFallVelocity;
    private const float JumpSpeed = 270f;
    private const float Gravity = 900f;
    private const float ChandelierGravity = 500f;

    private enum PendingSave { None, Checkpoint, Completion, GameOver, HighScore }
    private readonly IHighScoreRepository? _highScoreRepository;
    private readonly string? _playerName;

    public GameService(ILevelRepository levelRepository, IProgressRepository progressRepository,
        bool allowCheatLevels = false, Random? random = null, string? playerName = null,
        IHighScoreRepository? highScoreRepository = null)
    {
        _levelRepository = levelRepository;
        _progressRepository = progressRepository;
        _playerName = playerName;
        _highScoreRepository = highScoreRepository;
        _random = random ?? Random.Shared;
        _allowCheatLevels = allowCheatLevels;
        var progress = progressRepository.LoadProgress();
        _completedLevels = progress.CompletedLevels;
        _checkpoint = progress.Checkpoint;
        _pendingHighScore = progress.PendingHighScore;
        _state.Lives = 3;
        LoadLevel(1);
        if (_pendingHighScore is not null)
            SubmitPendingHighScore();
    }

    private void ExpireLevel()
    {
        _state.GameOverReason = GameOverReason.OutOfTime;
        _state.Lost = true;
        FinalizeGameOver();
    }

    private void LoadLevel(int levelNumber)
    {
        var level = _levelRepository.Load(levelNumber);
        _playerStart = level.PlayerStart;
        if (level.FloorCount < 1 || _playerStart.Floor < 0 || _playerStart.Floor >= level.FloorCount ||
            !float.IsFinite(_playerStart.X) || _playerStart.X < 48f || _playerStart.X > 912f ||
            (_playerStart.ParachuteArrival && _playerStart.Floor != level.FloorCount - 1) ||
            (level.TimeLimitSeconds is { } timeLimit && (!float.IsFinite(timeLimit) || timeLimit <= 0f)))
            throw new ArgumentException("The player's starting position or parachute arrival is invalid.");
        _state.LevelNumber = levelNumber;
        _state.FloorCount = level.FloorCount;
        _levelStartingTime = level.TimeLimitSeconds ?? GameRules.LevelTimeLimit(level.FloorCount);
        _state.LevelTimeRemaining = _levelStartingTime;
        _deathsThisLevel = 0;
        _state.RequiredIntel = level.RequiredIntel;
        _state.MutableDoors.Clear();
        _state.MutableEnemies.Clear();
        _state.MutableSpawnPoints.Clear();
        _state.MutableLights.Clear();
        _state.MutableEscalators.Clear();
        _state.MutableElevators.Clear();
        _state.MutableRespawnPoints.Clear();
        _state.MutableWalls.Clear();
        _transports.Clear();
        var elevatorDefinitions = level.Elevators.Count == 0
            ? new[] { new ElevatorDefinition(0, level.FloorCount - 1, 0) }
            : level.Elevators.ToArray();
        foreach (var definition in elevatorDefinitions)
        {
            if (definition.BottomFloor < 0 || definition.TopFloor < definition.BottomFloor ||
                definition.TopFloor >= level.FloorCount || definition.StartFloor < definition.BottomFloor ||
                definition.StartFloor > definition.TopFloor || !float.IsFinite(definition.X) ||
                definition.X < 80f || definition.X > GameRules.ScreenWidth - 80f ||
                _state.Elevators.Any(car => car.BottomFloor <= definition.TopFloor &&
                    car.TopFloor >= definition.BottomFloor &&
                    Math.Abs(car.X - definition.X) < 2 * GameRules.ElevatorCallRadius))
                throw new ArgumentException("Elevators must have valid ranges and distinct, well-spaced shafts.");
            var car = new ElevatorCar(definition.BottomFloor, definition.TopFloor, definition.StartFloor, definition.X);
            _state.MutableElevators.Add(car);
            _transports.Add(car, new TransportController(_state, car));
        }
        if (Enumerable.Range(0, level.FloorCount).Any(floor =>
                _state.Elevators.Count(car => floor >= car.BottomFloor && floor <= car.TopFloor) is
                    0 or > GameRules.MaximumElevatorsPerFloor))
            throw new ArgumentException("Each floor must be served by one to three elevators.");
        if (level.Walls.Count > 1)
            throw new ArgumentException("A level can have at most one wall.");
        foreach (var wall in level.Walls)
        {
            if (wall.Floor < 0 || wall.Floor >= level.FloorCount || !float.IsFinite(wall.X) ||
                wall.X < 80f || wall.X > GameRules.ScreenWidth - 80f ||
                (wall.Floor == _playerStart.Floor &&
                 Math.Abs(wall.X - _playerStart.X) < GameRules.WallHalfWidth + GameRules.CharacterWallRadius) ||
                _state.Elevators.Any(car => wall.Floor >= car.BottomFloor && wall.Floor <= car.TopFloor &&
                    Math.Abs(car.X - wall.X) <
                    GameRules.ElevatorCallRadius + GameRules.WallHalfWidth + GameRules.CharacterWallRadius))
                throw new ArgumentException("Walls must be on valid floors and clear of elevator call zones.");
            _state.MutableWalls.Add(wall);
        }
        _state.PlayerX = _playerStart.X;
        _state.FloorPosition = _playerStart.Floor;
        _state.IntroElapsed = _playerStart.ParachuteArrival ? 0f : GameRules.IntroDuration;
        foreach (var escalator in level.Escalators)
        {
            if (escalator.LowerFloor < 0 || escalator.LowerFloor >= level.FloorCount - 1 ||
                !float.IsFinite(escalator.LowerX) || !float.IsFinite(escalator.UpperX) ||
                escalator.LowerX < 48f || escalator.LowerX > 912f ||
                escalator.UpperX < 48f || escalator.UpperX > 912f ||
                _state.Elevators.Any(car => car.BottomFloor <= escalator.LowerFloor + 1 &&
                    car.TopFloor >= escalator.LowerFloor &&
                    Math.Min(escalator.LowerX, escalator.UpperX) < car.X + 25f &&
                    Math.Max(escalator.LowerX, escalator.UpperX) > car.X - 25f) ||
                _state.Walls.Any(wall => (wall.Floor == escalator.LowerFloor ||
                                          wall.Floor == escalator.LowerFloor + 1) &&
                    wall.X >= Math.Min(escalator.LowerX, escalator.UpperX) -
                        GameRules.EscalatorEntranceRadius - GameRules.WallHalfWidth &&
                    wall.X <= Math.Max(escalator.LowerX, escalator.UpperX) +
                        GameRules.EscalatorEntranceRadius + GameRules.WallHalfWidth))
                throw new ArgumentException("Escalators must connect valid floors outside the elevator shaft.");
            _state.MutableEscalators.Add(new Escalator(escalator.LowerFloor, escalator.LowerX, escalator.UpperX));
        }
        var transferFloors = Enumerable.Range(1, level.FloorCount - 1)
            .Where(floor => !_state.Elevators.Any(car =>
                car.BottomFloor < floor && car.TopFloor >= floor))
            .ToArray();
        if (transferFloors.Any(floor =>
                !_state.Escalators.Any(stair => stair.LowerFloor == floor - 1)))
            throw new ArgumentException("Elevator sections must be connected by escalators.");
        foreach (var door in level.Doors)
        {
            if (_state.Walls.Any(wall => wall.Floor == door.Floor && Math.Abs(wall.X - door.X) < 60f))
                throw new ArgumentException("File doors must be clear of walls.");
            _state.MutableDoors.Add(new Door(door.Floor, door.X));
        }
        var spawnPoints = new Dictionary<(int Floor, float X), SpawnPoint>();
        foreach (var enemy in level.Enemies)
        {
            if (_state.Escalators.Any(escalator =>
                (enemy.Floor == escalator.LowerFloor || enemy.Floor == escalator.LowerFloor + 1) &&
                enemy.StartX >= Math.Min(escalator.LowerX, escalator.UpperX) - GameRules.SpawnEscalatorClearance &&
                enemy.StartX <= Math.Max(escalator.LowerX, escalator.UpperX) + GameRules.SpawnEscalatorClearance))
                throw new ArgumentException("Guard entrances must not overlap escalators.");
            if (_state.Walls.Any(wall => wall.Floor == enemy.Floor &&
                Math.Abs(wall.X - enemy.StartX) < GameRules.WallHalfWidth + GameRules.CharacterWallRadius))
                throw new ArgumentException("Guard entrances must be clear of walls.");
            var location = (enemy.Floor, enemy.StartX);
            if (!spawnPoints.TryGetValue(location, out var spawnPoint))
            {
                spawnPoint = new SpawnPoint(enemy.Floor, enemy.StartX, enemy.CanSealEntrance);
                spawnPoints.Add(location, spawnPoint);
                _state.MutableSpawnPoints.Add(spawnPoint);
            }
            _state.MutableEnemies.Add(new Enemy(spawnPoint, enemy.Left, enemy.Right, enemy.CanUseElevator));
        }
        foreach (var light in level.Lights)
            _state.MutableLights.Add(new Light(light.Floor, light.X, light.Kind));
        foreach (var floor in transferFloors)
        {
            var car = _state.Elevators.First(item => floor >= item.BottomFloor && floor <= item.TopFloor);
            _state.MutableRespawnPoints.Add(new RespawnPoint(car.BottomFloor, car.X, FindRespawnX(car)));
        }
        ResetLevel();
    }

    private float FindRespawnX(ElevatorCar car)
    {
        var offset = car.X < GameRules.ScreenWidth / 2f ? -25f : 25f;
        foreach (var x in new[] { car.X + offset, car.X - offset, car.X })
        {
            if (_state.SpawnPoints.Any(point => point.Floor == car.BottomFloor && Math.Abs(point.X - x) < 30f) ||
                _state.Doors.Any(door => door.Floor == car.BottomFloor && Math.Abs(door.X - x) < 30f) ||
                _state.Escalators.Any(stair =>
                    (stair.LowerFloor == car.BottomFloor &&
                     Math.Abs(stair.LowerX - x) <= GameRules.EscalatorEntranceRadius) ||
                    (stair.LowerFloor + 1 == car.BottomFloor &&
                     Math.Abs(stair.UpperX - x) <= GameRules.EscalatorEntranceRadius)))
                continue;
            return x;
        }
        throw new ArgumentException("No clear landing is available for a respawn point.");
    }

    public GameState State => _state;
    public IReadOnlyList<int> CompletedLevels => _completedLevels;
    public IReadOnlyList<int> SelectableLevels => _allowCheatLevels ? CheatLevels : _completedLevels;
    public bool HasCheatLevelAccess => _allowCheatLevels;
    public RunCheckpoint? SavedCheckpoint => _checkpoint;

    public void Update(GameInput input, float delta)
    {
        _state.ShotsFiredThisUpdate = 0;
        _state.EnemiesDefeatedThisUpdate = 0;
        _state.IntelCollectedThisUpdate = 0;
        _state.GetawayStartedThisUpdate = false;
        if (_state.Won || _state.Lost)
            return;

        if (_state.ProgressError is not null)
            return;

        if (_state.IsGetawayActive)
        {
            _state.GetawayElapsed = Math.Min(GameRules.GetawayDuration, _state.GetawayElapsed!.Value + delta);
            if (_state.GetawayElapsed >= GameRules.GetawayDuration)
                CompleteLevel();
            return;
        }

        if (_state.IsIntroActive)
        {
            _state.IntroElapsed = Math.Min(GameRules.IntroDuration, _state.IntroElapsed + delta);
            return;
        }

        _state.LevelTimeRemaining = Math.Max(0f, _state.LevelTimeRemaining - delta);
        if (_state.LevelTimeRemaining == 0f)
        {
            ExpireLevel();
            return;
        }

        var previousElevatorFloors = _state.Elevators.ToDictionary(car => car, car => car.FloorPosition);
        var previousPlayerFeet = _state.FloorPosition + _state.JumpHeight / GameRules.FloorSpacing;
        var previousGuardFeet = _state.Enemies.Select(enemy => enemy.FloorPosition).ToArray();
        var defeatedGuards = _state.Enemies.Where(enemy => enemy.Defeated).ToArray();
        _state.AnimationTime += delta;
        UpdatePlayer(input, delta);
        if (_state.IsGetawayActive)
            return;
        UpdateEnemies(delta);
        foreach (var transport in _transports.Values)
            transport.Update(input, _state.JumpHeight > 0f || _jumpVelocity != 0f ||
                _state.IsFallingInElevatorShaft, delta);
        foreach (var car in _state.Elevators.OrderByDescending(item => item.FloorPosition))
        {
            ResolveElevatorRoof(car, previousElevatorFloors[car], previousPlayerFeet, previousGuardFeet);
            CheckElevatorCrushing(car, previousElevatorFloors[car], previousPlayerFeet, previousGuardFeet);
        }
        UpdateShots(delta);
        UpdateLights(delta);
        CheckCollisions();
        UpdateRespawns(defeatedGuards, delta);
        _shotCooldown = Math.Max(0f, _shotCooldown - delta);
        _state.Invulnerability = Math.Max(0f, _state.Invulnerability - delta);
        if (_state.Lost)
            FinalizeGameOver();
    }

    private void UpdatePlayer(GameInput input, float delta)
    {
        var horizontal = Math.Clamp(input.Horizontal, -1, 1);
        var grounded = _state.JumpHeight == 0f && _jumpVelocity == 0f && !_state.IsFallingInElevatorShaft;
        _state.Crouching = input.Crouch && grounded;
        _state.Moving = horizontal != 0;
        if (_state.Moving)
            _state.Facing = horizontal;
        if (_playerEscalator is null && grounded && !_state.IsOnElevatorRoof && input.Up != input.Down)
        {
            var direction = input.Up ? 1 : -1;
            _playerEscalator = _state.Escalators
                .Where(escalator =>
                    Math.Abs(_state.FloorPosition - (direction > 0 ? escalator.LowerFloor : escalator.LowerFloor + 1)) < 0.001f &&
                    Math.Abs(_state.PlayerX - (direction > 0 ? escalator.LowerX : escalator.UpperX)) <= GameRules.EscalatorEntranceRadius)
                .MinBy(escalator => Math.Abs(_state.PlayerX - (direction > 0 ? escalator.LowerX : escalator.UpperX)));
            if (_playerEscalator is not null)
            {
                _escalatorDirection = direction;
                _escalatorProgress = direction > 0 ? 0f : 1f;
            }
        }

        var ridingEscalator = _playerEscalator is not null;
        if (_playerEscalator is not null)
        {
            _state.IsOnEscalator = true;
            _state.Moving = true;
            _escalatorProgress = Math.Clamp(
                _escalatorProgress + _escalatorDirection * GameRules.EscalatorSpeed * delta, 0f, 1f);
            var nextX = _playerEscalator.XAt(_escalatorProgress);
            if (horizontal == 0 && nextX != _state.PlayerX)
                _state.Facing = Math.Sign(nextX - _state.PlayerX);
            _state.PlayerX = nextX;
            _state.FloorPosition = _playerEscalator.LowerFloor + _escalatorProgress;
            if ((_escalatorDirection > 0 && _escalatorProgress == 1f) ||
                (_escalatorDirection < 0 && _escalatorProgress == 0f))
            {
                _playerEscalator = null;
                _state.IsOnEscalator = false;
            }
        }
        else if (_state.IsOnElevatorRoof)
        {
            var shaftX = _state.PlayerRoofElevator!.X;
            var nextX = _state.PlayerX + horizontal * (_state.Crouching ? 115f : 210f) * delta;
            var landing = MathF.Round(_state.FloorPosition);
            if (Math.Abs(_state.FloorPosition - landing) < 0.04f &&
                Math.Abs(nextX - shaftX) >= 25f)
            {
                _state.PlayerX = _state.LimitWallMovement(landing, _state.PlayerX,
                    Math.Clamp(nextX, 48f, 912f));
                _state.FloorPosition = landing;
                _state.IsOnElevatorRoof = false;
                _state.PlayerRoofElevator = null;
            }
            else
                _state.PlayerX = Math.Clamp(nextX, shaftX - 24f, shaftX + 24f);
        }
        else if (_state.IsFallingInElevatorShaft)
        {
            var shaftX = _playerFallingElevator!.X;
            _state.PlayerX = Math.Clamp(_state.PlayerX + horizontal * 210f * delta,
                shaftX - 24f, shaftX + 24f);
            _state.FloorPosition -= (_shaftFallVelocity * delta + 0.5f * Gravity * delta * delta) / GameRules.FloorSpacing;
            _shaftFallVelocity += Gravity * delta;
        }
        else
        {
            var speed = _state.Crouching ? 115f : 210f;
            var shaftX = _state.CurrentElevator.X;
            var wasOnCar = grounded && Math.Abs(_state.PlayerX - shaftX) < 25f &&
                           Math.Abs(_state.FloorPosition - _state.ElevatorFloorPosition) < 0.001f;
            var betweenFloors = Math.Abs(_state.ElevatorFloorPosition - Math.Round(_state.ElevatorFloorPosition)) > 0.001f;
            var nextX = Math.Clamp(_state.PlayerX + horizontal * speed * delta, 48f, 912f);
            _state.PlayerX = _state.LimitWallMovement(_state.FloorPosition, _state.PlayerX, nextX);
            if (wasOnCar && betweenFloors)
                _state.PlayerX = Math.Clamp(_state.PlayerX, shaftX - 24f, shaftX + 24f);

            var inElevator = Math.Abs(_state.PlayerX - shaftX) < 25f;
            if (!inElevator && grounded)
                _state.FloorPosition = Math.Clamp((float)Math.Round(_state.FloorPosition), 0f, _state.FloorCount - 1);
        }

        if (input.Jump && grounded && !_state.Crouching && !ridingEscalator && !_state.IsOnElevatorRoof &&
            Math.Abs(_state.FloorPosition - Math.Round(_state.FloorPosition)) < 0.02f)
            _jumpVelocity = JumpSpeed;

        var airborne = _state.JumpHeight > 0f || _jumpVelocity != 0f;
        if (airborne)
        {
            _state.JumpHeight += _jumpVelocity * delta - 0.5f * Gravity * delta * delta;
            _jumpVelocity -= Gravity * delta;
            if (_state.JumpHeight > GameRules.MaxJumpHeight)
            {
                _state.JumpHeight = GameRules.MaxJumpHeight;
                _jumpVelocity = Math.Min(0f, _jumpVelocity);
            }
            if (_state.JumpHeight <= 0f && _jumpVelocity <= 0f)
            {
                var fallingElevator = _state.Elevators.FirstOrDefault(car =>
                    {
                        var roof = car.FloorPosition + GameRules.ElevatorRoofHeight / GameRules.FloorSpacing;
                        return _state.FloorPosition >= car.BottomFloor && _state.FloorPosition <= car.TopFloor &&
                               Math.Abs(_state.PlayerX - car.X) < 25f &&
                               roof < _state.FloorPosition - 0.001f && roof >= _state.FloorPosition - 1f;
                    });
                if (fallingElevator is not null)
                {
                    _state.FloorPosition += _state.JumpHeight / GameRules.FloorSpacing;
                    _state.IsFallingInElevatorShaft = true;
                    _playerFallingElevator = fallingElevator;
                    _shaftFallVelocity = -_jumpVelocity;
                }
                _state.JumpHeight = 0f;
                _jumpVelocity = 0f;
            }
        }

        if (input.Fire && _shotCooldown <= 0f)
        {
            var shotFloor = (int)Math.Round(_state.FloorPosition);
            var shotHeight = _state.Crouching ? GameRules.CrouchingShotHeight :
                airborne ? GameRules.JumpShotHeight : GameRules.StandingShotHeight;
            var height = shotHeight +
                         _state.JumpHeight + (_state.FloorPosition - shotFloor) * GameRules.FloorSpacing;
            _state.MutableShots.Add(new Shot(
                _state.PlayerX + _state.Facing * 17f,
                shotFloor,
                _state.Facing,
                height,
                ShotOwner.Player));
            _state.ShotsFiredThisUpdate++;
            _state.LastPlayerShotAt = _state.AnimationTime;
            _shotCooldown = 0.28f;
        }

        if (input.Interact && _state.JumpHeight < 25f)
        {
            var spawnPoint = _state.SpawnPoints
                .Where(point => point.CanSeal && !point.Closed &&
                                Math.Abs(_state.FloorPosition - point.Floor) < 0.2f &&
                                Math.Abs(_state.PlayerX - point.X) <= GameRules.SpawnInteractionRadius)
                .OrderBy(point => Math.Abs(_state.PlayerX - point.X))
                .FirstOrDefault();
            if (spawnPoint is not null)
            {
                spawnPoint.Closed = true;
                _state.Score = checked(_state.Score + GameRules.SealedEntranceScore);
            }
        }

        if (input.ActivateRespawnPoint && _state.JumpHeight == 0f && _jumpVelocity == 0f &&
            !_state.IsOnEscalator && !_state.IsOnElevatorRoof && !_state.IsFallingInElevatorShaft)
        {
            var point = _state.RespawnPoints
                .Where(point => Math.Abs(_state.FloorPosition - point.Floor) < 0.05f &&
                                Math.Abs(_state.PlayerX - point.X) <= GameRules.RespawnPointInteractionRadius)
                .MinBy(point => Math.Abs(_state.PlayerX - point.X));
            if (point is not null)
                _state.ActiveRespawnPoint = point;
        }

        var currentFloor = (int)Math.Round(_state.FloorPosition);
        foreach (var door in _state.Doors)
        {
            if (!door.Collected && door.Floor == currentFloor &&
                Math.Abs(_state.FloorPosition - door.Floor) < 0.05f &&
                _state.JumpHeight < 44f && Math.Abs(_state.PlayerX - door.X) < 30f)
            {
                door.Collected = true;
                _state.Intel++;
                _state.IntelCollectedThisUpdate++;
                _state.Score = checked(_state.Score + GameRules.IntelScore);
            }
        }

        if (Math.Abs(_state.FloorPosition) < 0.05f && _state.JumpHeight == 0f &&
            _state.Intel >= _state.RequiredIntel && _state.PlayerX > 870f)
        {
            _state.GetawayElapsed = 0f;
            _state.GetawayStartedThisUpdate = true;
            _state.Moving = false;
            _state.Crouching = false;
        }
    }

    private void UpdateEnemies(float delta)
    {
        foreach (var enemy in _state.Enemies)
        {
            if (enemy.Defeated)
                continue;

            enemy.LowShotRecoveryRemaining = Math.Max(0f, enemy.LowShotRecoveryRemaining - delta);
            var previousX = enemy.X;
            if (enemy.IsCrouching)
            {
                enemy.Moving = false;
            }
            else if (enemy.IsOnElevatorRoof)
            {
                var landing = MathF.Round(enemy.FloorPosition);
                if (Math.Abs(enemy.FloorPosition - landing) < 0.02f)
                {
                    var shaftX = enemy.RoofElevator!.X;
                    var side = enemy.X < shaftX ? -1f : 1f;
                    enemy.Direction = side;
                    enemy.Facing = (int)side;
                    enemy.X = _state.LimitWallMovement(landing, enemy.X,
                        enemy.X + side * enemy.Speed * delta);
                    if (Math.Abs(enemy.X - shaftX) >= 25f)
                    {
                        enemy.IsOnElevatorRoof = false;
                        enemy.RoofElevator = null;
                        enemy.FloorPosition = landing;
                    }
                }
            }
            else if (enemy.IsFallingInElevatorShaft)
            {
                enemy.FloorPosition -= (enemy.ShaftFallVelocity * delta + 0.5f * Gravity * delta * delta) /
                                       GameRules.FloorSpacing;
                enemy.ShaftFallVelocity += Gravity * delta;
            }
            else
            {
                var wasPatrolling = enemy.Navigation == EnemyNavigation.Patrol;
                _transports[GuardElevator(enemy)].MoveGuard(enemy, delta);
                var fallingElevator = _state.Elevators.FirstOrDefault(car =>
                {
                    var roof = car.FloorPosition + GameRules.ElevatorRoofHeight / GameRules.FloorSpacing;
                    return enemy.FloorPosition >= car.BottomFloor && enemy.FloorPosition <= car.TopFloor &&
                           Math.Abs(previousX - car.X) >= 25f && Math.Abs(enemy.X - car.X) < 25f &&
                           roof < enemy.FloorPosition - 0.001f && roof >= enemy.FloorPosition - 1f;
                });
                if (wasPatrolling && enemy.Navigation == EnemyNavigation.Patrol &&
                    fallingElevator is not null)
                {
                    enemy.IsFallingInElevatorShaft = true;
                    enemy.FallingElevator = fallingElevator;
                    enemy.ShaftFallVelocity = 0f;
                }
            }
            enemy.Moving = enemy.X != previousX;
            UpdateBlindness(enemy, delta);

            if (enemy.Blinded > 0f || enemy.IsFallingInElevatorShaft)
            {
                enemy.Facing = Math.Sign(enemy.Direction);
                enemy.FireCooldown = 0.9f;
                enemy.LowShotWindupRemaining = 0f;
                continue;
            }

            var distance = _state.PlayerX - enemy.X;
            if (Math.Abs(_state.FloorPosition - enemy.FloorPosition) > 0.2f ||
                Math.Abs(distance) > 400f || Math.Abs(distance) < 24f ||
                _state.WallSeparates(enemy.FloorPosition, enemy.X, _state.PlayerX))
            {
                enemy.Facing = Math.Sign(enemy.Direction);
                enemy.FireCooldown = 0.9f;
                enemy.LowShotWindupRemaining = 0f;
                continue;
            }

            enemy.Facing = Math.Sign(distance);
            if (enemy.LowShotWindupRemaining > 0f)
            {
                enemy.LowShotWindupRemaining = Math.Max(0f, enemy.LowShotWindupRemaining - delta);
                if (enemy.LowShotWindupRemaining > 0f)
                    continue;
                enemy.LowShotRecoveryRemaining = GameRules.GuardLowShotRecovery;
            }
            else
            {
                enemy.FireCooldown -= delta;
                if (enemy.FireCooldown > 0f)
                    continue;
                if (!enemy.PendingLowShot && _random.NextDouble() < GameRules.LowShotProbability(_state.LevelNumber))
                    enemy.PendingLowShot = true;
                if (enemy.PendingLowShot)
                {
                    enemy.LowShotWindupRemaining = GameRules.GuardLowShotWindup;
                    continue;
                }
            }

            var shotHeight = enemy.PendingLowShot ? GameRules.CrouchingShotHeight : GameRules.StandingShotHeight;
            _state.MutableShots.Add(new Shot(
                enemy.X + enemy.Facing * 17f,
                enemy.Floor,
                enemy.Facing,
                shotHeight + (enemy.FloorPosition - enemy.Floor) * GameRules.FloorSpacing,
                ShotOwner.Enemy));
            _state.ShotsFiredThisUpdate++;
            enemy.LastShotAt = _state.AnimationTime;
            enemy.PendingLowShot = false;
            enemy.FireCooldown = 1.6f;
        }
    }

    private ElevatorCar GuardElevator(Enemy enemy)
    {
        if (enemy.TargetElevator is not null)
            return enemy.TargetElevator;
        var floor = Math.Clamp(enemy.Floor, 0, _state.FloorCount - 1);
        var direction = floor == 0 ? 1 : floor == _state.FloorCount - 1 ? -1 : enemy.FloorDirection;
        var destination = Math.Clamp(floor + direction, 0, _state.FloorCount - 1);
        return _state.Elevators
            .Where(car => floor >= car.BottomFloor && floor <= car.TopFloor &&
                          destination >= car.BottomFloor && destination <= car.TopFloor &&
                          !_state.WallSeparates(floor, enemy.X, car.X))
            .MinBy(car => Math.Abs(car.X - enemy.X))
            ?? _state.Elevators
                .Where(car => floor >= car.BottomFloor && floor <= car.TopFloor &&
                              !_state.WallSeparates(floor, enemy.X, car.X))
                .MinBy(car => Math.Abs(car.X - enemy.X))
            ?? _state.ElevatorForFloor(enemy.FloorPosition, enemy.X);
    }

    private static void UpdateBlindness(Enemy enemy, float delta)
    {
        for (var i = enemy.BlindEffects.Count - 1; i >= 0; i--)
        {
            var effect = enemy.BlindEffects[i];
            effect.Remaining -= delta;
            if (effect.Remaining <= 0f || Math.Abs(enemy.FloorPosition - effect.Source.Floor) >= 0.2f ||
                Math.Abs(enemy.X - effect.Source.X) > GameRules.BlindRadius)
                enemy.BlindEffects.RemoveAt(i);
        }
    }

    private void UpdateShots(float delta)
    {
        for (var i = _state.MutableShots.Count - 1; i >= 0; i--)
        {
            var shot = _state.MutableShots[i];
            var previousX = shot.X;
            shot.X += shot.Direction * (shot.Owner == ShotOwner.Player ? 520f : 300f) * delta;
            var wall = _state.Walls
                .Where(item =>
                {
                    var heightAboveWall = shot.Height + (shot.Floor - item.Floor) * GameRules.FloorSpacing;
                    return heightAboveWall >= 0f && heightAboveWall <= GameRules.CeilingHeight &&
                        Math.Min(previousX, shot.X) <= item.X + GameRules.WallHalfWidth &&
                        Math.Max(previousX, shot.X) >= item.X - GameRules.WallHalfWidth;
                })
                .Select(item => (WallDefinition?)item)
                .FirstOrDefault();
            if (wall is { } obstacle)
            {
                var edge = obstacle.X - shot.Direction * GameRules.WallHalfWidth;
                shot.X = shot.Direction > 0 ? Math.Max(previousX, edge) : Math.Min(previousX, edge);
            }
            var left = Math.Min(previousX, shot.X) - 12f;
            var right = Math.Max(previousX, shot.X) + 12f;
            if (wall is { } blockingWall)
            {
                if (shot.Direction > 0)
                    right = Math.Min(right, blockingWall.X - GameRules.WallHalfWidth);
                else
                    left = Math.Max(left, blockingWall.X + GameRules.WallHalfWidth);
            }

            if (shot.Owner == ShotOwner.Player)
            {
                var light = _state.Lights
                    .Where(light => !light.Broken && light.Floor == shot.Floor &&
                                    Math.Abs(shot.Height - GameRules.LightHeight) <= 8f &&
                                    light.X >= left && light.X <= right)
                    .OrderBy(light => Math.Abs(light.X - previousX))
                    .FirstOrDefault();
                if (light is not null)
                {
                    BreakLight(light);
                    _state.MutableShots.RemoveAt(i);
                    continue;
                }

                var hit = _state.Enemies
                    .Where(enemy => !enemy.Defeated &&
                                    shot.Height - (enemy.FloorPosition - shot.Floor) * GameRules.FloorSpacing >= 0f &&
                                    shot.Height - (enemy.FloorPosition - shot.Floor) * GameRules.FloorSpacing <= EnemyHeight(enemy) &&
                                    enemy.X >= left && enemy.X <= right)
                    .OrderBy(enemy => Math.Abs(enemy.X - previousX))
                    .FirstOrDefault();
                if (hit is not null)
                {
                    DefeatEnemy(hit);
                    _state.MutableShots.RemoveAt(i);
                    continue;
                }
            }
            else if (_state.PlayerX >= left && _state.PlayerX <= right &&
                     shot.Height - (_state.FloorPosition - shot.Floor) * GameRules.FloorSpacing >= _state.JumpHeight &&
                     shot.Height - (_state.FloorPosition - shot.Floor) * GameRules.FloorSpacing <= _state.JumpHeight + (_state.Crouching ? GameRules.CrouchingHeight :
                         _state.JumpHeight > 0f ? GameRules.JumpingHeight : GameRules.StandingHeight))
            {
                _state.MutableShots.RemoveAt(i);
                HurtPlayer();
                continue;
            }

            if (wall is not null || shot.X < 0f || shot.X > GameRules.ScreenWidth)
                _state.MutableShots.RemoveAt(i);
        }
    }

    private void BreakLight(Light light)
    {
        light.Broken = true;
        light.Flash = 0.35f;
        light.Falling = light.Kind == LightKind.Chandelier;
        foreach (var enemy in _state.Enemies)
        {
            if (!enemy.Defeated && Math.Abs(enemy.FloorPosition - light.Floor) < 0.2f &&
                Math.Abs(enemy.X - light.X) <= GameRules.BlindRadius)
                enemy.BlindEffects.Add(new BlindEffect(light, GameRules.BlindDuration));
        }
    }

    private void UpdateLights(float delta)
    {
        foreach (var light in _state.Lights)
        {
            light.Flash = Math.Max(0f, light.Flash - delta);
            if (!light.Falling)
                continue;

            var previousHeight = light.FallHeight;
            light.FallHeight = Math.Max(0f, light.FallHeight -
                light.FallVelocity * delta - 0.5f * ChandelierGravity * delta * delta);
            light.FallVelocity += ChandelierGravity * delta;
            foreach (var enemy in _state.Enemies)
            {
                var enemyFeet = (enemy.FloorPosition - light.Floor) * GameRules.FloorSpacing;
                if (!enemy.Defeated && previousHeight >= enemyFeet &&
                    light.FallHeight <= enemyFeet + EnemyHeight(enemy) &&
                    Math.Abs(enemy.X - light.X) <= 18f)
                {
                    DefeatEnemy(enemy);
                }
            }
            if (light.FallHeight == 0f)
                light.Falling = false;
        }
    }

    private void CheckCollisions()
    {
        if (_state.Invulnerability > 0f)
            return;

        var danger = _state.Enemies.Any(enemy =>
            !enemy.Defeated &&
            !(enemy.IsOnElevatorRoof && Math.Abs(_state.FloorPosition - enemy.RoofElevator!.FloorPosition) < 0.001f) &&
            !(_state.IsOnElevatorRoof && Math.Abs(enemy.FloorPosition - _state.PlayerRoofElevator!.FloorPosition) < 0.001f) &&
            _state.JumpHeight < (enemy.FloorPosition - _state.FloorPosition) * GameRules.FloorSpacing +
                (enemy.IsCrouching ? GameRules.CrouchingHeight : GameRules.GuardContactHeight) &&
            _state.JumpHeight + (_state.Crouching ? GameRules.CrouchingHeight :
                _state.JumpHeight > 0f ? GameRules.JumpingHeight : GameRules.StandingHeight) >
                (enemy.FloorPosition - _state.FloorPosition) * GameRules.FloorSpacing &&
            Math.Abs(enemy.X - _state.PlayerX) < 23f);
        if (!danger)
            return;

        HurtPlayer();
    }

    private void ResolveElevatorRoof(ElevatorCar car, float previousElevatorFloor, float previousPlayerFeet, float[] previousGuardFeet)
    {
        var roofOffset = GameRules.ElevatorRoofHeight / GameRules.FloorSpacing;
        var previousRoof = previousElevatorFloor + roofOffset;
        var roof = car.FloorPosition + roofOffset;
        if (_state.IsFallingInElevatorShaft && ReferenceEquals(_playerFallingElevator, car) &&
            previousPlayerFeet >= previousRoof &&
            _state.FloorPosition <= roof)
        {
            _state.FloorPosition = roof;
            _state.IsFallingInElevatorShaft = false;
            _state.IsOnElevatorRoof = true;
            _state.PlayerRoofElevator = car;
            _playerFallingElevator = null;
            _shaftFallVelocity = 0f;
        }

        for (var index = 0; index < _state.Enemies.Count; index++)
        {
            var enemy = _state.Enemies[index];
            if (enemy.Defeated)
                continue;
            if (enemy.IsFallingInElevatorShaft && ReferenceEquals(enemy.FallingElevator, car) &&
                previousGuardFeet[index] >= previousRoof &&
                enemy.FloorPosition <= roof)
            {
                enemy.IsFallingInElevatorShaft = false;
                enemy.IsOnElevatorRoof = true;
                enemy.RoofElevator = car;
                enemy.FallingElevator = null;
                enemy.ShaftFallVelocity = 0f;
            }
            if (enemy.IsOnElevatorRoof && ReferenceEquals(enemy.RoofElevator, car))
                enemy.FloorPosition = roof;
        }
    }

    private void CheckElevatorCrushing(ElevatorCar car, float previousElevatorFloor, float previousPlayerFeet, float[] previousGuardFeet)
    {
        var currentFloor = car.FloorPosition;
        if (currentFloor < previousElevatorFloor)
        {
            var playerHeight = _state.Crouching ? GameRules.CrouchingHeight :
                _state.JumpHeight > 0f ? GameRules.JumpingHeight : GameRules.StandingHeight;
            if (!_state.IsOnElevatorRoof && Math.Abs(_state.PlayerX - car.X) < 25f &&
                Math.Abs(previousPlayerFeet - previousElevatorFloor) > 0.001f &&
                previousElevatorFloor > previousPlayerFeet &&
                currentFloor <= previousPlayerFeet + playerHeight / GameRules.FloorSpacing)
                HurtPlayer();

            for (var index = 0; index < _state.Enemies.Count; index++)
            {
                var enemy = _state.Enemies[index];
                if (!enemy.Defeated && !enemy.IsOnElevatorRoof && !enemy.IsRidingElevator &&
                    Math.Abs(enemy.X - car.X) < 25f &&
                    Math.Abs(previousGuardFeet[index] - previousElevatorFloor) > 0.001f &&
                    previousElevatorFloor > previousGuardFeet[index] &&
                    currentFloor <= previousGuardFeet[index] + EnemyHeight(enemy) / GameRules.FloorSpacing)
                {
                    DefeatEnemy(enemy);
                }
            }
        }
        if (currentFloor >= previousElevatorFloor)
        {
            var roofHeight = currentFloor * GameRules.FloorSpacing + GameRules.ElevatorRoofHeight;
            var ceilingHeight = GameRules.GroundY - GameRules.ElevatorShaftTopY(car.TopFloor + 1);
            var playerHeight = _state.Crouching ? GameRules.CrouchingHeight : GameRules.StandingHeight;
            if (_state.IsOnElevatorRoof && ReferenceEquals(_state.PlayerRoofElevator, car) &&
                roofHeight + playerHeight > ceilingHeight)
                HurtPlayer();

            foreach (var enemy in _state.Enemies)
                if (!enemy.Defeated && enemy.IsOnElevatorRoof && ReferenceEquals(enemy.RoofElevator, car) &&
                    roofHeight + EnemyHeight(enemy) > ceilingHeight)
                {
                    DefeatEnemy(enemy);
                }
        }
    }

    private bool SpawnIsClear(Enemy enemy)
    {
        var point = enemy.SpawnPoint;
        var dx = _state.PlayerX - point.X;
        var dy = GameRules.FloorY(_state.FloorPosition) - _state.JumpHeight - GameRules.FloorY(point.Floor);
        if (dx * dx + dy * dy <= GameRules.SpawnSafetyRadius * GameRules.SpawnSafetyRadius)
            return false;

        return !_state.Enemies.Any(other => other != enemy && !other.Defeated &&
            Math.Abs(other.FloorPosition - point.Floor) < 0.2f && Math.Abs(other.X - point.X) < 30f);
    }

    private static float EnemyHeight(Enemy enemy) =>
        enemy.IsCrouching ? GameRules.CrouchingHeight : GameRules.StandingHeight;

    private void UpdateRespawns(IEnumerable<Enemy> defeatedGuards, float delta)
    {
        foreach (var enemy in defeatedGuards)
        {
            if (enemy.SpawnPoint.Closed)
                continue;
            enemy.RespawnRemaining = Math.Max(0f, enemy.RespawnRemaining - delta);
            if (enemy.RespawnRemaining == 0f && SpawnIsClear(enemy))
                RestoreEnemy(enemy);
        }
    }

    private void DefeatEnemy(Enemy enemy)
    {
        enemy.Defeated = true;
        _state.EnemiesDefeatedThisUpdate++;
        enemy.DefeatedAt = _state.AnimationTime;
        enemy.Moving = false;
        enemy.RespawnRemaining = GameRules.RespawnDelayForLevel(_state.LevelNumber);
        enemy.PendingLowShot = false;
        enemy.LowShotWindupRemaining = 0f;
        enemy.LowShotRecoveryRemaining = 0f;
        enemy.BlindEffects.Clear();
        enemy.Navigation = EnemyNavigation.Patrol;
        foreach (var transport in _transports.Values)
            transport.Release(enemy);
        enemy.TargetElevator = null;
        enemy.TargetEscalator = null;
        enemy.IsOnElevatorRoof = false;
        enemy.RoofElevator = null;
        enemy.FallingElevator = null;
        enemy.IsFallingInElevatorShaft = false;
    }

    private static void RestoreEnemy(Enemy enemy)
    {
        enemy.Defeated = false;
        enemy.DefeatedAt = null;
        enemy.LastShotAt = null;
        enemy.Moving = false;
        enemy.RespawnRemaining = 0f;
        enemy.BlindEffects.Clear();
        enemy.FloorPosition = enemy.StartFloor;
        enemy.X = enemy.StartX;
        enemy.Direction = 1f;
        enemy.Facing = 1;
        enemy.FireCooldown = 0.9f;
        enemy.PendingLowShot = false;
        enemy.LowShotWindupRemaining = 0f;
        enemy.LowShotRecoveryRemaining = 0f;
        enemy.Navigation = EnemyNavigation.Patrol;
        enemy.PatrolRemaining = 2.5f + enemy.StartFloor * 0.4f;
        enemy.DestinationFloor = 0;
        enemy.ExitDirection = 0;
        enemy.WaitingOrder = 0;
        enemy.FloorDirection = 1;
        enemy.EscalatorTripsSinceElevator = 0;
        enemy.TargetEscalator = null;
        enemy.EscalatorProgress = 0f;
        enemy.TargetElevator = null;
        enemy.IsOnElevatorRoof = false;
        enemy.RoofElevator = null;
        enemy.FallingElevator = null;
        enemy.IsFallingInElevatorShaft = false;
        enemy.ShaftFallVelocity = 0f;
    }

    private void HurtPlayer()
    {
        if (_state.Invulnerability > 0f)
            return;

        _state.Lives--;
        _deathsThisLevel++;
        var penalty = _levelStartingTime * Math.Min(_deathsThisLevel, 3) / 10f;
        _state.LevelTimeRemaining = Math.Max(0f, _state.LevelTimeRemaining - penalty);
        _state.Invulnerability = 1.6f;
        _state.PlayerX = _state.ActiveRespawnPoint?.RespawnX ?? _playerStart.X;
        _state.LastPlayerShotAt = null;
        _state.FloorPosition = _state.ActiveRespawnPoint?.Floor ?? _playerStart.Floor;
        _state.JumpHeight = 0f;
        _jumpVelocity = 0f;
        _playerEscalator = null;
        _state.IsOnEscalator = false;
        _state.IsOnElevatorRoof = false;
        _state.PlayerRoofElevator = null;
        _playerFallingElevator = null;
        _state.IsFallingInElevatorShaft = false;
        _shaftFallVelocity = 0f;
        if (_state.Lives <= 0 || _state.LevelTimeRemaining == 0f)
        {
            _state.GameOverReason = _state.Lives <= 0
                ? GameOverReason.OutOfLives
                : GameOverReason.OutOfTime;
            _state.Lost = true;
        }
        if (!_state.Lost)
            SaveCheckpoint(new RunCheckpoint(_state.LevelNumber, _state.Lives, _levelStartScore));
    }

    public void Reset()
    {
        _state.Lives = 3;
        _state.Score = 0;
        _levelStartScore = 0;
        _gameOverPersisted = false;
        LoadLevel(1);
        SaveCheckpoint(new RunCheckpoint(_state.LevelNumber, _state.Lives, _state.Score));
    }

    public void NextLevel()
    {
        if (!_state.Won)
            throw new InvalidOperationException("The current level must be completed first.");
        LoadLevel(checked(_state.LevelNumber + 1));
    }

    public void StartCompletedLevel(int levelNumber)
    {
        if (!_completedLevels.Contains(levelNumber))
            throw new InvalidOperationException("Only completed levels can be selected.");
        StartLevel(levelNumber);
    }

    public void StartSelectedLevel(int levelNumber)
    {
        if (!SelectableLevels.Contains(levelNumber))
            throw new InvalidOperationException("The selected level is locked.");
        StartLevel(levelNumber);
    }

    private void StartLevel(int levelNumber)
    {
        _state.Lives = 3;
        _state.Score = 0;
        _levelStartScore = 0;
        _gameOverPersisted = false;
        LoadLevel(levelNumber);
        SaveCheckpoint(new RunCheckpoint(_state.LevelNumber, _state.Lives, _state.Score));
    }

    public void ContinueSavedRun()
    {
        var checkpoint = _checkpoint ?? throw new InvalidOperationException("There is no saved run to continue.");
        _state.Lives = checkpoint.Lives;
        _state.Score = checkpoint.Score;
        _levelStartScore = checkpoint.Score;
        LoadLevel(checkpoint.LevelNumber);
    }

    public void RetryProgressSave()
    {
        switch (_pendingSave)
        {
            case PendingSave.Checkpoint:
                SaveCheckpoint(_pendingCheckpoint);
                break;
            case PendingSave.Completion:
                CompleteLevel();
                break;
            case PendingSave.GameOver:
                FinalizeGameOver();
                break;
            case PendingSave.HighScore:
                SubmitPendingHighScore();
                break;
            default:
                throw new InvalidOperationException("There is no progress save to retry.");
        }
    }

    private void CompleteLevel()
    {
        var completedScore = checked(_state.Score + GameRules.LevelCompletionScore +
            (int)MathF.Floor(_state.LevelTimeRemaining) * GameRules.TimeBonusPerSecond +
            _state.Lives * GameRules.LifeEfficiencyBonus);
        var nextCheckpoint = new RunCheckpoint(checked(_state.LevelNumber + 1), checked(_state.Lives + 1),
            completedScore);
        try
        {
            _completedLevels = _progressRepository.RecordCompletedLevel(_state.LevelNumber, nextCheckpoint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _pendingSave = PendingSave.Completion;
            ReportProgressError(exception);
            return;
        }
        _checkpoint = nextCheckpoint;
        _pendingSave = PendingSave.None;
        _state.ProgressError = null;
        _state.ProgressConflict = false;
        _state.Score = completedScore;
        _levelStartScore = completedScore;
        _state.Lives++;
        _state.Won = true;
    }

    private void FinalizeGameOver()
    {
        if (!_gameOverPersisted)
        {
            if (_pendingHighScore is null && !_allowCheatLevels && _highScoreRepository is not null &&
                !string.IsNullOrEmpty(_playerName) && _state.Score > 0)
                _pendingHighScore = new HighScoreEntry(
                    _playerName, _state.Score, _state.LevelNumber, Guid.NewGuid().ToString("N"));
            try
            {
                // Save the pending score with game over so a failed leaderboard write can be retried.
                _progressRepository.SaveGameOver(_pendingHighScore);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _pendingSave = PendingSave.GameOver;
                ReportProgressError(exception);
                return;
            }
            _checkpoint = null;
            _gameOverPersisted = true;
            _pendingSave = PendingSave.None;
            _state.ProgressError = null;
            _state.ProgressConflict = false;
        }

        if (_pendingHighScore is not null)
            SubmitPendingHighScore();
    }

    public void RefreshHighScores()
    {
        if (_highScoreRepository is null)
        {
            _state.HighScores = Array.Empty<HighScoreEntry>();
            _state.HighScoreError = "High scores are unavailable.";
            return;
        }

        try
        {
            _state.HighScores = _highScoreRepository.LoadHighScores();
            _state.HighScoreError = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _state.HighScoreError = exception.Message;
            Console.Error.WriteLine($"Unable to load high scores: {exception.Message}");
        }
    }

    private void SubmitPendingHighScore()
    {
        if (_pendingHighScore is null)
            return;

        try
        {
            if (_highScoreRepository is null)
                throw new IOException("High-score storage is unavailable.");
            _highScoreRepository.RecordHighScore(_pendingHighScore);
            _progressRepository.ClearPendingHighScore(_pendingHighScore.RunId);
            _pendingHighScore = null;
            _gameOverPersisted = false;
            _pendingSave = PendingSave.None;
            _state.ProgressError = null;
            _state.ProgressConflict = false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _pendingSave = PendingSave.HighScore;
            _state.ProgressError = exception.Message;
            _state.ProgressConflict = exception is ProgressConflictException;
            Console.Error.WriteLine($"Unable to complete high-score submission: {exception.Message}");
        }
    }

    private void SaveCheckpoint(RunCheckpoint? checkpoint)
    {
        try
        {
            _progressRepository.SaveCheckpoint(checkpoint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _pendingSave = PendingSave.Checkpoint;
            _pendingCheckpoint = checkpoint;
            ReportProgressError(exception);
            return;
        }
        _checkpoint = checkpoint;
        _pendingSave = PendingSave.None;
        _pendingCheckpoint = null;
        _state.ProgressError = null;
        _state.ProgressConflict = false;
    }

    private void ReportProgressError(Exception exception)
    {
        _state.ProgressError = exception.Message;
        _state.ProgressConflict = exception is ProgressConflictException;
        Console.Error.WriteLine($"Unable to save level progress: {exception.Message}");
    }

    private void ResetLevel()
    {
        _state.Intel = 0;
        _state.ActiveRespawnPoint = null;
        _state.PlayerX = _playerStart.X;
        _state.FloorPosition = _playerStart.Floor;
        foreach (var car in _state.Elevators)
            car.FloorPosition = car.StartFloor;
        _state.JumpHeight = 0f;
        _jumpVelocity = 0f;
        _shotCooldown = 0f;
        _state.Invulnerability = 0f;
        _state.Facing = 1;
        _state.Moving = false;
        _state.Crouching = false;
        _state.IsOnEscalator = false;
        _state.IsOnElevatorRoof = false;
        _state.PlayerRoofElevator = null;
        _playerFallingElevator = null;
        _state.IsFallingInElevatorShaft = false;
        _shaftFallVelocity = 0f;
        _playerEscalator = null;
        _escalatorProgress = 0f;
        _escalatorDirection = 0;
        _state.AnimationTime = 0f;
        _state.IntroElapsed = _playerStart.ParachuteArrival ? 0f : GameRules.IntroDuration;
        _state.LastPlayerShotAt = null;
        _state.ShotsFiredThisUpdate = 0;
        _state.EnemiesDefeatedThisUpdate = 0;
        _state.IntelCollectedThisUpdate = 0;
        _state.HighScoreError = null;
        _state.Won = false;
        _state.Lost = false;
        _state.GameOverReason = null;
        _state.GetawayElapsed = null;
        _state.GetawayStartedThisUpdate = false;
        _state.ProgressError = null;
        _state.ProgressConflict = false;
        _pendingSave = PendingSave.None;
        _pendingCheckpoint = null;
        _state.MutableShots.Clear();
        foreach (var transport in _transports.Values)
            transport.Reset();
        foreach (var door in _state.Doors)
            door.Collected = false;
        foreach (var point in _state.SpawnPoints)
            point.Closed = false;
        foreach (var light in _state.Lights)
        {
            light.Broken = false;
            light.Flash = 0f;
            light.Falling = false;
            light.FallHeight = GameRules.LightHeight;
            light.FallVelocity = 0f;
        }
        foreach (var enemy in _state.Enemies)
            RestoreEnemy(enemy);
    }
}
