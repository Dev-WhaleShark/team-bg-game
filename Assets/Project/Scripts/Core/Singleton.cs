using UnityEngine;

namespace whaleshark.Core
{
    public abstract class Singleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        static T instance;

        // Unity 메인 스레드에서 사용한다. 종료 중에는 새 오브젝트를 만들지 않는다.
        public static T Instance
        {
            get
            {
                if (!Application.isPlaying || Application.exitCancellationToken.IsCancellationRequested)
                    return null;

                if (instance == null)
                {
                    instance = FindAnyObjectByType<T>();
                    if (instance == null)
                        instance = new GameObject($"[Singleton] {typeof(T).Name}").AddComponent<T>();
                }

                return instance;
            }
        }

        protected bool IsInstance => instance == this;

        protected virtual void Awake()
        {
            if (instance != null && !IsInstance)
            {
                enabled = false;
                Destroy(this);
                return;
            }

            instance = this as T;
            // 씬에서 그룹으로 묶어 둔 매니저만 분리해 유지한다.
            if (transform.parent != null)
                transform.SetParent(null, true);

            DontDestroyOnLoad(gameObject);
        }

        protected virtual void OnDestroy()
        {
            if (IsInstance)
                instance = null;
        }
    }
}
