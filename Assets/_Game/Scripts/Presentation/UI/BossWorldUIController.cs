using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Game.Gameplay.Combat.Entities;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Overhead floating World-Space UI controller for the Boss.
    /// Displays Boss HP bar, Break Gauge (stagger status), and Attack Timer countdown.
    /// Supports both BossCombatEntity and dynamic EnemyCombatEntity (WaveCombat).
    /// </summary>
    public class BossWorldUIController : MonoBehaviour
    {
        [Header("Boss Entity")]
        [SerializeField] private BossCombatEntity bossEntity;
        [SerializeField] private EnemyCombatEntity enemyEntity;

        [Header("HP Bar")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpText;
        [SerializeField] private TextMeshProUGUI nameText;

        [Header("Break Gauge Bar")]
        [SerializeField] private Image breakFillImage;
        [SerializeField] private TextMeshProUGUI breakText;
        [SerializeField] private Color normalBreakColor = new Color(0.95f, 0.75f, 0.15f, 1f); // Golden Yellow
        [SerializeField] private Color brokenColor = new Color(0.4f, 0.8f, 1f, 1f); // Frozen Cyan

        [Header("Attack Timer")]
        [SerializeField] private Image attackFillImage;
        [SerializeField] private TextMeshProUGUI attackTimerText;

        private Tween _hpTween;
        private Tween _breakTween;
        private Tween _brokenPulseTween;

        public BossCombatEntity BossEntity => bossEntity;
        public EnemyCombatEntity EnemyEntity => enemyEntity;

        private void Awake()
        {
            if (bossEntity == null)
            {
                bossEntity = GetComponentInParent<BossCombatEntity>();
            }
            if (enemyEntity == null)
            {
                enemyEntity = GetComponentInParent<EnemyCombatEntity>();
            }
        }

        private void Start()
        {
            if (bossEntity != null)
            {
                BindEntity(bossEntity);
            }
            else if (enemyEntity != null)
            {
                BindEntity(enemyEntity);
            }
        }

        public void BindEntity(BossCombatEntity entity)
        {
            UnbindAll();
            bossEntity = entity;
            if (bossEntity != null)
            {
                bossEntity.OnHealthChanged += HandleHpChanged;
                bossEntity.OnBreakGaugeChanged += HandleBreakGaugeChanged;
                bossEntity.OnBreakStarted += HandleBreakStarted;
                bossEntity.OnBreakRecovered += HandleBreakRecovered;
                bossEntity.OnAttackTimerUpdated += HandleAttackTimerUpdated;

                if (nameText != null)
                {
                    nameText.text = bossEntity.EntityName;
                }

                UpdateHp(bossEntity.CurrentHp, bossEntity.MaxHp, immediate: true);
                UpdateBreak(bossEntity.CurrentBreakGauge, bossEntity.MaxBreakGauge, immediate: true);
                HandleAttackTimerUpdated(bossEntity.CurrentAttackTimer, bossEntity.AttackInterval);
            }
        }

        public void BindEntity(EnemyCombatEntity entity)
        {
            UnbindAll();
            enemyEntity = entity;
            if (enemyEntity != null)
            {
                enemyEntity.OnHealthChanged += HandleHpChanged;
                enemyEntity.OnBreakGaugeChanged += HandleBreakGaugeChanged;
                enemyEntity.OnBreakStarted += HandleBreakStarted;
                enemyEntity.OnBreakRecovered += HandleBreakRecovered;
                enemyEntity.OnAttackTimerUpdated += HandleAttackTimerUpdated;

                if (nameText != null)
                {
                    nameText.text = enemyEntity.EntityName;
                }

                UpdateHp(enemyEntity.CurrentHp, enemyEntity.MaxHp, immediate: true);
                UpdateBreak(enemyEntity.CurrentBreakGauge, enemyEntity.MaxBreakGauge, immediate: true);
                HandleAttackTimerUpdated(enemyEntity.AttackTimerRemaining, enemyEntity.AttackInterval);
            }
        }

        private void UnbindAll()
        {
            if (bossEntity != null)
            {
                bossEntity.OnHealthChanged -= HandleHpChanged;
                bossEntity.OnBreakGaugeChanged -= HandleBreakGaugeChanged;
                bossEntity.OnBreakStarted -= HandleBreakStarted;
                bossEntity.OnBreakRecovered -= HandleBreakRecovered;
                bossEntity.OnAttackTimerUpdated -= HandleAttackTimerUpdated;
                bossEntity = null;
            }

            if (enemyEntity != null)
            {
                enemyEntity.OnHealthChanged -= HandleHpChanged;
                enemyEntity.OnBreakGaugeChanged -= HandleBreakGaugeChanged;
                enemyEntity.OnBreakStarted -= HandleBreakStarted;
                enemyEntity.OnBreakRecovered -= HandleBreakRecovered;
                enemyEntity.OnAttackTimerUpdated -= HandleAttackTimerUpdated;
                enemyEntity = null;
            }
        }

        /// <summary>
        /// Ép buộc làm mới toàn bộ giao diện Boss (HP bar, Break bar, Text) từ Server Snapshot.
        /// </summary>
        public void ForceRefreshUI(int hp, int maxHp, float breakGauge, float maxBreak, float atkTimer = -1f, float atkInterval = -1f)
        {
            gameObject.SetActive(true);
            if (transform.parent != null && !transform.parent.gameObject.activeSelf)
            {
                transform.parent.gameObject.SetActive(true);
            }

            string displayName = bossEntity != null ? bossEntity.EntityName : (enemyEntity != null ? enemyEntity.EntityName : string.Empty);
            if (nameText != null && !string.IsNullOrEmpty(displayName))
            {
                nameText.text = displayName;
            }

            UpdateHp(hp, maxHp, immediate: true);
            UpdateBreak(breakGauge, maxBreak, immediate: true);

            if (atkTimer >= 0f && atkInterval > 0f)
            {
                HandleAttackTimerUpdated(atkTimer, atkInterval);
            }
        }

        private void OnDestroy()
        {
            UnbindAll();
            _hpTween?.Kill();
            _breakTween?.Kill();
            _brokenPulseTween?.Kill();
        }

        private void HandleHpChanged(int current, int max)
        {
            UpdateHp(current, max, immediate: false);
        }

        private void HandleBreakGaugeChanged(float current, float max)
        {
            UpdateBreak(current, max, immediate: false);
        }

        private void HandleBreakStarted()
        {
            if (breakFillImage != null)
            {
                breakFillImage.color = brokenColor;
                _brokenPulseTween?.Kill();
                _brokenPulseTween = breakFillImage.DOFade(0.4f, 0.3f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine);
            }

            if (attackTimerText != null)
            {
                attackTimerText.text = "<color=#66CCFF>STAGGERED!</color>";
            }

            if (attackFillImage != null)
            {
                attackFillImage.fillAmount = 0f;
            }
        }

        private void HandleBreakRecovered()
        {
            _brokenPulseTween?.Kill();

            if (breakFillImage != null)
            {
                breakFillImage.color = normalBreakColor;
            }

            float t = bossEntity != null ? bossEntity.CurrentAttackTimer : (enemyEntity != null ? enemyEntity.AttackTimerRemaining : 0f);
            if (attackTimerText != null)
            {
                attackTimerText.text = $"Attack in: {Mathf.Max(0f, t):F1}s";
            }
        }

        private void HandleAttackTimerUpdated(float currentTimer, float interval)
        {
            bool isBroken = (bossEntity != null && bossEntity.IsBroken) || (enemyEntity != null && enemyEntity.IsBroken);
            if (isBroken)
            {
                float remBreak = bossEntity != null ? bossEntity.BreakTimer : (enemyEntity != null ? enemyEntity.BreakTimer : 0f);
                if (breakText != null)
                {
                    breakText.text = $"<color=#66CCFF>BROKEN! ({Mathf.Max(0f, remBreak):F1}s)</color>";
                }
                if (attackTimerText != null)
                {
                    attackTimerText.text = "<color=#66CCFF>STAGGERED!</color>";
                }
                if (attackFillImage != null)
                {
                    attackFillImage.fillAmount = 0f;
                }
                return;
            }

            if (attackFillImage != null && interval > 0f)
            {
                // Fill up towards attack
                float progress = 1f - Mathf.Clamp01(currentTimer / interval);
                attackFillImage.fillAmount = progress;
            }

            if (attackTimerText != null)
            {
                attackTimerText.text = $"Attack in: {Mathf.Max(0f, currentTimer):F1}s";
            }
        }

        private void UpdateHp(int current, int max, bool immediate)
        {
            float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (hpFillImage != null)
            {
                _hpTween?.Kill();
                if (immediate)
                {
                    hpFillImage.fillAmount = ratio;
                }
                else
                {
                    _hpTween = hpFillImage.DOFillAmount(ratio, 0.25f).SetEase(Ease.OutQuad);
                }
            }

            if (hpText != null)
            {
                hpText.text = $"{current} / {max}";
            }
        }

        private void UpdateBreak(float current, float max, bool immediate)
        {
            bool isBroken = (bossEntity != null && bossEntity.IsBroken) || (enemyEntity != null && enemyEntity.IsBroken);
            if (isBroken) return;

            // Nếu là EnemyCombatEntity: Server tích lũy từ 0 lên Max. Hiển thị Break Shield còn lại = Max - Current
            float displayBreak = (enemyEntity != null) ? Mathf.Max(0f, max - current) : current;
            float ratio = max > 0 ? Mathf.Clamp01(displayBreak / max) : 0f;

            if (breakFillImage != null)
            {
                _breakTween?.Kill();
                if (immediate)
                {
                    breakFillImage.fillAmount = ratio;
                }
                else
                {
                    _breakTween = breakFillImage.DOFillAmount(ratio, 0.2f).SetEase(Ease.OutQuad);
                }
            }

            if (breakText != null)
            {
                breakText.text = $"BREAK: {Mathf.CeilToInt(displayBreak)} / {Mathf.CeilToInt(max)}";
            }
        }
    }
}
