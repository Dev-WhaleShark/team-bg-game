using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace whaleshark.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CinemachineBrain))]
    public class CameraOcclusion3D : MonoBehaviour
    {
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly List<Renderer> hidden = new List<Renderer>(16);
        CinemachineBrain brain;

        void Awake() => brain = GetComponent<CinemachineBrain>();

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HideObstacles;
            RenderPipelineManager.endCameraRendering += RestoreObstacles;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HideObstacles;
            RenderPipelineManager.endCameraRendering -= RestoreObstacles;
            Restore();
        }

        void HideObstacles(ScriptableRenderContext context, Camera camera)
        {
            if (camera != brain.OutputCamera || !brain.State.HasLookAt()) return;

            // 벽 앞에서 카메라를 당기면 캐릭터가 잘리므로 이 카메라를 그리는 동안만 가림을 제거한다.
            var origin = camera.transform.position;
            var toTarget = brain.State.ReferenceLookAt - origin;
            float distance = toTarget.magnitude;
            if (distance < 0.001f) return;
            // 시선 높이 1.35m를 기준으로 발판은 남기고 발부터 머리까지 검사한다.
            int count = Physics.CapsuleCastNonAlloc(origin - Vector3.up * 0.9f, origin + Vector3.up * 0.25f,
                0.25f, toTarget / distance, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var obstacle = hits[i].collider;
                if (obstacle.CompareTag("Player") || !obstacle.TryGetComponent(out Renderer renderer)
                    || renderer.forceRenderingOff) continue;

                renderer.forceRenderingOff = true;
                hidden.Add(renderer);
            }
        }

        void RestoreObstacles(ScriptableRenderContext context, Camera camera)
        {
            if (camera == brain.OutputCamera) Restore();
        }

        void Restore()
        {
            foreach (var renderer in hidden)
                if (renderer != null) renderer.forceRenderingOff = false;
            hidden.Clear();
        }
    }
}
