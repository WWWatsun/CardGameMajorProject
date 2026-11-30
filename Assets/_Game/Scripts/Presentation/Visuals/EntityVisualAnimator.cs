using UnityEngine;
using DG.Tweening;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Interfaces;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.UI;

namespace Game.Presentation.Visuals
{
    /// <summary>
    /// Handles procedural DOTween animations for 2D World entities (Player, Boss).
    /// Built for clean transition: if an Animator component is attached in the future,
    /// it triggers Animator parameters instead of / in addition to DOTween animations.
    /// </summary>
    public class EntityVisualAnimator : MonoBehaviour
    {
        [Header("Animator Support (Future Replacement)")]
        [Tooltip("Optional Animator component. If assigned, triggers will be forwarded here.")]
        [SerializeField] private Animator animator;
        [Tooltip("If true, also plays procedural DOTween movement/squash even when Animator is present.")]
        [SerializeField] private bool useProceduralTweenWithAnimator = false;

        [Header("Visual Components")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Tween Animation Settings")]
        [SerializeField] private float lungeDistance = 0.8f;
        [SerializeField] private float castDuration = 0.35f;
        [SerializeField] private Color hitColor = new Color(1f, 0.3f, 0.3f, 1f);

        [Header("Damage Popup")]
        [SerializeField] private DamagePopup damagePopupPrefab;
        [SerializeField] private Vector3 damagePopupOffset = new Vector3(0f, 1.1f, 0f);
        [SerializeField] private Color defaultDamageColor = new Color(1f, 0.85f, 0.25f, 1f);
        [SerializeField] private Color shieldDamageColor = new Color(0.7f, 0.7f, 0.75f, 1f);

        private Vector3 _initialLocalPosition;
        private Vector3 _initialScale;
        private Color _initialColor;

        private CombatEntityBase _combatEntity;
        private Tween _colorTween;
        private bool _isPlayingCastTween = false;
        private float _lastCastAnimTime = -10f;
        private int _lastKnownHp;
        private int _lastKnownShield;
        private bool HasValidAnimator => animator != null && animator.runtimeAnimatorController != null;

        public bool RecentlyPlayedCastAnimation(float windowSeconds = 0.25f) => (Time.unscaledTime - _lastCastAnimTime) <= windowSeconds;
        public void SetBaseLocalPosition(Vector3 localPos) { _initialLocalPosition = localPos; }

        private void Awake()
        {
            _initialLocalPosition = transform.localPosition;
            _initialScale = transform.localScale;

            _combatEntity = GetComponent<CombatEntityBase>() ?? GetComponentInParent<CombatEntityBase>();
            if (_initialScale == Vector3.zero || _initialScale.x > 10f)
            {
                _initialScale = (_combatEntity is BossCombatEntity) ? new Vector3(2.2f, 2.2f, 1f) : new Vector3(1.6f, 1.6f, 1f);
                transform.localScale = _initialScale;
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (spriteRenderer != null)
            {
                _initialColor = spriteRenderer.color;
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        private void Start()
        {
            HookEntityEvents();
        }

        private void OnDestroy()
        {
            UnhookEntityEvents();
            KillAllTweens();
        }

        public void BindCombatEntity(CombatEntityBase entity)
        {
            UnhookEntityEvents();
            _combatEntity = entity;
            if (_combatEntity != null)
            {
                HookEntityEvents();
            }
        }

        private void HookEntityEvents()
        {
            if (_combatEntity != null)
            {
                _lastKnownHp = _combatEntity.CurrentHp;
                _lastKnownShield = _combatEntity.CurrentShield;
                _combatEntity.OnHealthChanged += HandleHealthChanged;
                _combatEntity.OnShieldChanged += HandleShieldChanged;
                _combatEntity.OnDamageTaken += HandleDamageTaken;
                _combatEntity.OnDeath += HandleDeath;
            }

            // Only hook Card Played if this entity is the local PlayerCombatEntity (not a RemotePlayerCombatVisual clone)
            if (_combatEntity != null && _combatEntity is PlayerCombatEntity && _combatEntity.GetComponent<Game.Gameplay.Combat.Visuals.RemotePlayerCombatVisual>() == null)
            {
                var deckController = _combatEntity.GetComponent<PlayerDeckController>() ?? FindFirstObjectByType<PlayerDeckController>();
                if (deckController != null)
                {
                    deckController.OnCardPlayed += HandleCardPlayed;
                }
            }

            // If this is the Boss, listen to Boss attack event
            if (_combatEntity != null && _combatEntity is BossCombatEntity boss)
            {
                boss.OnAttackTriggered += HandleBossAttack;
                boss.OnAoeAttackTriggered += HandleBossAoeAttack;
                boss.OnBreakStarted += HandleBossBreakStarted;
                boss.OnBreakRecovered += HandleBossBreakRecovered;
            }

            // If this is an Enemy, listen to Enemy attack and break events
            if (_combatEntity != null && _combatEntity is EnemyCombatEntity enemy)
            {
                enemy.OnAttackTriggered += HandleBossAttack;
                enemy.OnBreakStarted += HandleBossBreakStarted;
                enemy.OnBreakRecovered += HandleBossBreakRecovered;
            }
        }

        private void UnhookEntityEvents()
        {
            if (_combatEntity != null)
            {
                _combatEntity.OnHealthChanged -= HandleHealthChanged;
                _combatEntity.OnShieldChanged -= HandleShieldChanged;
                _combatEntity.OnDamageTaken -= HandleDamageTaken;
                _combatEntity.OnDeath -= HandleDeath;
            }

            var deckController = FindFirstObjectByType<PlayerDeckController>();
            if (deckController != null)
            {
                deckController.OnCardPlayed -= HandleCardPlayed;
            }

            if (_combatEntity != null && _combatEntity is BossCombatEntity boss)
            {
                boss.OnAttackTriggered -= HandleBossAttack;
                boss.OnAoeAttackTriggered -= HandleBossAoeAttack;
                boss.OnBreakStarted -= HandleBossBreakStarted;
                boss.OnBreakRecovered -= HandleBossBreakRecovered;
            }

            if (_combatEntity != null && _combatEntity is EnemyCombatEntity enemy)
            {
                enemy.OnAttackTriggered -= HandleBossAttack;
                enemy.OnBreakStarted -= HandleBossBreakStarted;
                enemy.OnBreakRecovered -= HandleBossBreakRecovered;
            }
        }

        #region Event Handlers

        private void HandleCardPlayed(RuntimeCard card, EffectContext context)
        {
            if (_combatEntity == null || _combatEntity.GetComponent<Game.Gameplay.Combat.Visuals.RemotePlayerCombatVisual>() != null) return;
            PlayCardCastAnimation(card, context?.PrimaryTarget);
        }

        private void HandleBossAttack(ICombatEntity target)
        {
            PlayBossAttackAnimation(target);
        }

        private void HandleBossAoeAttack(int aoeDamage)
        {
            PlayBossAoeAnimation();
        }

        private void HandleHealthChanged(int current, int max)
        {
            _lastKnownHp = current;
        }

        private void HandleShieldChanged(int newShield)
        {
            int shieldLost = _lastKnownShield - newShield;
            _lastKnownShield = newShield;

            if (shieldLost > 0)
            {
                SpawnDamagePopup(shieldLost, isShieldDamage: true);
            }
        }

        private void HandleDamageTaken(DamageInfo info)
        {
            PlayHitReaction();

            if (_combatEntity == null) return;

            int hpLost = Mathf.Max(0, _lastKnownHp - _combatEntity.CurrentHp);
            _lastKnownHp = _combatEntity.CurrentHp;

            if (hpLost > 0)
            {
                SpawnDamagePopup(hpLost, isShieldDamage: false);
            }
        }

        private void SpawnDamagePopup(int amount, bool isShieldDamage)
        {
            Vector3 jitter = new Vector3(Random.Range(-0.25f, 0.25f), isShieldDamage ? 0.2f : 0f, 0f);
            Color tint = isShieldDamage ? shieldDamageColor : defaultDamageColor;
            DamagePopup.Spawn(damagePopupPrefab, transform.position + damagePopupOffset + jitter, amount, tint);
        }

        private void HandleDeath()
        {
            PlayDeathAnimation();
        }

        private void HandleBossBreakStarted()
        {
            // Tint boss bluish-grey when broken
            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                _colorTween = spriteRenderer.DOColor(new Color(0.6f, 0.7f, 0.9f, 0.75f), 0.3f);
            }
            transform.DOShakePosition(0.4f, 0.2f, 15);
        }

        private void HandleBossBreakRecovered()
        {
            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                _colorTween = spriteRenderer.DOColor(_initialColor, 0.3f);
            }
            KillTransformTweens();
            transform.DOPunchScale(Vector3.one * 0.2f, 0.3f).OnComplete(() =>
            {
                transform.localScale = _initialScale;
            });
        }

        #endregion

        #region Procedural DOTween Animations

        /// <summary>
        /// Plays cast animation when player plays a card.
        /// Lunges towards the target (or forward to the right), squashes and bounces back.
        /// </summary>
        public void PlayCardCastAnimation(RuntimeCard card, ICombatEntity target)
        {
            _lastCastAnimTime = Time.unscaledTime;

            // If Animator is present, trigger Cast animation
            if (HasValidAnimator)
            {
                string triggerName = card?.Data != null && !string.IsNullOrEmpty(card.Data.AnimationTriggerName)
                    ? card.Data.AnimationTriggerName
                    : "CastSpell";

                animator.SetTrigger(triggerName);

                if (!useProceduralTweenWithAnimator) return;
            }

            if (!_isPlayingCastTween)
            {
                _initialLocalPosition = transform.localPosition;
            }
            KillTransformTweens();

            if (_initialScale == Vector3.zero) _initialScale = transform.localScale;

            Vector3 delta = Vector3.zero;
            bool isTargetValid = target != null && (!(target is UnityEngine.Object uo) || uo != null);
            if (isTargetValid && target.Transform != null)
            {
                delta = target.Position - transform.position;
            }

            Vector3 lungeTarget = delta.sqrMagnitude > 0.01f
                ? _initialLocalPosition + delta.normalized * lungeDistance
                : _initialLocalPosition + Vector3.up * (lungeDistance * 0.65f);

            _isPlayingCastTween = true;
            Sequence castSeq = DOTween.Sequence();

            // 1. Squash anticipation
            castSeq.Append(transform.DOScale(new Vector3(_initialScale.x * 1.2f, _initialScale.y * 0.8f, _initialScale.z), 0.08f).SetEase(Ease.OutQuad));

            // 2. Lunge forward (or hop up for self-cast) + stretch
            castSeq.Append(transform.DOLocalMove(lungeTarget, castDuration * 0.4f).SetEase(Ease.OutQuad));
            castSeq.Join(transform.DOScale(new Vector3(_initialScale.x * 0.9f, _initialScale.y * 1.15f, _initialScale.z), castDuration * 0.3f));

            // 3. Return to base position with spring bounce
            castSeq.Append(transform.DOLocalMove(_initialLocalPosition, castDuration * 0.5f).SetEase(Ease.OutBack));
            castSeq.Join(transform.DOScale(_initialScale, castDuration * 0.5f).SetEase(Ease.OutBack));
            castSeq.OnComplete(() =>
            {
                _isPlayingCastTween = false;
                transform.localPosition = _initialLocalPosition;
                transform.localScale = _initialScale;
            });
            castSeq.OnKill(() =>
            {
                _isPlayingCastTween = false;
            });

            // Subtle flash tint
            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                spriteRenderer.color = Color.white;
                _colorTween = spriteRenderer.DOColor(_initialColor, castDuration);
            }
        }

        public void PlaySupportEffectReaction(Color tintColor)
        {
            if (_initialScale == Vector3.zero) _initialScale = transform.localScale;
            transform.DOPunchScale(Vector3.one * 0.16f, 0.28f, 6, 0.5f).OnComplete(() =>
            {
                transform.localScale = _initialScale;
            });

            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                spriteRenderer.color = tintColor;
                _colorTween = spriteRenderer.DOColor(_initialColor, 0.35f);
            }
        }

