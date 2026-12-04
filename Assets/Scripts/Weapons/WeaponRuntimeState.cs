namespace HolyWar.Gameplay
{
    public sealed class WeaponRuntimeState
    {
        public int RoundsInMagazine { get; internal set; }
        public bool IsReloading => ReloadEndsAt.HasValue;
        internal double NextShotAt { get; set; }
        internal double? ReloadEndsAt { get; set; }

        internal WeaponRuntimeState(int magazineCapacity) => RoundsInMagazine = magazineCapacity;
    }
}
