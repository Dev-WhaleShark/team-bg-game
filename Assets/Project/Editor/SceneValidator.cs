using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using whaleshark.Config;
using whaleshark.Core;
using whaleshark.Gameplay;
using Object = UnityEngine.Object;

namespace whaleshark.Editor
{
    public static class SceneValidator
    {
        [MenuItem("Tools/WhaleShark/Validate Active Scene")]
        static void ValidateActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            int count = Validate(scene, (message, target) => Debug.LogWarning(message, target));
            Debug.Log($"[WhaleShark] {scene.name} 씬 검사 완료. 확인할 항목 {count}개.");
        }

        public static int Validate(Scene scene, Action<string, Object> report)
        {
            int count = 0;

            void Warn(string message, Object target)
            {
                count++;
                report?.Invoke($"[{scene.name}] {target.name} — {message}", target);
            }

            var components = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Component>(true)).ToArray();

            foreach (var node in components.OfType<Transform>())
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);
                if (missing > 0)
                    Warn($"연결이 끊긴 스크립트가 {missing}개 있습니다.", node.gameObject);
            }

            var managers = components.Where(c => c is GameManager || c is InputManager || c is SceneLoader);
            foreach (var group in managers.GroupBy(c => c.GetType()))
            {
                foreach (var duplicate in group.Skip(1))
                    Warn($"{group.Key.Name} 컴포넌트가 한 씬에 둘 이상 있습니다.", duplicate);
            }

            foreach (var manager in components.OfType<InputManager>())
            {
                var actions = manager.inputActions != null ? manager.inputActions : InputSystem.actions;
                if (actions == null)
                {
                    Warn("Input Actions와 프로젝트 기본 입력 설정이 모두 비어 있습니다.", manager);
                    continue;
                }

                foreach (string path in new[] { "Player/Move", "Player/Jump", "Player/Interact", "UI/Cancel" })
                {
                    if (actions.FindAction(path) == null)
                        Warn($"입력 액션 {path}을 찾을 수 없습니다.", manager);
                }
            }

            void CheckGround(Component player, MoveConfig config, bool hasGround)
            {
                if (config == null)
                    Warn("MoveConfig를 지정하세요.", player);
                else if (config.groundMask.value == 0 || !hasGround)
                    Warn("현재 씬에 Ground Mask와 일치하는 바닥 후보가 없습니다. 레이어와 트리거 설정을 확인하세요.", player);
            }

            foreach (var player in components.OfType<PlayerController2D>())
            {
                var body = player.GetComponent<Rigidbody2D>();
                CheckGround(player, player.config, player.config != null && components.OfType<Collider2D>().Any(c =>
                    !c.isTrigger && c.attachedRigidbody != body && (player.config.groundMask & (1 << c.gameObject.layer)) != 0));
            }

            foreach (var player in components.OfType<PlayerController3D>())
            {
                var body = player.GetComponent<Rigidbody>();
                CheckGround(player, player.config, player.config != null && components.OfType<Collider>().Any(c =>
                    !c.isTrigger && c.attachedRigidbody != body && (player.config.groundMask & (1 << c.gameObject.layer)) != 0));
            }

            foreach (var pool in components.OfType<SimplePool>())
            {
                using var serialized = new SerializedObject(pool);
                if (serialized.FindProperty("prefab").objectReferenceValue == null)
                    Warn("풀에서 생성할 프리팹을 지정하세요.", pool);
            }

            return count;
        }
    }
}
