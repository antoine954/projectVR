using System;

public static class GameEvents
{
    public static Action<int> OnPinsSettled;

    // Raised by BowlingGame when the ball should go back to the player for the next roll.
    public static Action OnBallReturn;

    // Raised by TestBall when a VR hand picks the ball up (position of the ball). GameAudio plays the grab sound.
    public static Action<UnityEngine.Vector3> OnBallGrabbed;
}
