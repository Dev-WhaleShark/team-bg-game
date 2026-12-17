using System;
using System.Collections.Generic;
using System.Linq;
using Sirenix.OdinInspector;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#else
using UnityEngine.SceneManagement;
#endif

namespace whaleshark.Core
{
    /// <summary>같은 이름의 씬을 구분할 수 있도록 빌드 인덱스 대신 전체 경로를 저장한다.</summary>
    [Serializable, InlineProperty]
    public struct BuildScene
    {
        [SerializeField, HideLabel, ValueDropdown(nameof(GetPaths))]
        [ValidateInput(nameof(IsAvailable), "빌드에 포함된 씬을 선택하세요.")]
        string scenePath;

        public string Path => scenePath;

        public static bool IsAvailable(string path) =>
            !string.IsNullOrWhiteSpace(path) && GetPaths().Contains(path);

        public static IEnumerable<string> GetPaths()
        {
#if UNITY_EDITOR
            // Play 모드에서는 빌드에서 제외한 시작 씬도 SceneManager 목록에 추가된다.
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) != null)
                    yield return scene.path;
            }
#else
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (!string.IsNullOrEmpty(path))
                    yield return path;
            }
#endif
        }
    }
}
