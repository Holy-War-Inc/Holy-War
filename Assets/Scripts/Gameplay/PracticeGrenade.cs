using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HolyWar.Gameplay
{
    public sealed class PracticeGrenade : MonoBehaviour
    {
        const float Radius = .085f;
        const float Reach = 17f;
        const float Delay = 1.2f;
        const float BounceSpeed = 2f;
        const float MinTimeAfterBounce = .55f;
        RangeGround ground;
        GameObject prop;
        ParticleSystem dust;
        Material dustMaterial;
        Texture2D dustTexture;
        Vector3 velocity;
        float detonateAt;
        bool bounced, settled;
        public bool Active { get; private set; }
        public event Action<Vector3, bool> Exploded;

        public static PracticeGrenade Create(Transform parent, RangeGround ground)
        {
            var grenade = new GameObject("Учебная граната").AddComponent<PracticeGrenade>();
            grenade.transform.SetParent(parent, false);
            grenade.ground = ground;
            grenade.BuildProp();
            grenade.BuildDust();
            return grenade;
        }

        void BuildProp()
        {
            prop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            prop.name = "Корпус гранаты";
            prop.transform.SetParent(transform, false);
            prop.transform.localScale = Vector3.one * (Radius * 2);
            prop.GetComponent<Collider>().enabled = false;
            var colors = new MaterialPropertyBlock();
            colors.SetColor("_BaseColor", new Color(.34f, .37f, .23f));
            prop.GetComponent<Renderer>().SetPropertyBlock(colors);
            prop.SetActive(false);
        }

        void BuildDust()
        {
            dust = new GameObject("Пыль от взрыва").AddComponent<ParticleSystem>();
            dust.transform.SetParent(transform, false);
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;

            const int size = 16;
            dustTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var offset = new Vector2(x + .5f, y + .5f) * (2f / size) - Vector2.one;
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(1 - offset.magnitude));
            }
            dustTexture.SetPixels(pixels);
            dustTexture.Apply(false, true);
            dustMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = dustTexture };
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMaterial;
            var lifetime = dust.colorOverLifetime;
            lifetime.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            lifetime.color = fade;
        }

        public bool TryThrow(Vector3 origin, Vector3 aim)
        {
            if (Active) return false;
            Vector3 offset = Vector3.ClampMagnitude(aim - origin, Reach);
            float travel = Mathf.Lerp(.46f, .95f, offset.magnitude / Reach);
            velocity = offset / travel - Physics.gravity * (.5f * travel);
            detonateAt = Time.time + Delay;
            bounced = settled = false;
            prop.transform.position = origin;
            prop.SetActive(true);
            Active = true;
            return true;
        }

        void FixedUpdate()
        {
            if (!Active) return;
            if (!settled) Advance();
            if (Time.time < detonateAt) return;

            Vector3 position = prop.transform.position;
            bool crater = ground.ApplyGrenadeBlast(position, Random.value);
            EmitDust(position);
            prop.SetActive(false);
            Active = false;
            Exploded?.Invoke(position, crater);
        }

        void Advance()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 movement = (velocity + Physics.gravity * (.5f * dt)) * dt;
            velocity += Physics.gravity * dt;
            var body = prop.transform;
            if (Physics.SphereCast(body.position, Radius, movement.normalized, out var hit,
                    movement.magnitude, FighterMotor.WorldMask, QueryTriggerInteraction.Ignore))
            {
                body.position += movement.normalized * Mathf.Max(0, hit.distance - .01f);
                settled = bounced || hit.normal.y < .4f;
                if (settled) return;

                bounced = true;
                Vector3 alongGround = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity, hit.normal) * .18f, 1.4f);
                velocity = alongGround + hit.normal * BounceSpeed;
                detonateAt = Mathf.Max(detonateAt, Time.time + MinTimeAfterBounce);
                return;
            }

            body.position += movement;
        }

        void EmitDust(Vector3 position)
        {
            var particle = new ParticleSystem.EmitParams { position = position };
            for (int i = 0; i < 12; i++)
            {
                particle.velocity = Random.insideUnitSphere * 1.2f + Vector3.up * .7f;
                particle.startColor = i < 2 ? new Color(.87f, .69f, .37f, .75f) : new Color(.52f, .45f, .35f, .65f);
                particle.startSize = Random.Range(.20f, .40f);
                particle.startLifetime = i < 2 ? .13f : Random.Range(.27f, .50f);
                dust.Emit(particle, 1);
            }
        }

        void OnDestroy()
        {
            Destroy(dustMaterial);
            Destroy(dustTexture);
        }
    }
}
