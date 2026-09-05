using System.Collections.Generic;
using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards
{
    public class EffectContext
    {
        public ICombatEntity Caster { get; }
        public ICombatEntity PrimaryTarget { get; }
        public Vector3 AimPosition { get; }
        public Vector3 AimDirection { get; }
        public CardDataSO SourceCard { get; }
        public List<ICombatEntity> Targets { get; }

        public EffectContext(
            ICombatEntity caster,
            ICombatEntity primaryTarget,
            Vector3 aimPosition,
            Vector3 aimDirection,
            CardDataSO sourceCard = null,
            List<ICombatEntity> targets = null)
        {
            Caster = caster;
            PrimaryTarget = primaryTarget;
            AimPosition = aimPosition;
            AimDirection = aimDirection;
            SourceCard = sourceCard;
            Targets = targets ?? new List<ICombatEntity>();
            
            if (primaryTarget != null && !Targets.Contains(primaryTarget))
            {
                Targets.Add(primaryTarget);
            }
        }
    }
}
