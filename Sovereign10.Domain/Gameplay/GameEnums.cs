namespace Sovereign10.Domain.Gameplay;

public enum PlayerKind
{
    Human,
    Npc
}

public enum GameStatus
{
    InProgress,
    Won,
    Lost
}

public enum TurnPhase
{
    Reinforce,
    Main,
    Attacking,
    AfterAttack
}

public enum DiceOutcome
{
    AttackerWins,
    DefenderWins,
    Tie
}
