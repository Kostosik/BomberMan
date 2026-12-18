namespace GameProject.Game.Match;

public readonly record struct MatchResult
{
    public MatchOutcome Outcome { get; }
    public int? WinnerPlayerId { get; }

    public MatchResult(
        MatchOutcome outcome,
        int? winnerPlayerId)
    {
        if (outcome == MatchOutcome.Victory &&
            (!winnerPlayerId.HasValue || winnerPlayerId.Value <= 0))
        {
            throw new ArgumentException(
                "Victory requires a valid winner.");
        }

        if (outcome == MatchOutcome.Draw && winnerPlayerId.HasValue)
        {
            throw new ArgumentException(
                "Draw cannot have a winner.");
        }

        if (outcome is not (MatchOutcome.Draw or MatchOutcome.Victory))
            throw new ArgumentOutOfRangeException(nameof(outcome));

        Outcome = outcome;
        WinnerPlayerId = winnerPlayerId;
    }

    public static MatchResult Victory(int winnerPlayerId) =>
        new(MatchOutcome.Victory, winnerPlayerId);

    public static MatchResult Draw() =>
        new(MatchOutcome.Draw, null);
}