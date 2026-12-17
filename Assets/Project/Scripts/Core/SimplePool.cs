using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace whaleshark.Core
{
    public interface IPoolable
    {
        void OnSpawned();
        void OnDespawned();
    }

    [MovedFrom("WhaleShark.Core")]
    public class SimplePool : MonoBehaviour
    {
        [SerializeField, Required] GameObject prefab;
        [SerializeField, MinValue(0)] int warmCount = 8;

        readonly Queue<PoolMember> available = new();
        Transform storage;

        void Awake() => WarmUp(warmCount);

        public void WarmUp(int count)
        {
            if (prefab == null || count <= 0) return;

            for (int i = 0; i < count; i++)
                available.Enqueue(CreateMember());
        }

        PoolMember CreateMember()
        {
            if (storage == null)
            {
                // 활성 프리팹도 대여 위치가 정해지기 전까지 OnEnable을 호출하지 않는다.
                var container = new GameObject("Inactive");
                container.SetActive(false);
                storage = container.transform;
                storage.SetParent(transform, false);
            }

            var item = Instantiate(prefab, storage);
            item.SetActive(false);
            var member = item.AddComponent<PoolMember>();
            member.owner = this;
            member.callbacks = item.GetComponent<IPoolable>();
            return member;
        }

        public GameObject Spawn(Vector3 pos, Quaternion rot)
        {
            PoolMember member = null;
            while (member == null && available.Count > 0)
                member = available.Dequeue();

            if (member == null)
            {
                if (prefab == null)
                {
                    Debug.LogError("SimplePool에 프리팹을 지정하세요.", this);
                    return null;
                }
                member = CreateMember();
            }

            var item = member.gameObject;
            item.transform.SetParent(transform, false);
            item.transform.SetPositionAndRotation(pos, rot);
            member.rented = true;
            uint version = ++member.rentalVersion;
            // OnEnable이나 OnSpawned가 반환한 객체를 다른 호출자가 바로 빌릴 수 있다.
            bool IsCurrentRental() => member != null && member.rented && member.rentalVersion == version;

            item.SetActive(true);
            if (!IsCurrentRental()) return null;

            try
            {
                if (member.callbacks is Object target && target != null)
                    member.callbacks.OnSpawned();
            }
            catch
            {
                if (IsCurrentRental()) TryDespawn(item);
                throw;
            }

            return IsCurrentRental() ? item : null;
        }

        public void Despawn(GameObject go) => TryDespawn(go);

        public bool TryDespawn(GameObject go)
        {
            if (go == null || !go.TryGetComponent<PoolMember>(out var member) ||
                member.owner != this || !member.rented)
                return false;

            // 콜백이나 OnDisable에서 다시 반환해도 한 번만 큐에 넣는다.
            member.rented = false;
            try
            {
                if (member.callbacks is Object target && target != null)
                    member.callbacks.OnDespawned();
            }
            finally
            {
                if (member != null)
                {
                    go.SetActive(false);
                    go.transform.SetParent(storage, false);
                    available.Enqueue(member);
                }
            }

            return true;
        }
    }
}
