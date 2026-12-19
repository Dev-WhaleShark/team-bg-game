using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    sealed partial class StormHud
    {
        void WorkshopIcon(RectTransform parent, int gear) => Preview(parent, gear, true);

        void WorkshopModel(RectTransform parent, int gear)
        {
            var shadow = RectAt(parent, "Soft shadow", 0, 0, 1, 1, .5f, .12f);
            for (int i = 0; i < 8; i++)
                Panel(shadow, "Shadow", 0, 0, 214 - i * 19, 30 - i * 2, Alpha(Ink, .029f));
            Preview(parent, gear, false);
        }

        void Preview(RectTransform parent, int gear, bool icon)
        {
            var target = Full(parent, "Preview " + Tool.For(gear).Name);
            var model = target.gameObject.AddComponent<WorkshopModelView>();
            model.Show(game.view.Actors[0].DisplayMesh(gear), game.view.paint, gear, icon);
        }
    }

    // 정비소를 열거나 모형을 끌 때만 그린다. 주변 카메라와 조명, 캐릭터 본은 건드리지 않는다.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class WorkshopModelView : RawImage, IDragHandler
    {
        static readonly float[] Heading = { 0, -32, -35, 36, 35 };
        static readonly int Frame = Shader.PropertyToID("_PreviewFrame");
        MaterialPropertyBlock properties;
        Mesh geometry;
        Vector3[] points;
        Material paint;
        RenderTexture picture;
        CommandBuffer commands;
        float yaw, pitch;
        bool mini;

        internal void Show(Mesh mesh, Material material, int gear, bool icon)
        {
            properties = new MaterialPropertyBlock();
            geometry = mesh;
            points = geometry.vertices;
            paint = material;
            mini = icon;
            raycastTarget = !icon;
            yaw = Heading[gear + 1];
            pitch = gear == 0 ? 61 : 23;
            int edge = icon ? 128 : 640;
            picture = new RenderTexture(edge, edge, 24, RenderTextureFormat.ARGB32)
            {
                name = mesh.name, antiAliasing = 4, filterMode = FilterMode.Bilinear
            };
            commands = new CommandBuffer { name = "Draw workshop preview" };
            texture = picture;
            Redraw();
        }

        public void OnDrag(PointerEventData data)
        {
            if (mini || data.button != PointerEventData.InputButton.Left) return;
            yaw -= data.delta.x * .62f / canvas.scaleFactor;
            Redraw();
        }

        void Redraw()
        {
            var rotation = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(-yaw, Vector3.up);
            var bounds = new Bounds(rotation * points[0], Vector3.zero);
            for (int i = 1; i < points.Length; ++i) bounds.Encapsulate(rotation * points[i]);
            var r = rectTransform.rect;
            float w = Mathf.Max(1, r.width), h = Mathf.Max(1, r.height);
            float scale = Mathf.Min((mini ? .94f : .90f) * w / bounds.extents.x,
                (mini ? .90f : .78f) * h / bounds.extents.y);
            properties.SetVector(Frame, new Vector4(bounds.center.x, bounds.center.y + (mini ? 0 : h * .04f / scale),
                scale / w, scale / h));
            if (!picture.IsCreated()) picture.Create();
            commands.Clear();
            commands.SetRenderTarget(picture);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.DrawMesh(geometry, Matrix4x4.Rotate(rotation), paint, 0, paint.FindPass("Workshop"), properties);
            Graphics.ExecuteCommandBuffer(commands);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (picture != null && !picture.IsCreated()) Redraw();
        }

        protected override void OnDestroy()
        {
            commands?.Release();
            if (picture != null) { picture.Release(); Destroy(picture); }
            if (geometry != null) Destroy(geometry);
            base.OnDestroy();
        }
    }
}
