using System;

namespace HolyWar.Gameplay
{
    public sealed class WeaponController
    {
        public WeaponDefinition Definition { get; }
        public WeaponStats Stats { get; }
        public WeaponRuntimeState State { get; }

        // Loadouts can pass adjusted stats by value while all instances still share the asset.
        public WeaponController(WeaponDefinition definition, WeaponStats? effectiveStats = null)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!definition.HasValidIdentity)
                throw new ArgumentException("The weapon definition has invalid identity or mode data.", nameof(definition));

            Stats = effectiveStats ?? definition.Stats;
            if (!Stats.Equals(Stats.Validated()))
            {
                string parameter = effectiveStats.HasValue ? nameof(effectiveStats) : nameof(definition);
                throw new ArgumentOutOfRangeException(parameter, "The weapon has invalid stats.");
            }

            Definition = definition;
            State = new WeaponRuntimeState(Stats.MagazineCapacity);
        }

        public bool TryConsumeRound(double now)
        {
            ValidateTime(now);
            if (State.IsReloading || State.RoundsInMagazine == 0 || now < State.NextShotAt)
                return false;

            State.RoundsInMagazine--;
            State.NextShotAt = now + 60d / Stats.RoundsPerMinute;
            return true;
        }

        public bool TryStartReload(double now)
        {
            ValidateTime(now);
            if (State.IsReloading || State.RoundsInMagazine == Stats.MagazineCapacity)
                return false;

            State.ReloadEndsAt = now + Stats.ReloadSeconds;
            return true;
        }

        // Returns the number of rounds the caller should deduct from its reserve.
        public int TryCompleteReload(double now, int availableRounds)
        {
            ValidateTime(now);
            if (availableRounds < 0) throw new ArgumentOutOfRangeException(nameof(availableRounds));
            if (State.ReloadEndsAt is not double endsAt || now < endsAt)
                return 0;

            int loaded = Math.Min(Stats.MagazineCapacity - State.RoundsInMagazine, availableRounds);
            State.RoundsInMagazine += loaded;
            State.ReloadEndsAt = null;
            return loaded;
        }

        public void CancelReload() => State.ReloadEndsAt = null;

        static void ValidateTime(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || now < 0)
                throw new ArgumentOutOfRangeException(nameof(now));
        }
    }
}
