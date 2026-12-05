using UnityEngine;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    internal static class LobbyStage
    {
        const float BackdropDistance = 11.5f;

        public static GameObject Create(Transform parent, out Renderer backdrop)
        {
            var stage = new GameObject("Площадка оператора");
            stage.transform.SetParent(parent, false);
            var camera = Camera.main;
            camera.transform.SetPositionAndRotation(new Vector3(0, 2, -6), Quaternion.Euler(8, 0, 0));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(29, 36, 40, 255);
            camera.fieldOfView = 35;
            backdrop = null;
            var hangar = Resources.Load<Material>("HolyWarLobbyHangarMaterial");
            if (hangar)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Фон ангара";
                quad.transform.SetParent(stage.transform, false);
                quad.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * BackdropDistance,
                    camera.transform.rotation);
                quad.GetComponent<Collider>().enabled = false;
                backdrop = quad.GetComponent<Renderer>();
                backdrop.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                backdrop.receiveShadows = false;
                backdrop.sharedMaterial = hangar;
                FitBackdrop(backdrop, camera);
            }
            var shadowMaterial = Resources.Load<Material>("HolyWarLobbyFloorShadow");
            if (shadowMaterial)
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name = "Пол ангара";
                floor.transform.SetParent(stage.transform, false);
                floor.GetComponent<Collider>().enabled = false;
                var renderer = floor.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.sharedMaterial = shadowMaterial;
            }
            return stage;
        }

        public static void FitBackdrop(Renderer backdrop, Camera camera)
        {
            if (!backdrop) return;
            var texture = backdrop.sharedMaterial.mainTexture;
            float imageAspect = (float)texture.width / texture.height;
            float visibleHeight = 2 * BackdropDistance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2);
            float width = visibleHeight * Mathf.Max(imageAspect, camera.aspect);
            backdrop.transform.localScale = new Vector3(width, width / imageAspect, 1);
        }

        public static GameObject ShowSkin(Transform stage, GameObject model)
        {
            var fighter = Object.Instantiate(model, stage);
            fighter.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 165, 0));
            var renderers = fighter.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                float soleHeight = renderers[0].bounds.min.y;
                foreach (var renderer in renderers)
                    soleHeight = Mathf.Min(soleHeight, renderer.bounds.min.y);
                fighter.transform.position += Vector3.up * (stage.position.y - soleHeight);
            }
            return fighter;
        }

        internal sealed class DragRotation : PointerManipulator
        {
            const float DegreesPerScreen = 540f;
            readonly Camera camera;
            readonly VisualElement viewport;
            Transform fighter;
            Renderer model;
            int pointerId = -1;
            float previousX;

            public DragRotation(Camera camera, VisualElement viewport)
            {
                this.camera = camera;
                this.viewport = viewport;
            }

            public void SetFighter(GameObject instance)
            {
                Cancel();
                fighter = instance ? instance.transform : null;
                model = instance ? instance.GetComponentInChildren<Renderer>() : null;
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
                target.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
                target.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
                target.RegisterCallback<PointerCancelEvent>(OnCancel);
                target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureLost);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                Cancel();
                target.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
                target.UnregisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
                target.UnregisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
                target.UnregisterCallback<PointerCancelEvent>(OnCancel);
                target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureLost);
            }

            void OnDown(PointerDownEvent evt)
            {
                if (pointerId >= 0 || evt.button != 0 || !model || !model.gameObject.activeInHierarchy)
                    return;

                for (var element = evt.target as VisualElement; element != null && element != target; element = element.parent)
                    if (element is Button or RadioButtonGroup or Scroller) return;

                Rect bounds = viewport.worldBound;
                if (!bounds.Contains(evt.position)) return;
                var point = Rect.PointToNormalized(bounds, evt.position);
                var ray = camera.ViewportPointToRay(new Vector3(point.x, 1f - point.y));
                if (!model.bounds.IntersectRay(ray)) return;

                pointerId = evt.pointerId;
                previousX = point.x;
                target.CapturePointer(pointerId);
                evt.StopImmediatePropagation();
            }

            void OnMove(PointerMoveEvent evt)
            {
                if (evt.pointerId != pointerId) return;
                Rect bounds = viewport.worldBound;
                float x = (evt.position.x - bounds.xMin) / bounds.width;
                fighter.Rotate(0, (previousX - x) * DegreesPerScreen, 0, Space.Self);
                previousX = x;
                evt.StopImmediatePropagation();
            }

            void OnUp(PointerUpEvent evt)
            {
                if (evt.pointerId != pointerId || evt.button != 0) return;
                Cancel();
                evt.StopImmediatePropagation();
            }

            void OnCancel(PointerCancelEvent evt)
            {
                if (evt.pointerId == pointerId) Cancel();
            }

            void OnCaptureLost(PointerCaptureOutEvent evt)
            {
                if (evt.pointerId == pointerId) pointerId = -1;
            }

            public void Cancel()
            {
                if (pointerId < 0) return;
                int captured = pointerId;
                pointerId = -1;
                target.ReleasePointer(captured);
            }
        }
    }
}
