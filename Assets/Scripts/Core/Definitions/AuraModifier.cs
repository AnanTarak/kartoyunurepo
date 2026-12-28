using System;

namespace PatatesJoe.Core
{
    /// <summary>Who an aura reaches, seen from the unit it comes from.</summary>
    public enum AuraTarget
    {
        Source,
        /// <summary>Every other unit of the group on the source's side.</summary>
        GroupAllies
    }

    /// <summary>One line of an active world state: multiplies base attack and base max HP while the state lasts.</summary>
    public readonly struct AuraModifier
    {
        public readonly AuraTarget Target;
        public readonly double Multiplier;
        /// <summary>Synergy group id. Only GroupAllies asks for it.</summary>
        public readonly string GroupId;

        public AuraModifier(AuraTarget target, double multiplier, string groupId = null)
        {
            if (multiplier <= 0) throw new ArgumentOutOfRangeException(nameof(multiplier));
            Target = target;
            Multiplier = multiplier;
            GroupId = groupId;
        }
    }
}
