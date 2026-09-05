using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_Summon", menuName = "Game/Cards/Effects/Summon Effect", order = 15)]
    public class SummonEffectSO : CardEffectSO
    {
        [SerializeField] private GameObject summonPrefab;
        [Tooltip("Lifetime of the summoned object in seconds (0 = persistent until destroyed)")]
        [SerializeField] private float duration = 10f;

        public GameObject SummonPrefab => summonPrefab;
        public float Duration => duration;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (summonPrefab == null) return;

            Vector3 spawnPosition = context.AimPosition;
            if (spawnPosition == Vector3.zero && caster != null)
            {
                spawnPosition = caster.Position + caster.Transform.forward * 2f;
            }

            GameObject spawned = Object.Instantiate(summonPrefab, spawnPosition, Quaternion.identity);
            if (duration > 0f)
            {
                Object.Destroy(spawned, duration);
            }
        }
    }
}
