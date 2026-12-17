using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using whaleshark.Core;

namespace whaleshark.Gameplay
{
    [MovedFrom("WhaleShark.Gameplay")]
    public class GameManager : Singleton<GameManager>
    {
        [Header("Game State")]
        [ReadOnly] public bool isPaused;
        [ReadOnly] public float gameTime;

        float previousTimeScale;
        bool ownsPause;

        void OnEnable()
        {
            if (!IsInstance) return;

            EventBus.PauseToggled += OnPauseToggled;
            EventBus.PlayerDied += OnPlayerDied;
            ApplyPause(isPaused);
        }

        void OnDisable()
        {
            EventBus.PauseToggled -= OnPauseToggled;
            EventBus.PlayerDied -= OnPlayerDied;
            ApplyPause(false);
        }

        void Update()
        {
            if (!isPaused)
                gameTime += Time.deltaTime;
        }

        [Button("일시정지 전환"), DisableInEditorMode]
        public void TogglePause() => SetPaused(!isPaused);

        public void SetPaused(bool paused)
        {
            if (!isActiveAndEnabled || !IsInstance || isPaused == paused) return;

            ApplyPause(paused);
            EventBus.PublishPause(paused);
        }

        void OnPauseToggled(bool paused)
        {
            // 먼저 호출된 구독자가 이 컴포넌트를 비활성화했을 수 있다.
            if (this != null && isActiveAndEnabled && IsInstance)
                ApplyPause(paused);
        }

        void ApplyPause(bool paused)
        {
            isPaused = paused;
            if (paused && !ownsPause)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                ownsPause = true;
            }
            else if (!paused && ownsPause)
            {
                if (Time.timeScale == 0f)
                    Time.timeScale = previousTimeScale;

                ownsPause = false;
            }
        }

        void OnPlayerDied() => Debug.Log("Player died!", this);
    }
}
