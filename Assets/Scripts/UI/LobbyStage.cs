using UnityEngine;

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
            camera.fieldOfView = 40;
            Add(stage.transform, PrimitiveType.Cube, new Vector3(0, -.55f, 2), new Vector3(36, 1, 18), new Color32(58, 64, 58, 255));
            Add(stage.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(2.6f, .12f, 2.6f), new Color32(106, 105, 84, 255));
            Add(stage.transform, PrimitiveType.Sphere, new Vector3(0, .99f, 0), Vector3.one * 1.74f, new Color32(183, 153, 88, 255));
            return stage;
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