        /// <summary>
        /// Plays attack animation for the Boss.
        /// Lunges towards player to the left and returns.
        /// </summary>
        public void PlayBossAttackAnimation(ICombatEntity target)
        {
            if (HasValidAnimator)
            {
                animator.SetTrigger("Attack");
                if (!useProceduralTweenWithAnimator) return;
            }

            KillTransformTweens();

            Vector3 attackDir = Vector3.left;
            if (target != null && target.Transform != null)
            {
                attackDir = (target.Position - transform.position).normalized;
            }

            Vector3 strikePos = _initialLocalPosition + attackDir * (lungeDistance * 1.5f);

            Sequence atkSeq = DOTween.Sequence();

            // 1. Wind back away from target
            atkSeq.Append(transform.DOLocalMove(_initialLocalPosition - attackDir * 0.3f, 0.15f).SetEase(Ease.OutQuad));

            // 2. Powerful forward slam strike
            atkSeq.Append(transform.DOLocalMove(strikePos, 0.12f).SetEase(Ease.InQuad));
            atkSeq.Join(transform.DOPunchScale(Vector3.one * 0.25f, 0.2f));

            // 3. Recover to base position
            atkSeq.Append(transform.DOLocalMove(_initialLocalPosition, 0.35f).SetEase(Ease.OutBack));
            atkSeq.Join(transform.DOScale(_initialScale, 0.25f));
            atkSeq.OnComplete(() =>
            {
                transform.localPosition = _initialLocalPosition;
                transform.localScale = _initialScale;
            });
        }

