using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Megaton.EditorTools
{
    /// <summary>
    /// 저장되지 않은 빈 씬(Untitled)에서 ▶ Play를 누르면 메가톤 게임 씬으로 시작한다.
    /// 다른 씬이나 Unity 테스트 러너의 시작 씬(InitTestScene)은 건드리지 않는다.
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromMegatonScene
    {
        static PlayFromMegatonScene()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // 예전 버전이 영구 설정해 둔 값 제거
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorSceneManager.playModeStartScene = null; };
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                var active = SceneManager.GetActiveScene();
                bool untitled = string.IsNullOrEmpty(active.path) && !active.name.StartsWith("InitTestScene");
                EditorSceneManager.playModeStartScene = untitled
                    ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MegatonBuilder.ScenePath)
                    : null;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorSceneManager.playModeStartScene = null;
            }
        }
    }
}
