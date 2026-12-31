namespace ElevatorAction.Business;

internal sealed class TransportController(GameState state, ElevatorCar car)
{
    private const float ShaftHalfWidth = 25f;
    private const float StopTolerance = 0.001f;
    private const float IdleStartDelay = 6f;
    private const float IdleStopDuration = 4f;
    private const float IdleSpeed = 1f;
    private Enemy? _guard;
    private long _nextWaitingOrder;
    private float _idlePauseRemaining = IdleStartDelay;
    private int _idleDirection = car.StartFloor > car.BottomFloor ? -1 : 1;
    private int? _idleDestination;
    // Calls remain queued until served, even if the player leaves the calling floor.
    private readonly Queue<int> _playerCalls = new();

    public void MoveGuard(Enemy enemy, float delta)
    {
        switch (enemy.Navigation)
        {
            case EnemyNavigation.Patrol:
                var previousX = enemy.X;
                if (enemy.X < enemy.Left)
                    MoveGuardTowards(enemy, enemy.Left, delta);
                else if (enemy.X > enemy.Right)
                    MoveGuardTowards(enemy, enemy.Right, delta);
                else
                {
                    var attemptedX = enemy.X + enemy.Direction * enemy.Speed * delta;
                    if (attemptedX < enemy.Left || attemptedX > enemy.Right)
                        enemy.Direction *= -1;
                    attemptedX = Math.Clamp(attemptedX, enemy.Left, enemy.Right);
                    enemy.X = state.LimitWallMovement(enemy.FloorPosition, enemy.X, attemptedX);
                    if (enemy.X != attemptedX)
                        enemy.Direction = Math.Sign(previousX - attemptedX);
                }
                if (enemy.CanUseElevator)
                {
                    enemy.PatrolRemaining -= delta;
                    if (enemy.PatrolRemaining <= 0f)
                    {
                        if (enemy.Floor == 0)
                            enemy.FloorDirection = 1;
                        else if (enemy.Floor == state.FloorCount - 1)
                            enemy.FloorDirection = -1;
                        enemy.DestinationFloor = enemy.Floor + enemy.FloorDirection;
                        var lowerFloor = Math.Min(enemy.Floor, enemy.DestinationFloor);
                        var escalator = state.Escalators
                            .Where(item => item.LowerFloor == lowerFloor &&
                                !state.WallSeparates(enemy.FloorPosition, enemy.X,
                                    enemy.FloorDirection > 0 ? item.LowerX : item.UpperX))
                            .MinBy(item => Math.Abs(enemy.X - (enemy.FloorDirection > 0 ? item.LowerX : item.UpperX)));
                        if (escalator is not null &&
                            (enemy.EscalatorTripsSinceElevator < GameRules.EscalatorTripsPerElevatorTrip ||
                             enemy.DestinationFloor < car.BottomFloor || enemy.DestinationFloor > car.TopFloor ||
                             state.WallSeparates(enemy.FloorPosition, enemy.X, car.X)))
                        {
                            enemy.EscalatorTripsSinceElevator++;
                            enemy.TargetEscalator = escalator;
                            enemy.Navigation = EnemyNavigation.SeekingEscalator;
                        }
                        else if (enemy.DestinationFloor >= car.BottomFloor &&
                                 enemy.DestinationFloor <= car.TopFloor &&
                                 !state.WallSeparates(enemy.FloorPosition, enemy.X, car.X))
                        {
                            enemy.EscalatorTripsSinceElevator = 0;
                            enemy.ExitDirection = enemy.X < car.X ? 1 : -1;
                            enemy.TargetElevator = car;
                            enemy.Navigation = EnemyNavigation.SeekingElevator;
                        }
                        else
                        {
                            enemy.FloorDirection *= -1;
                            enemy.PatrolRemaining = 2.5f;
                        }
                    }
                }
                break;

            case EnemyNavigation.SeekingEscalator:
                var seekingEscalator = enemy.TargetEscalator
                    ?? throw new InvalidOperationException("A seeking guard must have an escalator.");
                var targetX = enemy.FloorDirection > 0 ? seekingEscalator.LowerX : seekingEscalator.UpperX;
                MoveGuardTowards(enemy, targetX, delta);
                if (Math.Abs(enemy.X - targetX) < StopTolerance)
                {
                    enemy.EscalatorProgress = enemy.FloorDirection > 0 ? 0f : 1f;
                    enemy.Navigation = EnemyNavigation.RidingEscalator;
                }
                break;

            case EnemyNavigation.RidingEscalator:
                var ridingEscalator = enemy.TargetEscalator
                    ?? throw new InvalidOperationException("A riding guard must have an escalator.");
                enemy.EscalatorProgress = Math.Clamp(
                    enemy.EscalatorProgress + enemy.FloorDirection * GameRules.EscalatorSpeed * delta, 0f, 1f);
                var nextX = ridingEscalator.XAt(enemy.EscalatorProgress);
                if (nextX != enemy.X)
                    enemy.Direction = enemy.Facing = Math.Sign(nextX - enemy.X);
                enemy.X = nextX;
                enemy.FloorPosition = ridingEscalator.LowerFloor + enemy.EscalatorProgress;
                if ((enemy.FloorDirection > 0 && enemy.EscalatorProgress == 1f) ||
                    (enemy.FloorDirection < 0 && enemy.EscalatorProgress == 0f))
                {
                    enemy.Navigation = EnemyNavigation.Patrol;
                    enemy.PatrolRemaining = 2.5f + enemy.Floor * 0.4f;
                    enemy.TargetEscalator = null;
                }
                break;

            case EnemyNavigation.SeekingElevator:
                var waitingX = car.X - enemy.ExitDirection * 29f;
                MoveGuardTowards(enemy, waitingX, delta);
                if (Math.Abs(enemy.X - waitingX) < StopTolerance)
                {
                    enemy.Navigation = EnemyNavigation.WaitingForElevator;
                    enemy.WaitingOrder = _nextWaitingOrder++;
                }
                break;

            case EnemyNavigation.Boarding:
                if (Math.Abs(car.FloorPosition - enemy.FloorPosition) > StopTolerance)
                {
                    enemy.Navigation = EnemyNavigation.SeekingElevator;
                    break;
                }
                MoveGuardTowards(enemy, car.X, delta);
                if (Math.Abs(enemy.X - car.X) < StopTolerance)
                    enemy.Navigation = EnemyNavigation.Riding;
                break;

            case EnemyNavigation.Exiting:
                var exitX = car.X + enemy.ExitDirection * 36f;
                MoveGuardTowards(enemy, exitX, delta);
                if (Math.Abs(enemy.X - exitX) < StopTolerance)
                {
                    enemy.Navigation = EnemyNavigation.Patrol;
                    enemy.Direction = enemy.ExitDirection;
                    enemy.PatrolRemaining = 2.5f + enemy.Floor * 0.4f;
                    enemy.TargetElevator = null;
                }
                break;
        }
    }

