using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using whaleshark.Core;
using whaleshark.Gameplay;

namespace whaleshark.Tests
{
    public class FrameworkPlayTests
    {
        GameManager manager;
        GameObject host;
        float originalScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return new EnterPlayMode();
            originalScale = Time.timeScale;
            Time.timeScale = 0.35f;
            manager = new GameObject("Test Manager").AddComponent<GameManager>();
            host = new GameObject("Test Host");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying) yield break;
            Object.Destroy(host);
            if (manager != null) Object.Destroy(manager.gameObject);
            yield return null;
            Time.timeScale = originalScale;
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator DisabledSubscriberCannotReapplyPause()
        {
            manager.enabled = false;
            void DisableManager(bool paused) => manager.enabled = false;
            EventBus.PauseToggled += DisableManager;
            try
            {
                manager.enabled = true;
                EventBus.PublishPause(true);
                yield return null;
                Assert.IsFalse(manager.enabled);
                Assert.IsFalse(manager.isPaused);
                Assert.AreEqual(0.35f, Time.timeScale);
            }
            finally
            {
                EventBus.PauseToggled -= DisableManager;
            }
        }

        [UnityTest]
        public IEnumerator OnlyActiveOwnerHandlesPauseAndRestoresPreviousScale()
        {
            manager.SetPaused(true);
            var duplicate = host.AddComponent<GameManager>();
            Assert.IsFalse(duplicate.enabled);
            double deadline = EditorApplication.timeSinceStartup + 5;
            while (duplicate != null && EditorApplication.timeSinceStartup < deadline)
            {
                EditorApplication.QueuePlayerLoopUpdate();
                yield return null;
            }
            Assert.IsTrue(duplicate == null);
            Assert.IsTrue(host != null);
            Assert.AreSame(manager, GameManager.Instance);
            Assert.AreEqual(0f, Time.timeScale);

            manager.enabled = false;
            Assert.AreEqual(0.35f, Time.timeScale);
            EventBus.PublishPause(true);
            Assert.IsFalse(manager.isPaused);
            Assert.AreEqual(0.35f, Time.timeScale);

            manager.enabled = true;
            EventBus.PublishPause(true);
            Assert.IsTrue(manager.isPaused);
            Assert.AreEqual(0f, Time.timeScale);
            EventBus.PublishPause(false);
            Assert.AreEqual(0.35f, Time.timeScale);

            manager.TogglePause();
            Assert.AreEqual(0f, Time.timeScale);
            Object.Destroy(manager.gameObject);
            deadline = EditorApplication.timeSinceStartup + 5;
            while (manager != null && EditorApplication.timeSinceStartup < deadline)
            {
                EditorApplication.QueuePlayerLoopUpdate();
                yield return null;
            }
            Assert.IsTrue(manager == null);
            Assert.AreEqual(0.35f, Time.timeScale);
            var replacement = host.AddComponent<GameManager>();
            Assert.AreSame(replacement, GameManager.Instance);
            EventBus.PublishPause(true);
            Assert.IsTrue(replacement.isPaused);
            Assert.AreEqual(0f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator ReenabledInputReadsQuickTapsAndKeepsCancelWhenPlayerIsDisabled()
        {
            host.SetActive(false);
            var input = host.AddComponent<InputManager>();
            var source = ScriptableObject.CreateInstance<InputActionAsset>();
            Keyboard keyboard = null;
            int inputFrame = -1;
            int toggles = 0;
            bool jumpPressed = false;
            bool jumpHeld = false;
            bool interactPressed = false;
            bool blocked = false;

            void CountPause(bool paused) => toggles++;

            void TapKeys()
            {
                if (inputFrame >= 0 || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                inputFrame = Time.frameCount;
                InputState.Change(keyboard, new KeyboardState(Key.F8, Key.F9));
                InputState.Change(keyboard, new KeyboardState());
                jumpPressed = input.JumpPressed;
                jumpHeld = input.JumpHeld;
                interactPressed = input.InteractPressed;

                input.DisablePlayerInput();
                blocked = !input.JumpPressed && !input.InteractPressed;
                InputState.Change(keyboard, new KeyboardState(Key.F10));
                InputState.Change(keyboard, new KeyboardState());
            }

            try
            {
                keyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.SetDeviceUsage(keyboard, "FrameworkTest");
                const string path = "<Keyboard>{FrameworkTest}/";
                var player = source.AddActionMap("Player");
                var jump = player.AddAction("Jump", InputActionType.Button, path + "f8");
                var interact = player.AddAction("Interact", InputActionType.Button, path + "f9");
                var ui = source.AddActionMap("UI");
                ui.AddAction("Cancel", InputActionType.Button, path + "f10");
                source.Enable();
                input.inputActions = source;
                host.SetActive(true);
                input.enabled = false;
                Assert.IsTrue(jump.enabled && interact.enabled && ui.enabled);
                input.enabled = true;

                EventBus.PauseToggled += CountPause;
                InputSystem.onAfterUpdate += TapKeys;
                double deadline = EditorApplication.timeSinceStartup + 5;
                while (EditorApplication.timeSinceStartup < deadline && (inputFrame < 0 || Time.frameCount <= inputFrame + 1))
                {
                    EditorApplication.QueuePlayerLoopUpdate();
                    yield return null;
                }

                Assert.GreaterOrEqual(inputFrame, 0);
                Assert.Greater(Time.frameCount, inputFrame + 1);
                Assert.IsTrue(jumpPressed);
                Assert.IsFalse(jumpHeld);
                Assert.IsTrue(interactPressed);
                Assert.IsTrue(blocked);
                Assert.IsTrue(jump.enabled && interact.enabled && ui.enabled);
                Assert.AreEqual(1, toggles);
                Assert.IsTrue(manager.isPaused);
            }
            finally
            {
                InputSystem.onAfterUpdate -= TapKeys;
                EventBus.PauseToggled -= CountPause;
                if (host != null) host.SetActive(false);
                source.Disable();
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                Object.Destroy(source);
            }
        }
    }
}
