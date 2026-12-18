using Engine.Input;
using GameProject.Game.Players;

namespace GameProject.Browser.Input;

public sealed class PlayerInputActions
{
    public InputAction Up { get; }
    public InputAction Down { get; }
    public InputAction Left { get; }
    public InputAction Right { get; }
    public InputAction PlaceBomb { get; }
    public PlayerInputActions(
        int playerId,
        InputActionMap actionMap,
        string up,
        string down,
        string left,
        string right, string placeBomb)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        ArgumentNullException.ThrowIfNull(actionMap);

        Up = new InputAction($"Player{playerId}.MoveUp");
        Down = new InputAction($"Player{playerId}.MoveDown");
        Left = new InputAction($"Player{playerId}.MoveLeft");
        Right = new InputAction($"Player{playerId}.MoveRight");
        PlaceBomb = new InputAction($"Player{playerId}.PlaceBomb");

        actionMap.Bind(
            PlaceBomb,
            new InputBinding(placeBomb));
        actionMap.Bind(Up, new InputBinding(up));
        actionMap.Bind(Down, new InputBinding(down));
        actionMap.Bind(Left, new InputBinding(left));
        actionMap.Bind(Right, new InputBinding(right));
    }

    public PlayerDirection ReadDirection(
        IInput input,
        PlayerDirection current)
    {
        ArgumentNullException.ThrowIfNull(input);

        // Новое нажатие имеет приоритет над удерживаемым направлением.
        if (input.IsPressed(Up))
            return PlayerDirection.Up;

        if (input.IsPressed(Down))
            return PlayerDirection.Down;

        if (input.IsPressed(Left))
            return PlayerDirection.Left;

        if (input.IsPressed(Right))
            return PlayerDirection.Right;

        // Продолжаем выбранное направление, пока кнопка удерживается.
        if (IsDown(input, current))
            return current;

        // При отпускании текущей кнопки выбираем другую удерживаемую.
        if (input.IsDown(Up))
            return PlayerDirection.Up;

        if (input.IsDown(Down))
            return PlayerDirection.Down;

        if (input.IsDown(Left))
            return PlayerDirection.Left;

        if (input.IsDown(Right))
            return PlayerDirection.Right;

        return PlayerDirection.None;
    }

    private bool IsDown(
        IInput input,
        PlayerDirection direction)
    {
        return direction switch
        {
            PlayerDirection.Up => input.IsDown(Up),
            PlayerDirection.Down => input.IsDown(Down),
            PlayerDirection.Left => input.IsDown(Left),
            PlayerDirection.Right => input.IsDown(Right),
            _ => false
        };
    }
}