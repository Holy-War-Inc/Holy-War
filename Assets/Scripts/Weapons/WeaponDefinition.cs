using System;
using UnityEngine;

namespace HolyWar.Gameplay
{
    public enum WeaponType { Rifle, SubmachineGun, Pistol }
    public enum WeaponFireMode { Single, Automatic }
    public enum HitZone { Head, Torso, Arm, Leg }

    [Serializable]
    public struct WeaponStats
    {
        public float BaseDamage;
        public float RoundsPerMinute;
        public float SpreadDegrees;
        [Tooltip("Horizontal and vertical recoil in degrees.")]
        public Vector2 RecoilDegrees;
        [Tooltip("Projectile speed in meters per second. Zero means hitscan.")]
        public float ProjectileSpeed;
        public int MagazineCapacity;
        public float ReloadSeconds;
        [Tooltip("Maximum range in meters. Zero means no configured limit.")]
        public float MaximumRange;

        internal WeaponStats Validated()
        {
            var result = this;
            result.BaseDamage = AtLeast(BaseDamage, 0f);
            result.RoundsPerMinute = AtLeast(RoundsPerMinute, 1f);
            result.SpreadDegrees = Mathf.Min(180f, AtLeast(SpreadDegrees, 0f));
            result.RecoilDegrees = new Vector2(AtLeast(RecoilDegrees.x, 0f), AtLeast(RecoilDegrees.y, 0f));
            result.ProjectileSpeed = AtLeast(ProjectileSpeed, 0f);
            result.MagazineCapacity = Mathf.Max(MagazineCapacity, 1);
            result.ReloadSeconds = AtLeast(ReloadSeconds, 0f);
            result.MaximumRange = AtLeast(MaximumRange, 0f);
            return result;
        }

        static float AtLeast(float value, float minimum) =>
            float.IsNaN(value) || float.IsInfinity(value) ? minimum : Mathf.Max(value, minimum);
    }

    [CreateAssetMenu(menuName = "Holy War/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] string id = "";
        [SerializeField] string displayName = "";
        [SerializeField] WeaponType weaponType;
        [SerializeField] WeaponFireMode fireMode;

        [SerializeField] WeaponStats stats = new WeaponStats
        {
            BaseDamage = 25f,
            RoundsPerMinute = 600f,
            SpreadDegrees = 1f,
            RecoilDegrees = new Vector2(.5f, 1f),
            MagazineCapacity = 30,
            ReloadSeconds = 2f,
            MaximumRange = 100f
        };

        [SerializeField] GameObject weaponPrefab;
        [SerializeField] GameObject projectilePrefab;
        [SerializeField, Tooltip("Path to the muzzle relative to the weapon prefab root. Empty uses the root.")]
        string muzzlePath = "";
        [SerializeField] AudioClip fireSound;
        [SerializeField] AudioClip reloadSound;
        [SerializeField] GameObject muzzleEffect;

        public string Id => id;
        public string DisplayName => displayName;
        public WeaponType Type => weaponType;
        public WeaponFireMode FireMode => fireMode;
        public WeaponStats Stats => stats;
        public GameObject WeaponPrefab => weaponPrefab;
        public GameObject ProjectilePrefab => projectilePrefab;
        public string MuzzlePath => muzzlePath;
        public AudioClip FireSound => fireSound;
        public AudioClip ReloadSound => reloadSound;
        public GameObject MuzzleEffect => muzzleEffect;

        public static float GetHitZoneMultiplier(HitZone zone) => zone switch
        {
            HitZone.Head => 3f,
            HitZone.Torso => 1f,
            HitZone.Arm or HitZone.Leg => .7f,
            _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "Unknown hit zone.")
        };

        internal bool HasValidIdentity =>
            !string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(displayName) &&
            Enum.IsDefined(typeof(WeaponType), weaponType) && Enum.IsDefined(typeof(WeaponFireMode), fireMode);

        void OnValidate()
        {
            id = id?.Trim();
            displayName = displayName?.Trim();
            muzzlePath = muzzlePath?.Trim() ?? "";
            stats = stats.Validated();

            if (!HasValidIdentity)
                Debug.LogWarning("Set an ID, display name, valid weapon type and fire mode.", this);
        }
    }
}
