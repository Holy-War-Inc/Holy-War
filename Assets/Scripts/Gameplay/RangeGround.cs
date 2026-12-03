using System;
using UnityEngine;

namespace HolyWar.Gameplay
{
    public enum GroundDamageRule { Fixed, Always, Switchable }
    public enum SurfaceKind { Meadow, Road, Sand, Water, Rock }

    [RequireComponent(typeof(Terrain), typeof(TerrainCollider))]
    public sealed class RangeGround : MonoBehaviour
    {
        const float CraterChance = .25f;
        const float CraterRadius = .85f;
        const float CraterDepth = .12f;
        const float ScorchRadius = .95f;
        public GroundDamageRule defaultRule = GroundDamageRule.Switchable;
        public Rect permanentPit = new(-23, -10, 12, 14);
        public bool optionalDamage = true;
        TerrainData original, data;
        Terrain land;
        TerrainCollider collision;
        TerrainLayer scorch;
        int scorchIndex;

        void Awake()
        {
            land = GetComponent<Terrain>();
            collision = GetComponent<TerrainCollider>();
            original = land.terrainData;
            data = Instantiate(original);
            var layers = data.terrainLayers;
            scorchIndex = layers.Length;
            scorch = new TerrainLayer
            {
                name = "След взрыва",
                diffuseTexture = layers[0].diffuseTexture,
                tileSize = layers[0].tileSize,
                diffuseRemapMax = new Vector4(.16f, .13f, .10f, 1)
            };
            Array.Resize(ref layers, scorchIndex + 1);
            layers[scorchIndex] = scorch;
            data.terrainLayers = layers;
            land.terrainData = collision.terrainData = data;
        }

        void OnDestroy()
        {
            if (!data) return;
            if (land) land.terrainData = original;
            if (collision) collision.terrainData = original;
            Destroy(data);
            Destroy(scorch);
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

        public bool ApplyGrenadeBlast(Vector3 position, float craterRoll)
        {
            var down = new Ray(position + Vector3.up * .18f, Vector3.down);
            if (!collision.Raycast(down, out var hit, .65f) || Surface(hit.point) == SurfaceKind.Water)
                return false;

            PaintScorch(hit.point);
            return craterRoll < CraterChance && AllowsDamage(hit.point) && LowerGround(hit.point);
        }

        void PaintScorch(Vector3 point)
        {
            Vector3 local = point - transform.position;
            int lastX = data.alphamapWidth - 1, lastZ = data.alphamapHeight - 1;
            var step = new Vector2(data.size.x / lastX, data.size.z / lastZ);
            int x0 = Mathf.Clamp(Mathf.FloorToInt((local.x - ScorchRadius) / step.x), 0, lastX);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((local.z - ScorchRadius) / step.y), 0, lastZ);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((local.x + ScorchRadius) / step.x), 0, lastX);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((local.z + ScorchRadius) / step.y), 0, lastZ);
            var weights = data.GetAlphamaps(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            for (int z = 0; z < weights.GetLength(0); z++)
            for (int x = 0; x < weights.GetLength(1); x++)
            {
                var offset = new Vector2((x0 + x) * step.x - local.x, (z0 + z) * step.y - local.z);
                float falloff = Mathf.Clamp01(1 - offset.sqrMagnitude / (ScorchRadius * ScorchRadius));
                float strength = .72f * falloff * falloff;
                float previous = weights[z, x, scorchIndex];
                if (strength <= previous) continue;
                float scale = (1 - strength) / (1 - previous);
                for (int layer = 0; layer < scorchIndex; layer++) weights[z, x, layer] *= scale;
                weights[z, x, scorchIndex] = strength;
            }
            data.SetAlphamaps(x0, z0, weights);
        }

        bool LowerGround(Vector3 point)
        {
            Vector3 local = point - transform.position;
            Vector3 step = data.heightmapScale;
            int last = data.heightmapResolution - 1;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((local.x - CraterRadius) / step.x), 0, last);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((local.z - CraterRadius) / step.z), 0, last);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((local.x + CraterRadius) / step.x), 0, last);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((local.z + CraterRadius) / step.z), 0, last);
            int width = x1 - x0 + 1, height = z1 - z0 + 1;
            float[,] heights = data.GetHeights(x0, z0, width, height);
            float[,] baseline = original.GetHeights(x0, z0, width, height);
            bool changed = false;
            for (int z = 0; z < heights.GetLength(0); z++)
            for (int x = 0; x < heights.GetLength(1); x++)
            {
                Vector3 sample = transform.position + new Vector3((x0+x)*step.x, 0, (z0+z)*step.z);
                float weight = 1 - new Vector2(sample.x - point.x, sample.z - point.z).sqrMagnitude
                    / (CraterRadius * CraterRadius);
                if (weight <= 0 || !AllowsDamage(sample)) continue;
                float next = Mathf.Max(.025f, baseline[z, x] - weight * CraterDepth / data.size.y);
                if (next >= heights[z, x]) continue;
                heights[z, x] = next;
                changed = true;
            }
            if (changed) data.SetHeights(x0, z0, heights);
            return changed;
        }
    }
}
