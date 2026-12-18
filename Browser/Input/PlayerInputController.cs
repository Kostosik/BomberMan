using Engine.Input;
using GameProject.Browser.Networking;
using GameProject.Game.Players;

namespace GameProject.Browser.Input;

internal sealed class PlayerInputController
{
    private readonly IInput _input;
    private readonly BomberManBrowserNetworkClient _networkClient;
    private readonly PlayerInputActions _actions;

    private PlayerDirection _lastDirection;

    public PlayerInputController(
        IInput input,
        BomberManBrowserNetworkClient networkClient,
        PlayerInputActions actions)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(networkClient);
        ArgumentNullException.ThrowIfNull(actions);

        _input = input;
        _networkClient = networkClient;
        _actions = actions;
    }

    public void Update()
    {
        // Сначала отправляем новое направление.
        // Если E нажата одновременно с WASD, сервер должен
        // получить новое направление до команды броска.
        var direction = _actions.ReadDirection(
            _input,
            _lastDirection);

        if (direction != _lastDirection)
        {
            _networkClient.SendDirection(direction);
            _lastDirection = direction;
        }

        if (_input.IsPressed(_actions.PlaceBomb))
            _networkClient.SendPlaceBomb();

        if (_input.IsPressed(_actions.ThrowBomb))
            _networkClient.SendThrowBomb();
    }
}