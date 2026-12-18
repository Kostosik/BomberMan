using Engine.Core.Simulations;
using Engine.Input;
using Engine.Simulations;
using GameProject.Game.Bombs;
using GameProject.Game.Players;

namespace GameProject.Browser.Input;

public sealed class PlayerInputController
{
    private readonly int _playerId;
    private readonly IInput _input;
    private readonly Simulation _simulation;
    private readonly PlayerInputActions _actions;

    private PlayerDirection _lastDirection;

    public PlayerInputController(
        int playerId,
        IInput input,
        Simulation simulation,
        PlayerInputActions actions)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(actions);

        _playerId = playerId;
        _input = input;
        _simulation = simulation;
        _actions = actions;
    }

    public void Update()
    {
        if (_input.IsPressed(_actions.PlaceBomb))
        {
            _simulation.Submit(
                new PlaceBombCommand(_playerId));
        }

        var direction = _actions.ReadDirection(
            _input,
            _lastDirection);

        if (direction == _lastDirection)
            return;

        _simulation.Submit(
            new MovePlayerCommand(
                _playerId,
                direction));

        _lastDirection = direction;
    }
}