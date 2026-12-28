namespace PatatesJoe.Core
{
    /// <summary>One more own turn start for every FullMoon unit of the side. After enough of them the moon rises.</summary>
    sealed class CountMoonTurnsAction : IGameAction
    {
        readonly PlayerSide _side;

        public CountMoonTurnsAction(PlayerSide side) => _side = side;

        public void Execute(MatchContext context)
        {
            foreach (var unit in context.State[_side].Board)
            {
                if (unit == null || !unit.Has(PassiveType.FullMoon) || unit.MoonLit) continue;
                unit.MoonTurnsLived++;
                if (unit.MoonLit) context.Worlds.Begin(FullMoon(unit));
            }
        }

        static ActiveWorldState FullMoon(UnitCard unit) => new ActiveWorldState(WorldStateKind.FullMoon, unit,
            new AuraModifier(AuraTarget.Source, unit.Passive.MoonSelf),
            new AuraModifier(AuraTarget.GroupAllies, unit.Passive.MoonAllies, unit.Passive.MoonGroup));
    }

    /// <summary>For counter and cleanse cards. No card uses it yet.</summary>
    sealed class DispelWorldStateAction : IGameAction
    {
        readonly WorldStateKind _kind;

        public DispelWorldStateAction(WorldStateKind kind) => _kind = kind;

        public void Execute(MatchContext context) => context.Worlds.Dispel(_kind);
    }
}
