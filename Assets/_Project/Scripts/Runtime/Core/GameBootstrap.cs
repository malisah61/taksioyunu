using UnityEngine;

namespace Taksi
{
    /// <summary>Hangi sahne açılırsa açılsın oyunu kurar (sahne/prefab bağımlılığı yok).</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindAnyObjectByType<GameManager>() != null) return;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) Object.Destroy(cam.gameObject);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) Object.Destroy(l.gameObject);
            var root = new GameObject("TaksiOyunu");
            root.AddComponent<GameManager>();
        }
    }
}