        /// <summary>
        /// Plays full party AOE ground slam animation for the Boss.
        /// </summary>
        public void PlayBossAoeAnimation()
        {
            if (HasValidAnimator)
            {
                animator.SetTrigger("Attack");
                if (!useProceduralTweenWithAnimator) return;
            }

            KillTransformTweens();
            DG.Tweening.Sequence aoeSeq = DG.Tweening.DOTween.Sequence();

            // 1. Phóng to và nhảy lên nạp năng lượng
            aoeSeq.Append(transform.DOScale(new Vector3(_initialScale.x * 1.35f, _initialScale.y * 1.35f, _initialScale.z), 0.2f).SetEase(DG.Tweening.Ease.OutQuad));
            aoeSeq.Join(transform.DOLocalMoveY(_initialLocalPosition.y + 0.6f, 0.2f).SetEase(DG.Tweening.Ease.OutQuad));

            // 2. Giậm mạnh xuống sàn + shockwave squash
            aoeSeq.Append(transform.DOScale(new Vector3(_initialScale.x * 1.4f, _initialScale.y * 0.7f, _initialScale.z), 0.12f).SetEase(DG.Tweening.Ease.InQuad));
            aoeSeq.Join(transform.DOLocalMoveY(_initialLocalPosition.y, 0.12f).SetEase(DG.Tweening.Ease.InQuad));

            // 3. Rung chấn và trở về bình thường
            aoeSeq.Append(transform.DOShakePosition(0.35f, 0.35f, 20));
            aoeSeq.Append(transform.DOScale(_initialScale, 0.2f).SetEase(DG.Tweening.Ease.OutBack));
            aoeSeq.OnComplete(() =>
            {
                transform.localPosition = _initialLocalPosition;
                transform.localScale = _initialScale;
            });

            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                spriteRenderer.color = new Color(1f, 0.35f, 0.35f, 1f);
                _colorTween = spriteRenderer.DOColor(_initialColor, 0.5f);
            }
        }

