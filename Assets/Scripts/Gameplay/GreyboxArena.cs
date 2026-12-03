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
        FighterMotor motor;
        FighterCamera rig;
        Collider[] hitboxes;
        public string StanceName => motor.StanceName;
        public FighterCamera ViewRig => rig;

        public void Populate(Deathmatch rules, Camera camera, bool thirdPerson)
        {
            match = rules;
            view = camera;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Steel;
            layout = FindAnyObjectByType<MatchLayout>();
            layout.LoadNavigation();
            agents = new NavMeshAgent[2 * match.TeamSize];
            waypoints = new int[agents.Length];
            units = new Transform[2 * match.TeamSize];
            hitboxes = new Collider[units.Length];
            traces = new Transform[units.Length];
            traceUntil = new float[units.Length];
            for (int i = 0; i < units.Length; i++)
            {
                var color = i == 0 ? Player : i < match.TeamSize ? Ally : Enemy;
                var unit = Shape(i == 0 ? "Игрок" : $"Бот {i}", PrimitiveType.Capsule, Spawn(i),
                    new Vector3(.95f, .85f, .95f), color);
                units[i] = unit;
                if (i == 0)
                {
                    motor = FighterMotor.Create(unit, Spawn(i) - Vector3.up * .9f, thirdPerson);
                    units[i] = motor.transform;
                    rig = new FighterCamera(motor, view, thirdPerson);
                }
                else
                {
                    unit.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                    hitboxes[i] = unit.GetComponent<Collider>();
                    hitboxes[i].enabled = true;
                    hitboxes[i].isTrigger = true;
                    var agent = unit.gameObject.AddComponent<NavMeshAgent>();
                    agents[i] = agent;
                    agent.speed = 3.2f;
                    agent.radius = .43f;
                    agent.height = 1.8f;
                    agent.baseOffset = .9f;
                    agent.updateRotation = false;
                    agent.Warp(Spawn(i));
                    waypoints[i] = i % layout.crossroads.Length;
                }
                traces[i] = Box("Трассер", unit.position, Vector3.one, color);
                traces[i].gameObject.SetActive(false);
            }
        }

        Vector3 Spawn(int index)
        {
            var points = index < match.TeamSize ? layout.southSpawns : layout.northSpawns;
            return points[index % match.TeamSize].position + Vector3.up * .9f;
        }

        public void ChangeStance() => motor.CycleStance();

        public void Control(Vector2 move, Vector2 look, bool sprint, int lean, float dt)
        {
            if (match.Phase != MatchPhase.InProgress) return;
            rig.Step(look, lean, dt);
            motor.Step(move, rig.Yaw, sprint, match[0].ReadyAt > match.Elapsed || lean != 0, dt);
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

        }

        public void Command(Vector2 viewportPoint)
        {
            if (match.Phase != MatchPhase.InProgress) return;
            Ray ray = view.ViewportPointToRay(viewportPoint);
            float distance = Physics.Raycast(ray, out var wall, 200, FighterMotor.WorldMask,
                QueryTriggerInteraction.Ignore) ? wall.distance : 200;
            int target = -1;
            for (int i = 1; i < units.Length; i++)
            {
                if (match[i].Health == 0 || !hitboxes[i].Raycast(ray, out var hit, distance)) continue;
                target = i;
                distance = hit.distance;
            }
            if (target >= match.TeamSize && Visible(0, target)) Fire(0, target);
        }

        public void PauseMovement(bool pause)
        {
            foreach (var agent in agents)
                if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = pause;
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
            unit.position = index == 0 ? Spawn(index) - Vector3.up * .9f : Spawn(index);
            unit.gameObject.SetActive(true);
            if (index != 0) agents[index].Warp(Spawn(index));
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
            Vector3 eye = units[from].position + Vector3.up * (from == 0 ? motor.EyeHeight : units[from].localScale.y * .65f);
            Vector3 target = units[to].position + Vector3.up * (to == 0 ? motor.EyeHeight : units[to].localScale.y * .65f);
            return !Physics.Linecast(eye, target, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void Fire(int from, int to)
        {
            if (!match.Shoot(from, to)) return;
            if (from == 0) rig.Recoil(1.8f);
            Vector3 start = from == 0 ? motor.transform.position + Vector3.up * motor.EyeHeight : units[from].position;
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
