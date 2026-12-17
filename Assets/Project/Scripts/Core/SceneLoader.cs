using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting.APIUpdating;

namespace whaleshark.Core
{
    [MovedFrom(true, sourceNamespace: "WhaleShark.Core", sourceClassName: "sceneLoader")]
    public class SceneLoader : Singleton<SceneLoader>
    {
        [SerializeField] BuildScene targetScene;

        static AsyncOperation operation;
        Action<float> progress;

        [ShowInInspector, ReadOnly]
        public bool IsLoading => operation != null;

        [Button("선택한 씬 로드"), DisableInEditorMode]
        public void LoadSelected() => Load(targetScene.Path);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLoad() => operation = null;

        public static void Load(string sceneName, Action<float> onProgress = null)
        {
            if (!TryLoad(sceneName, onProgress))
                Debug.LogWarning($"씬을 로드할 수 없습니다. 빌드 목록과 진행 중인 로드를 확인하세요. ({sceneName})");
        }

        public static bool TryLoad(string sceneName, Action<float> onProgress = null)
        {
            if (!Application.isPlaying || operation != null || string.IsNullOrWhiteSpace(sceneName) ||
                !Application.CanStreamedLevelBeLoaded(sceneName))
                return false;

            var loader = Instance;
            if (loader == null || !loader.isActiveAndEnabled)
                return false;

            // 로더가 사라져도 Unity의 요청은 계속된다. 실제 완료 전에는 다음 요청을 막는다.
            operation = SceneManager.LoadSceneAsync(sceneName);
            if (operation == null) return false;

            loader.progress = onProgress;
            operation.completed += loader.OnLoadCompleted;
            return true;
        }

        void Update()
        {
            if (progress != null && operation != null && !operation.isDone)
                ReportProgress(operation.progress);
        }

        void OnLoadCompleted(AsyncOperation completed)
        {
            if (operation != completed) return;

            operation = null;
            ReportProgress(1f);
        }

        void ReportProgress(float value)
        {
            var callback = progress;
            if (callback == null) return;
            if (operation == null) progress = null;
            try
            {
                callback(value);
            }
            catch (Exception exception)
            {
                if (progress == callback) progress = null;
                Debug.LogException(exception, this);
            }
        }

        void OnDisable() => progress = null;
    }
}
