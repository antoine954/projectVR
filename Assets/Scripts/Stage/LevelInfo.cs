using UnityEngine;

// Sits on the root of each level prefab (made by Bowling > Export Level Prefabs).
// The root is the start of the track. LevelStage reads this to place the level and the player.
public class LevelInfo : MonoBehaviour
{
    public string levelName = "Level";
    [Tooltip("Height of the pin deck relative to the track start. Negative = the pins are lower than the start.")]
    public float deckHeight = 0f;
    [Tooltip("Where the ball waits before the throw, relative to the track start.")]
    public Vector3 ballStart = new Vector3(0f, 0.11f, 0.5f);
    [Tooltip("Default test-ball settings for this level.")]
    public float ballOffset = 0f;
    public float ballAngle = 0f;
    public float ballSpeed = 5f;

    public PinRack Rack => GetComponentInChildren<PinRack>(true);
}
