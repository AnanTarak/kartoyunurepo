using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>Puts a hand unit on the board and fires its on-play passive.</summary>
    sealed class SummonAction : IGameAction
    {
        readonly UnitCard _unit;
        readonly int _slot;

        public SummonAction(UnitCard unit, int slot)
        {
            _unit = unit;
            _slot = slot;
        }

        public void Execute(MatchContext context)
        {
            var player = context.State[_unit.Owner];
            player.Hand.Remove(_unit);
            _unit.Reset(_unit.Owner);
            _unit.Protection = context.State.Config.DeployProtection;
            player.Board[_slot] = _unit;
            context.Events.Publish(new UnitSummoned(player.Side, _unit.Id, _unit.Definition.Id, _slot));

            if (_unit.Has(PassiveType.BoardWipeSelfDamage))
                WipeEnemyBoard(context, player.Side);
        }

        void WipeEnemyBoard(MatchContext context, PlayerSide side)
        {
            // Paid first: if the oil kills its own player, the match ends before the wipe.
            context.Queue.Enqueue(new DamagePlayerAction(side, _unit.Passive.WipeCost(context.State[side].PlayerHp), DamageKind.BoardWipe));
            context.Queue.Enqueue(new BoardWipeAction(_unit.Id, side.Opponent()));
        }
    }

    sealed class BoardWipeAction : IGameAction
    {
        readonly int _sourceId;
        readonly PlayerSide _wipedSide;

        public BoardWipeAction(int sourceId, PlayerSide wipedSide)
        {
            _sourceId = sourceId;
            _wipedSide = wipedSide;
        }

        public void Execute(MatchContext context)
        {
            context.Events.Publish(new BoardWiped(_sourceId, _wipedSide));
            foreach (var unit in context.State[_wipedSide].Board)
                if (unit != null)
                    context.Queue.Enqueue(new KillUnitAction(unit, DamageKind.BoardWipe));
        }
    }
}
