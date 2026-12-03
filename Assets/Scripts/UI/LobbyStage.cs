using UnityEngine;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    internal static class LobbyStage
    {
        public static GameObject Create(Transform parent)
        {
            var stage = new GameObject("Площадка оператора");
            stage.transform.SetParent(parent, false);
            var camera = Camera.main;
            camera.transform.SetPositionAndRotation(new Vector3(0, 2, -6), Quaternion.Euler(8, 0, 0));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(55, 62, 57, 255);
            camera.fieldOfView = 35;
            Add(stage.transform, PrimitiveType.Cube, new Vector3(0, -.55f, 2), new Vector3(36, 1, 18), new Color32(58, 64, 58, 255));
            Add(stage.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(2.6f, .12f, 2.6f), new Color32(106, 105, 84, 255));
            var steel = new Color32(38, 45, 43, 255);
            Add(stage.transform, PrimitiveType.Cube, new Vector3(0, 3, 5), new Vector3(28, 7, .3f), steel);
            for (int side = -1; side <= 1; side += 2)
            {
                Add(stage.transform, PrimitiveType.Cube, new Vector3(side * 4.5f, 3, 4.7f), new Vector3(.65f, 6, .6f), steel);
                Add(stage.transform, PrimitiveType.Cube, new Vector3(side * 4.5f, 2.4f, 4.35f), new Vector3(.12f, 1.8f, .08f), new Color32(136, 121, 82, 255));
            }
            Add(stage.transform, PrimitiveType.Cube, new Vector3(0, 3.9f, 4.6f), new Vector3(9.7f, .32f, .55f), steel);
            return stage;
        }

        public static GameObject ShowSkin(Transform stage, GameObject model)
        {
            var fighter = Object.Instantiate(model, stage);
            fighter.transform.SetLocalPositionAndRotation(Vector3.up * .12f, Quaternion.Euler(0, 165, 0));
            return fighter;
        }

        public static void AnimateIdle(Transform fighter, float time)
        {
            fighter.localPosition = Vector3.up * (.12f + .012f * Mathf.Sin(time * 2f));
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

        static void Add(Transform parent, PrimitiveType kind, Vector3 position, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(kind);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Collider>().enabled = false;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            obj.GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
