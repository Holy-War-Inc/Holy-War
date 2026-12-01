using UnityEngine;

namespace HolyWar.Gameplay
{
    // All geometry and effects are children of this scene-owned arena.
    public sealed class GreyboxArena : MonoBehaviour
    {
        static readonly Color Sand = new Color32(156, 148, 121, 255);
        static readonly Color Steel = new Color32(65, 73, 66, 255);
        static readonly Color Ally = new Color32(74, 155, 157, 255);
        static readonly Color Enemy = new Color32(214, 77, 62, 255);
        static readonly Color Player = new Color32(245, 194, 68, 255);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Deathmatch match;
        Camera view;
        Transform[] units, traces;
        float[] traceUntil;
        Vector3 destination;

        public void Populate(Deathmatch rules, Camera camera)
        {
            match = rules;
            view = camera;
            view.orthographic = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Steel;
            view.transform.SetPositionAndRotation(new Vector3(0, 19, -10), Quaternion.Euler(63, 0, 0));
            Box("Площадка", new Vector3(0, -.25f, 0), new Vector3(23, .5f, 15), Sand);
            for (int lane = 0; lane < match.TeamSize; lane++)
            {
                float x = LaneX(lane);
                Box("Разметка", new Vector3(x, .015f, 0), new Vector3(2, .03f, .12f), Steel);
                foreach (int side in new[] { -1, 1 })
                    Box("Спавн", new Vector3(x, .02f, side * 4), new Vector3(2.6f, .04f, 2.8f), Steel);
            }
            units = new Transform[2 * match.TeamSize];
            traces = new Transform[units.Length];
            traceUntil = new float[units.Length];
            for (int i = 0; i < units.Length; i++)
            {
                var color = i == 0 ? Player : i < match.TeamSize ? Ally : Enemy;
                var unit = Shape(i == 0 ? "Игрок" : $"Бот {i}", PrimitiveType.Capsule, Spawn(i),
                    new Vector3(.95f, .85f, .95f), color);
                units[i] = unit;
                traces[i] = Box("Трассер", unit.position, Vector3.one, color);
                traces[i].gameObject.SetActive(false);
            }
            destination = units[0].position;
        }

        float LaneX(int lane) => Mathf.Lerp(-8, 8, (lane + .5f) / match.TeamSize) * 1.15f;
        Vector3 Spawn(int i) => new(LaneX(i % match.TeamSize), .9f, i < match.TeamSize ? -4 : 4);

        Transform Box(string title, Vector3 pos, Vector3 scale, Color color) =>
            Shape(title, PrimitiveType.Cube, pos, scale, color);

        Transform Shape(string title, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = title;
            part.transform.SetParent(transform, false);
            part.transform.position = pos;
            part.transform.localScale = scale;
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColor, color);
            part.GetComponent<Renderer>().SetPropertyBlock(properties);
            part.GetComponent<Collider>().enabled = false;
            return part.transform;
        }

        public void Resize(Rect viewport)
        {
            view.rect = viewport;
            view.orthographicSize = Mathf.Max(7.5f, 12 / view.aspect);
        }

        public void Command(Vector2 viewportPoint)
        {
            if (match.Phase != MatchPhase.InProgress) return;
            Ray ray = view.ViewportPointToRay(viewportPoint);
            var plane = new Plane(Vector3.up, units[0].position);
            if (!plane.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            int target = -1;
            float nearest = 1.45f * 1.45f;
            for (int i = match.TeamSize; i < units.Length; i++)
            {
                float squared = (units[i].position - point).sqrMagnitude;
                if (match[i].Health == 0 || squared >= nearest) continue;
                target = i;
                nearest = squared;
            }
            if (target >= 0) Fire(0, target);
            else destination = new Vector3(Mathf.Clamp(point.x, -10, 10), .9f, Mathf.Clamp(point.z, -6, -1));
        }

        public void Step(float delta)
        {
            match.Advance(delta);
            if (match.Phase == MatchPhase.Completed) return;
            for (int i = 0; i < units.Length; i++)
            {
                var fighter = match[i];
                var unit = units[i];
                if (traceUntil[i] <= match.Elapsed) traces[i].gameObject.SetActive(false);
                if (fighter.Health == 0) continue;
                if (!unit.gameObject.activeSelf) RestoreUnit(i);
                if (i == 0)
                {
                    unit.position = Vector3.MoveTowards(unit.position, destination, 5 * delta);
                    continue;
                }
                unit.position = Spawn(i) + Vector3.forward * (.8f * Mathf.Sin(match.Elapsed * .8f + i));
                if (fighter.ReadyAt > match.Elapsed) continue;
                int first = i < match.TeamSize ? match.TeamSize : 0;
                int offset = Random.Range(0, match.TeamSize);
                for (int j = 0; j < match.TeamSize; j++)
                {
                    int target = first + (offset + j) % match.TeamSize;
                    if (match[target].Health == 0) continue;
                    Fire(i, target);
                    break;
                }
                if (match.Phase == MatchPhase.Completed) break;
            }
        }

        void RestoreUnit(int index)
        {
            var unit = units[index];
            unit.position = Spawn(index);
            unit.gameObject.SetActive(true);
            if (index == 0) destination = unit.position;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void DeveloperRefreshPlayer()
        {
            if (match[0].Health == 0) units[0].gameObject.SetActive(false);
            else if (!units[0].gameObject.activeSelf) RestoreUnit(0);
        }
#endif

        void Fire(int from, int to)
        {
            if (!match.Shoot(from, to)) return;
            Vector3 start = units[from].position;
            Vector3 end = units[to].position;
            var trace = traces[from];
            trace.position = (start + end) * .5f;
            trace.rotation = Quaternion.LookRotation(end - start);
            trace.localScale = new Vector3(.09f, .09f, Vector3.Distance(start, end));
            trace.gameObject.SetActive(true);
            traceUntil[from] = match.Elapsed + .14f;
            if (match[to].Health == 0) units[to].gameObject.SetActive(false);
        }
    }
}
