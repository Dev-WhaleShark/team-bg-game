using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Scripting.APIUpdating;
using whaleshark.Gameplay;

namespace whaleshark.Core
{
    [MovedFrom("WhaleShark.Core")]
    [DefaultExecutionOrder(-100)]
    public class InputManager : Singleton<InputManager>
    {
        [Tooltip("비워 두면 프로젝트 기본 Input Actions를 사용합니다.")]
        public InputActionAsset inputActions;

        InputActionAsset runtimeActions;
        InputActionMap playerActionMap;
        InputActionMap uiActionMap;
        InputAction moveAction;
        InputAction jumpAction;
        InputAction interactAction;
        InputAction cancelAction;
        bool playerEnabled = true;
        bool uiEnabled = true;

        public Vector2 MoveInput => CanReadPlayer && moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        public bool JumpPressed => CanReadPlayer && jumpAction?.WasPerformedThisFrame() == true;
        public bool JumpHeld => CanReadPlayer && jumpAction?.IsPressed() == true;
        public bool InteractPressed => CanReadPlayer && interactAction?.WasPerformedThisFrame() == true;

        public bool CanReadPlayer => isActiveAndEnabled && playerEnabled && Time.timeScale > 0f;

        void OnEnable()
        {
            if (!IsInstance) return;

            if (runtimeActions == null)
            {
                var source = inputActions != null ? inputActions : InputSystem.actions;
                if (source == null)
                {
                    Debug.LogError("Input Actions가 지정되지 않았습니다.", this);
                    enabled = false;
                    return;
                }

                // 공유 에셋을 사용하는 EventSystem이나 다른 플레이어의 입력을 끄지 않는다.
                runtimeActions = Instantiate(source);
                playerActionMap = runtimeActions.FindActionMap("Player");
                uiActionMap = runtimeActions.FindActionMap("UI");
                moveAction = playerActionMap?.FindAction("Move");
                jumpAction = playerActionMap?.FindAction("Jump");
                interactAction = playerActionMap?.FindAction("Interact");
                cancelAction = uiActionMap?.FindAction("Cancel");
            }

            if (playerEnabled) playerActionMap?.Enable();
            if (uiEnabled) uiActionMap?.Enable();
        }

        void Update()
        {
            if (uiEnabled && cancelAction?.WasPerformedThisFrame() == true)
            {
                var manager = GameManager.Instance;
                if (manager != null) manager.TogglePause();
            }
        }

        public void EnablePlayerInput()
        {
            playerEnabled = true;
            if (isActiveAndEnabled) playerActionMap?.Enable();
            EnableUIInput();
        }

        public void DisablePlayerInput()
        {
            playerEnabled = false;
            playerActionMap?.Disable();
        }

        public void EnableUIInput()
        {
            uiEnabled = true;
            if (isActiveAndEnabled) uiActionMap?.Enable();
        }

        public void DisableUIInput()
        {
            uiEnabled = false;
            uiActionMap?.Disable();
        }

        void OnDisable()
        {
            if (runtimeActions != null)
                runtimeActions.Disable();
        }

        protected override void OnDestroy()
        {
            if (runtimeActions != null)
                Destroy(runtimeActions);

            base.OnDestroy();
        }
    }
}
