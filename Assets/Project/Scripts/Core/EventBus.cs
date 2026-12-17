using System;
using UnityEngine;

namespace whaleshark.Core
{
    public static class EventBus
    {
        public static event Action<Vector3> Hit;
        public static event Action<bool> PauseToggled;
        public static event Action PlayerDied;

        public static void RaiseHit(Vector3 pos) => Hit?.Invoke(pos);
        public static void PublishPause(bool on) => PauseToggled?.Invoke(on);
        public static void PublishPlayerDied() => PlayerDied?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents()
        {
            Hit = null;
            PauseToggled = null;
            PlayerDied = null;
        }
    }
}