    public void Update(GameInput input, bool playerAirborne, float delta)
    {
        if (_guard is not null &&
            (_guard.Defeated || _guard.Navigation == EnemyNavigation.Patrol ||
             _guard.Navigation == EnemyNavigation.SeekingElevator))
        {
            if (_guard.Defeated)
                _guard.Navigation = EnemyNavigation.Patrol;
            _guard = null;
        }

        _guard ??= state.Enemies
            .Where(enemy => !enemy.Defeated &&
                            enemy.Navigation == EnemyNavigation.WaitingForElevator &&
                            ReferenceEquals(enemy.TargetElevator, car) &&
                            enemy.Floor >= car.BottomFloor && enemy.Floor <= car.TopFloor)
            .OrderBy(enemy => enemy.WaitingOrder)
            .FirstOrDefault();

        var inShaft = Math.Abs(state.PlayerX - car.X) < ShaftHalfWidth;
        var alignedWithPlayer = Math.Abs(car.FloorPosition - state.FloorPosition) < StopTolerance;
        var playerAtCarFloor = Math.Abs(state.FloorPosition - MathF.Round(state.FloorPosition)) < StopTolerance &&
                               Math.Abs(car.FloorPosition - state.FloorPosition) < StopTolerance;
        var playerOnRoof = state.IsOnElevatorRoof && ReferenceEquals(state.PlayerRoofElevator, car);
        var playerOnCar = inShaft && alignedWithPlayer && !playerAirborne && !state.IsOnElevatorRoof;
        var atCallButton = Math.Abs(state.PlayerX - car.X) < GameRules.ElevatorCallRadius &&
                           Math.Abs(state.FloorPosition - MathF.Round(state.FloorPosition)) < StopTolerance &&
                           state.FloorPosition >= car.BottomFloor && state.FloorPosition <= car.TopFloor &&
                           !state.IsOnEscalator && !state.IsOnElevatorRoof && !playerAirborne;
        var direction = (input.Up ? 1 : 0) - (input.Down ? 1 : 0);
        var previousFloor = car.FloorPosition;
        var guardWasExiting = _guard?.Navigation == EnemyNavigation.Exiting;

        if (atCallButton && direction != 0 && !playerOnCar && !playerOnRoof)
        {
            var calledFloor = (int)MathF.Round(state.FloorPosition);
            if (Math.Abs(car.FloorPosition - calledFloor) >= StopTolerance &&
                !_playerCalls.Contains(calledFloor))
                _playerCalls.Enqueue(calledFloor);
        }

        if (inShaft && alignedWithPlayer && playerAirborne)
        {
            PauseIdleMovement();
            return;
        }

        if (playerOnCar || playerOnRoof)
        {
            PauseIdleMovement();
            if (direction == 0 && _guard?.Navigation == EnemyNavigation.WaitingForElevator &&
                Math.Abs(previousFloor - _guard.FloorPosition) < StopTolerance)
                _guard.Navigation = EnemyNavigation.Boarding;
            car.FloorPosition = direction == 0
                ? playerOnRoof ? previousFloor :
                    MoveTowards(previousFloor, MathF.Round(previousFloor), GameRules.ElevatorSpeed * delta)
                : Math.Clamp(previousFloor + direction * GameRules.ElevatorSpeed * delta, car.BottomFloor, car.TopFloor);
        }
        else if (_playerCalls.TryPeek(out var calledFloor))
        {
            PauseIdleMovement();
            car.FloorPosition = MoveTowards(previousFloor, calledFloor, GameRules.ElevatorSpeed * delta);
            if (Math.Abs(car.FloorPosition - calledFloor) < StopTolerance)
                _playerCalls.Dequeue();
        }
        else if (_guard is not null)
        {
            PauseIdleMovement();
            if (_guard.Navigation == EnemyNavigation.WaitingForElevator)
            {
                car.FloorPosition = MoveTowards(
                    previousFloor, _guard.FloorPosition, GameRules.ElevatorSpeed * delta);
                if (Math.Abs(car.FloorPosition - _guard.FloorPosition) < StopTolerance)
                    _guard.Navigation = EnemyNavigation.Boarding;
            }
            else if (_guard.IsRidingElevator)
            {
                car.FloorPosition = MoveTowards(
                    previousFloor, _guard.DestinationFloor, GameRules.ElevatorSpeed * delta);
                if (Math.Abs(car.FloorPosition - _guard.DestinationFloor) < StopTolerance)
                    _guard.Navigation = EnemyNavigation.Exiting;
            }
        }
        else if (state.Enemies.Any(enemy => !enemy.Defeated && enemy.IsOnElevatorRoof &&
                                            ReferenceEquals(enemy.RoofElevator, car)))
        {
            PauseIdleMovement();
            var roofOffset = GameRules.ElevatorRoofHeight / GameRules.FloorSpacing;
            var nextFloor = Math.Clamp(MathF.Ceiling(previousFloor + roofOffset - StopTolerance),
                car.BottomFloor, car.TopFloor);
            car.FloorPosition = MoveTowards(previousFloor,
                Math.Clamp(nextFloor - roofOffset, car.BottomFloor, car.TopFloor),
                GameRules.ElevatorSpeed * delta);
        }
        else if (atCallButton || inShaft && playerAirborne || playerAtCarFloor)
            PauseIdleMovement();
        else
            UpdateIdleMovement(previousFloor, delta);

        if (_guard is not null && _guard.Navigation == EnemyNavigation.Boarding &&
            Math.Abs(car.FloorPosition - _guard.FloorPosition) >= StopTolerance)
        {
            if (Math.Abs(_guard.X - car.X) < ShaftHalfWidth)
                _guard.Navigation = EnemyNavigation.Riding;
            else
                _guard.Navigation = EnemyNavigation.SeekingElevator;
        }

        if (_guard is not null && guardWasExiting &&
            Math.Abs(car.FloorPosition - previousFloor) >= StopTolerance)
        {
            if (Math.Abs(_guard.X - car.X) < ShaftHalfWidth)
                _guard.Navigation = EnemyNavigation.Riding;
            else
                _guard = null;
        }

        if (playerOnCar)
            state.FloorPosition = car.FloorPosition;
        else if (playerOnRoof)
            state.FloorPosition = car.FloorPosition + GameRules.ElevatorRoofHeight / GameRules.FloorSpacing;
        if (_guard is not null && (_guard.IsRidingElevator || _guard.Navigation == EnemyNavigation.Exiting))
            _guard.FloorPosition = car.FloorPosition;
    }

