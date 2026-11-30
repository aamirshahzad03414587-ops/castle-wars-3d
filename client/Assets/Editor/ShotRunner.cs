using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleWars.Client.EditorTools
{
    /// <summary>
    /// Batchmode entry: opens the boot scene and enters play mode. The runtime ShotDirector (enabled by the
    /// CW_SHOTS environment variable) plays the session, writes the PNGs and exits the editor.
    /// </summary>
    public static class ShotRunner
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
            Debug.Log("[shots] entering play mode");
            EditorApplication.EnterPlaymode();
        }
    }
}
