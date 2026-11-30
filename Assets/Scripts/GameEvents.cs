using System;

public static class GameEvents
{
    public static Action<int> OnPinsSettled;

    // Raised by BowlingGame when the ball should go back to the player for the next roll.
    public static Action OnBallReturn;
}
