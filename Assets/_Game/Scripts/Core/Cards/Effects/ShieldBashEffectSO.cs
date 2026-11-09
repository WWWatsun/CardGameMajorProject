using UnityEngine;
using Game.Core.Combat;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_ShieldBash", menuName = "Game/Cards/Effects/Shield Bash Effect", order = 11)]
    public class ShieldBashEffectSO : DamageEffectSO
    {
        [Tooltip("Maximum damage cap from shield value (e.g. 50). Set 0 for uncapped.")]
        [SerializeField] private int maxShieldCap = 50;

        public int MaxShieldCap => maxShieldCap;

        public override int GetDamage(int casterShield = 0)
        {
            int shieldDamage = maxShieldCap > 0 ? Mathf.Min(casterShield, maxShieldCap) : casterShield;
            return shieldDamage > 0 ? shieldDamage : Mathf.RoundToInt(baseValue);
        }
    }
}

