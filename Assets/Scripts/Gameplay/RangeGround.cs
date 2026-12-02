using UnityEngine;

namespace HolyWar.Gameplay
{
    public enum GroundDamageRule { Fixed, Always, Switchable }
    public enum SurfaceKind { Meadow, Road, Sand, Water, Rock }

    [RequireComponent(typeof(Terrain), typeof(TerrainCollider))]
    public sealed class RangeGround : MonoBehaviour
    {
        public GroundDamageRule defaultRule = GroundDamageRule.Switchable;
        public Rect permanentPit = new(-23, -10, 12, 14);
        public bool optionalDamage = true;
        TerrainData original, data;
        Terrain land;
        TerrainCollider collision;

        void Awake()
        {
            land = GetComponent<Terrain>();
            collision = GetComponent<TerrainCollider>();
            original = land.terrainData;
            data = Instantiate(original);
            land.terrainData = collision.terrainData = data;
        }

        void OnDestroy()
        {
            if (!data) return;
            if (land) land.terrainData = original;
            if (collision) collision.terrainData = original;
            Destroy(data);
        }

        public static float Channel(float z) => 15 + 3 * Mathf.Sin(z * .12f);
        public static SurfaceKind Surface(Vector3 p)
        {
            if (Mathf.Abs(p.x + 4) < 2.3f) return SurfaceKind.Road;
            float shore = Mathf.Abs(p.x - Channel(p.z));
            if (shore < 2.4f) return SurfaceKind.Water;
            if (shore < 6) return SurfaceKind.Sand;
            if (p.x > 22 || p.z > 24) return SurfaceKind.Rock;
            return SurfaceKind.Meadow;
        }

        public static float WalkingSpeed(SurfaceKind kind) => kind switch
        {
            SurfaceKind.Road => 6, SurfaceKind.Water => 2.6f, SurfaceKind.Sand => 3.8f,
            SurfaceKind.Rock => 4.3f, _ => 5
        };

        public GroundDamageRule RuleAt(Vector3 point)
        {
            if (permanentPit.Contains(new Vector2(point.x, point.z))) return GroundDamageRule.Always;
            return Surface(point) == SurfaceKind.Meadow ? defaultRule : GroundDamageRule.Fixed;
        }

        bool AllowsDamage(Vector3 p)
        {
            var rule = RuleAt(p);
            return rule == GroundDamageRule.Always || (rule == GroundDamageRule.Switchable && optionalDamage);
        }

        public bool ApplyImpact(Vector3 point)
        {
            if (!AllowsDamage(point)) return false;
            const float radius = 2.6f;
            Vector3 local = point - transform.position;
            Vector3 step = data.heightmapScale;
            int last = data.heightmapResolution - 1;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((local.x - radius) / step.x), 0, last);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((local.z - radius) / step.z), 0, last);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((local.x + radius) / step.x), 0, last);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((local.z + radius) / step.z), 0, last);
            float[,] heights = data.GetHeights(x0, z0, x1-x0+1, z1-z0+1);
            bool changed = false;
            for (int z = 0; z < heights.GetLength(0); z++)
            for (int x = 0; x < heights.GetLength(1); x++)
            {
                Vector3 sample = transform.position + new Vector3((x0+x)*step.x, 0, (z0+z)*step.z);
                float weight = 1 - (new Vector2(sample.x-point.x, sample.z-point.z)).sqrMagnitude / (radius*radius);
                if (weight <= 0 || !AllowsDamage(sample)) continue;
                float next = Mathf.Max(.025f, heights[z,x] - weight * .85f / data.size.y);
                changed |= next < heights[z,x];
                heights[z,x] = next;
            }
            if (changed) data.SetHeights(x0, z0, heights);
            return changed;
        }
    }
}
