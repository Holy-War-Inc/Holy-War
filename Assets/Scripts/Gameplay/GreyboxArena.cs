using UnityEngine;
using UnityEngine.AI;

namespace HolyWar.Gameplay
{
    // All geometry and effects are children of this scene-owned arena.
    public sealed class GreyboxArena : MonoBehaviour
    {
        static readonly Color Steel = new Color32(65, 73, 66, 255);
        static readonly Color Ally = new Color32(74, 155, 157, 255);
        static readonly Color Enemy = new Color32(214, 77, 62, 255);
        static readonly Color Player = new Color32(245, 194, 68, 255);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Deathmatch match;
        Camera view;
        Transform[] units, traces;
        float[] traceUntil;
        MatchLayout layout;
        NavMeshAgent[] agents;
        int[] waypoints;
        int stance;
        static readonly float[] Heights = {1.8f, 1.1f, .55f};
        public string StanceName => stance switch { 0 => "Стоя", 1 => "Сидя", _ => "Лёжа" };

        public void Populate(Deathmatch rules, Camera camera)
        {
            match = rules;
            view = camera;
            view.orthographic = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Steel;
            view.transform.SetPositionAndRotation(new Vector3(0, 56, -19), Quaternion.LookRotation(new Vector3(0, -56, 19)));
            layout = FindAnyObjectByType<MatchLayout>();
            layout.LoadNavigation();
            agents = new NavMeshAgent[2 * match.TeamSize];
            waypoints = new int[agents.Length];
            units = new Transform[2 * match.TeamSize];
            traces = new Transform[units.Length];
            traceUntil = new float[units.Length];
            for (int i = 0; i < units.Length; i++)
            {
                var color = i == 0 ? Player : i < match.TeamSize ? Ally : Enemy;
                var unit = Shape(i == 0 ? "Игрок" : $"Бот {i}", PrimitiveType.Capsule, Spawn(i),
                    new Vector3(.95f, .85f, .95f), color);
                units[i] = unit;
                var agent = unit.gameObject.AddComponent<NavMeshAgent>();
                agents[i] = agent;
                agent.speed = i == 0 ? 5 : 3.2f;
                agent.radius = .43f;
                agent.height = 1.8f;
                agent.baseOffset = .9f;
                agent.updateRotation = false;
                agent.Warp(Spawn(i));
                waypoints[i] = i % layout.crossroads.Length;
                traces[i] = Box("Трассер", unit.position, Vector3.one, color);
                traces[i].gameObject.SetActive(false);
            }
        }

        Vector3 Spawn(int index)
        {
            var points = index < match.TeamSize ? layout.southSpawns : layout.northSpawns;
            return points[index % match.TeamSize].position + Vector3.up * .9f;
        }

        public void ChangeStance()
        {
            stance = (stance + 1) % Heights.Length;
            float height = Heights[stance];
            agents[0].baseOffset = height / 2;
            agents[0].speed = 5 * height / Heights[0];
            units[0].localScale = new Vector3(.95f, height / 2, stance == 2 ? 1.4f : .95f);
        }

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
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = layout.fighterMaterial;
            renderer.SetPropertyBlock(properties);
            part.GetComponent<Collider>().enabled = false;
            return part.transform;
        }

        public void Resize(Rect viewport)
        {
            view.rect = viewport;
            view.orthographicSize = Mathf.Max(18f, 25f / view.aspect);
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
            if (target >= 0)
            {
                if (Visible(0, target)) Fire(0, target);
            }
            else if (Physics.Raycast(ray, out var ground) && NavMesh.SamplePosition(ground.point, out var walk, 1.2f, NavMesh.AllAreas))
                agents[0].SetDestination(walk.position);
        }

        public void PauseMovement(bool pause)
        {
            foreach (var agent in agents)
                if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = pause;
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
                if (i == 0) continue;
                var agent = agents[i];
                if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance < 1))
                {
                    agent.SetDestination(layout.crossroads[waypoints[i]].position);
                    waypoints[i] = (waypoints[i] + 1) % layout.crossroads.Length;
                }
                if (fighter.ReadyAt > match.Elapsed) continue;
                int first = i < match.TeamSize ? match.TeamSize : 0;
                int offset = Random.Range(0, match.TeamSize);
                for (int j = 0; j < match.TeamSize; j++)
                {
                    int target = first + (offset + j) % match.TeamSize;
                    if (match[target].Health == 0 || !Visible(i, target)) continue;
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
            agents[index].Warp(Spawn(index));
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void DeveloperRefreshPlayer()
        {
            if (match[0].Health == 0) units[0].gameObject.SetActive(false);
            else if (!units[0].gameObject.activeSelf) RestoreUnit(0);
        }
#endif

        bool Visible(int from, int to)
        {
            Vector3 eye = units[from].position + Vector3.up * units[from].localScale.y * .65f;
            Vector3 target = units[to].position + Vector3.up * units[to].localScale.y * .65f;
            return !Physics.Linecast(eye, target, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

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