        /// <summary>
        /// Reaction when entity takes damage (hit flash and shake).
        /// </summary>
        public void PlayHitReaction()
        {
            if (HasValidAnimator)
            {
                animator.SetTrigger("Hit");
                if (!useProceduralTweenWithAnimator) return;
            }

            // Quick color flash
            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                spriteRenderer.color = hitColor;
                _colorTween = spriteRenderer.DOColor(_initialColor, 0.25f);
            }

            // Wobble / shake
            KillTransformTweens();
            transform.DOShakePosition(0.2f, new Vector3(0.18f, 0.18f, 0f), 16, 90f)
                .OnComplete(() => transform.localPosition = _initialLocalPosition);
        }

        /// <summary>
        /// Reaction on defeat.
        /// </summary>
        public void PlayDeathAnimation()
        {
            if (HasValidAnimator)
            {
                animator.SetTrigger("Die");
                if (!useProceduralTweenWithAnimator) return;
            }

            KillAllTweens();

            Sequence deathSeq = DOTween.Sequence();
            deathSeq.Append(transform.DOScale(Vector3.zero, 0.5f).SetEase(Ease.InBack));
            if (spriteRenderer != null)
            {
                deathSeq.Join(spriteRenderer.DOFade(0f, 0.45f));
            }
        }

        private void KillTransformTweens()
        {
            transform.DOKill();
            transform.localPosition = _initialLocalPosition;
            transform.localScale = _initialScale;
        }

        public void KillAllTweens()
        {
            KillTransformTweens();
            _colorTween?.Kill();
        }

        /// <summary>
        /// Khôi phục trạng thái hiển thị chuẩn (vị trí, kích thước, màu sắc) cho thực thể khi hồi sinh hoặc khi nhận Server Reconciliation.
        /// </summary>
        public void ResetVisualState(bool forceRevive = false)
        {
            KillAllTweens();
            transform.localPosition = _initialLocalPosition;
            transform.localScale = _initialScale;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = _initialColor;
            }
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Gán màu sắc chuẩn mới cho thực thể (ví dụ phân biệt các người chơi P1 xanh, P2 cam).
        /// Đảm bảo màu này được giữ nguyên ngay cả sau khi trúng đòn (hit flash) hoặc lướt tung chiêu.
        /// </summary>
        public void SetBaseColor(Color newBaseColor)
        {
            if (_initialColor == newBaseColor && spriteRenderer != null) return;
            _initialColor = newBaseColor;
            if (spriteRenderer != null)
            {
                _colorTween?.Kill();
                spriteRenderer.color = newBaseColor;
            }
        }

        #endregion
    }
}
