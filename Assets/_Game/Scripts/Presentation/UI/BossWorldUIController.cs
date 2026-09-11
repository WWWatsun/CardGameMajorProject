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
    /// </summary>
    public class BossWorldUIController : MonoBehaviour
    {
        [Header("Boss Entity")]
        [SerializeField] private BossCombatEntity bossEntity;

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

        private void Awake()
        {
            if (bossEntity == null)
            {
                bossEntity = GetComponentInParent<BossCombatEntity>();
            }
        }

        private void Start()
        {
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
            }
        }

        private void OnDestroy()
        {
            if (bossEntity != null)
            {
                bossEntity.OnHealthChanged -= HandleHpChanged;
                bossEntity.OnBreakGaugeChanged -= HandleBreakGaugeChanged;
                bossEntity.OnBreakStarted -= HandleBreakStarted;
                bossEntity.OnBreakRecovered -= HandleBreakRecovered;
                bossEntity.OnAttackTimerUpdated -= HandleAttackTimerUpdated;
            }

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
        }

        private void HandleAttackTimerUpdated(float currentTimer, float interval)
        {
            if (bossEntity != null && bossEntity.IsBroken)
            {
                if (breakText != null)
                {
                    breakText.text = $"<color=#66CCFF>BROKEN! ({bossEntity.BreakTimer:F1}s)</color>";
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
            if (bossEntity != null && bossEntity.IsBroken) return;

            float ratio = max > 0 ? Mathf.Clamp01(current / max) : 0f;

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
                breakText.text = $"BREAK: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }
    }
}