    public void Reset()
    {
        _guard = null;
        _nextWaitingOrder = 0;
        _idlePauseRemaining = IdleStartDelay;
        _idleDirection = car.StartFloor > car.BottomFloor ? -1 : 1;
        _idleDestination = null;
        _playerCalls.Clear();
    }

    public void Release(Enemy enemy)
    {
        if (ReferenceEquals(_guard, enemy))
            _guard = null;
    }

    private void MoveGuardTowards(Enemy enemy, float target, float delta)
    {
        var distance = target - enemy.X;
        if (Math.Abs(distance) > StopTolerance)
        {
            enemy.Direction = Math.Sign(distance);
            enemy.Facing = Math.Sign(distance);
            enemy.X = state.LimitWallMovement(enemy.FloorPosition, enemy.X,
                MoveTowards(enemy.X, target, enemy.Speed * delta));
        }
    }

    private void UpdateIdleMovement(float previousFloor, float delta)
    {
        if (car.BottomFloor == car.TopFloor ||
            state.FloorPosition < car.BottomFloor || state.FloorPosition > car.TopFloor)
            return;

        if (_idleDestination is not int destination)
        {
            _idlePauseRemaining -= delta;
            if (_idlePauseRemaining > 0f)
                return;

            var currentFloor = (int)MathF.Round(previousFloor);
            var nextFloor = currentFloor + _idleDirection;
            if (nextFloor < car.BottomFloor || nextFloor > car.TopFloor)
            {
                _idleDirection *= -1;
                nextFloor = currentFloor + _idleDirection;
            }
            if (nextFloor < car.BottomFloor || nextFloor > car.TopFloor)
                return;

            destination = nextFloor;
            _idleDestination = destination;
        }

        car.FloorPosition = MoveTowards(previousFloor, destination, IdleSpeed * delta);
        if (Math.Abs(car.FloorPosition - destination) < StopTolerance)
        {
            car.FloorPosition = destination;
            _idleDestination = null;
            _idlePauseRemaining = IdleStopDuration;
        }
    }

    private void PauseIdleMovement()
    {
        _idleDestination = null;
        _idlePauseRemaining = IdleStopDuration;
    }

    private static float MoveTowards(float current, float target, float maxDistance) =>
        current + Math.Clamp(target - current, -maxDistance, maxDistance);
}
