using UnityEngine;

namespace SnookerUnity
{
    /// <summary>
    /// Starts the game automatically when you press Play in Unity. Nothing needs to be
    /// added to the scene by hand: this creates the game object, and the game object
    /// builds the table, the balls, the camera and the on-screen controls.
    /// </summary>
    public static class SnookerBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartGame()
        {
            if (GameController.Instance != null) return;
            var game = new GameObject("Snooker Game");
            game.AddComponent<GameController>();
        }
    }
}
