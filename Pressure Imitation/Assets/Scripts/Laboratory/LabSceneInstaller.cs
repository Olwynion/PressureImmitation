namespace Laboratory
{
    using IKCSU260.Menu;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public static class LabSceneInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var menu in Object.FindObjectsOfType<MenuSystem>(true))
            {
                if (menu.gameObject.scene != scene) continue;
                if (menu.CurrentNode == null) menu.Initialize();
                LabWorkbench.Ensure(menu);
            }
        }
    }
}
