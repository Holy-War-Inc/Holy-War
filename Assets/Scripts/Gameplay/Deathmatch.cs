using UnityEngine;

namespace HolyWar.Gameplay
{
    public enum MatchPhase { Loading, InProgress, PlayerDown, Completed }
    public enum MatchOutcome { Victory, Defeat, Draw }

    public sealed class Deathmatch
    {
        public const int MaxHealth = 3;
        public const float RespawnDelay = 3;
        public sealed class Fighter
        {
            public int Health { get; internal set; } = MaxHealth;
            public float ReadyAt { get; internal set; }
            public float RespawnAt { get; internal set; }
        }

        readonly Fighter[] fighters;
        readonly int limit;
        public int TeamSize { get; }
        public float Duration { get; }
        public float Elapsed { get; private set; }
        public int Allies { get; private set; }
        public int Enemies { get; private set; }
        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public MatchPhase Phase { get; private set; } = MatchPhase.Loading;
        public MatchOutcome Outcome => Allies == Enemies ? MatchOutcome.Draw :
            Allies > Enemies ? MatchOutcome.Victory : MatchOutcome.Defeat;
        public Fighter this[int index] => fighters[index];

        public Deathmatch(int teamSize, int scoreLimit, float seconds)
        {
            TeamSize = teamSize;
            limit = scoreLimit;
            Duration = seconds;
            fighters = new Fighter[2 * teamSize];
            for (int i = 0; i < fighters.Length; i++)
                fighters[i] = new Fighter { ReadyAt = i == 0 ? 0 : 1 + (i * 7 % 11) * .19f };
        }

        public void Start()
        {
            if (Phase == MatchPhase.Loading) Phase = MatchPhase.InProgress;
        }

        public void Advance(float seconds)
        {
            if (Phase == MatchPhase.Completed || Phase == MatchPhase.Loading) return;
            Elapsed = Mathf.Min(Duration, Elapsed + seconds);
            if (Elapsed >= Duration)
            {
                Phase = MatchPhase.Completed;
                return;
            }
            foreach (var fighter in fighters)
            {
                if (fighter.Health > 0 || fighter.RespawnAt > Elapsed) continue;
                Respawn(fighter);
            }
            Phase = fighters[0].Health == 0 ? MatchPhase.PlayerDown : MatchPhase.InProgress;
        }

        public bool Shoot(int attacker, int target)
        {
            if (Phase == MatchPhase.Completed || Phase == MatchPhase.Loading ||
                (attacker < TeamSize) == (target < TeamSize)) return false;
            var source = fighters[attacker];
            var victim = fighters[target];
            if (source.Health == 0 || victim.Health == 0 || source.ReadyAt > Elapsed) return false;
            source.ReadyAt = Elapsed + (attacker == 0 ? .32f : 2.4f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (target == 0 && DeveloperInvulnerable) return true;
#endif
            if (--victim.Health > 0) return true;
            Eliminate(attacker, target);
            return true;
        }

        void Respawn(Fighter fighter)
        {
            fighter.Health = MaxHealth;
            fighter.ReadyAt = Elapsed + .5f;
        }

        void Eliminate(int attacker, int target)
        {
            var victim = fighters[target];
            victim.Health = 0;
            victim.RespawnAt = Elapsed + RespawnDelay;
            if (attacker == 0) Kills++;
            if (target == 0)
            {
                Deaths++;
                Phase = MatchPhase.PlayerDown;
            }
            AddPoint(attacker < TeamSize);
        }

        void AddPoint(bool allies)
        {
            if (allies) Allies++;
            else Enemies++;
            if (Allies >= limit || Enemies >= limit) Phase = MatchPhase.Completed;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool DeveloperInvulnerable { get; set; }

        public void DeveloperHealPlayer()
        {
            if (Phase == MatchPhase.InProgress) fighters[0].Health = MaxHealth;
        }

        public void DeveloperDownPlayer()
        {
            if (Phase == MatchPhase.InProgress) Eliminate(TeamSize, 0);
        }

        public void DeveloperRespawnPlayer()
        {
            if (Phase != MatchPhase.PlayerDown) return;
            Respawn(fighters[0]);
            Phase = MatchPhase.InProgress;
        }

        public void DeveloperAddPoint(bool allies)
        {
            if (Phase == MatchPhase.InProgress || Phase == MatchPhase.PlayerDown) AddPoint(allies);
        }
#endif
    }
}
