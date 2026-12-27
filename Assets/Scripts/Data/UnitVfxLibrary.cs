using System;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>Which effects a unit gets when its card names none: by passive first, then the default.</summary>
    [CreateAssetMenu(fileName = "UnitVfxLibrary", menuName = "Mashed!/Unit VFX Library")]
    public sealed class UnitVfxLibrary : ScriptableObject
    {
        [Serializable]
        public struct PassiveEntry
        {
            public PassiveType passive;
            public UnitVfx vfx;
        }

        [SerializeField] UnitVfx defaultVfx;
        [SerializeField] PassiveEntry[] byPassive = new PassiveEntry[0];

        public UnitVfx For(PotatoCardData card)
        {
            if (card.Vfx != null) return card.Vfx;
            var match = byPassive.FirstOrDefault(e => e.passive == card.PassiveType && card.PassiveType != PassiveType.None).vfx;
            return match != null ? match : defaultVfx;
        }
    }
}
