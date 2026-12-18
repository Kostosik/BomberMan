namespace GameProject.Game.Bombs;

public struct BombPlacementRequestComponent
{
    public bool IsPending { get; private set; }

    public void Request()
    {
        IsPending = true;
    }

    public void Consume()
    {
        IsPending = false;
    }
}