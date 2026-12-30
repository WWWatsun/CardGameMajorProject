using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using Game.Core.Cards;
using Game.Core.Cards.Effects;
using Game.Core.Combat;
using Game.Core.Interfaces;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.UI;

namespace Game.Presentation.Visuals
{
    /// <summary>
    /// Handles 2D entity visual animations (Animator + procedural DOTween fallback).
    /// Supports shared AnimatorController + per-character AnimatorOverrideController with states:
    /// Idle, Attack1, Attack2, Attack3, Hurt, Defend, Death, plus persistent state parameters
    /// (IsDead, IsDefending, IsBroken).
    /// </summary>
    public class EntityVisualAnimator : MonoBehaviour
    {
        public static readonly int IdleStateHash = Animator.StringToHash("Idle");
        public static readonly int Attack1TriggerHash = Animator.StringToHash("Attack1");
        public static readonly int Attack2TriggerHash = Animator.StringToHash("Attack2");
        public static readonly int Attack3TriggerHash = Animator.StringToHash("Attack3");
        public static readonly int HurtTriggerHash = Animator.StringToHash("Hurt");
        public static readonly int DefendTriggerHash = Animator.StringToHash("Defend");
        public static readonly int IsDefendingBoolHash = Animator.StringToHash("IsDefending");
        public static readonly int IsDeadBoolHash = Animator.StringToHash("IsDead");
        public static readonly int IsBrokenBoolHash = Animator.StringToHash("IsBroken");

        private static readonly int[] AttackComboTriggerHashes =
        {
            Attack1TriggerHash,
            Attack2TriggerHash,
            Attack3TriggerHash
        };

        // Legacy fallback parameter hashes for older controllers
        private static readonly int LegacyAttackTriggerHash = Animator.StringToHash("Attack");
        private static readonly int LegacyHitTriggerHash = Animator.StringToHash("Hit");
        private static readonly int LegacyDieTriggerHash = Animator.StringToHash("Die");
        private static readonly int LegacyCastSpellTriggerHash = Animator.StringToHash("CastSpell");

        [Header("Animator Support")]
        [Tooltip("Animator component driving sprite frame clips (typically using an AnimatorOverrideController per character).")]
        [SerializeField] private Animator animator;
        [Tooltip("If true, also plays procedural DOTween movement/squash even when Animator is present.")]
        [SerializeField] private bool useProceduralTweenWithAnimator = false;

        [Header("Visual Components")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Tween Animation Settings")]
        [SerializeField] private float lungeDistance = 0.8f;
        [SerializeField] private float castDuration = 0.35f;
        [SerializeField] private Color hitColor = new Color(1f, 0.3f, 0.3f, 1f);
        [SerializeField] private Color defendColor = new Color(0.35f, 0.80f, 1f, 1f);

        [Header("Damage Popup")]
        [SerializeField] private DamagePopup damagePopupPrefab;
        [SerializeField] private Vector3 damagePopupOffset = new Vector3(0f, 1.1f, 0f);
        [SerializeField] private Color defaultDamageColor = new Color(1f, 0.85f, 0.25f, 1f);
        [SerializeField] private Color shieldDamageColor = new Color(0.7f, 0.7f, 0.75f, 1f);

        private Vector3 _initialLocalPosition;
        private Vector3 _initialScale;
        private Color _initialColor;

        private CombatEntityBase _combatEntity;
        private PlayerDeckController _boundDeckController;
        private Tween _colorTween;
        private bool _isPlayingCastTween = false;
        private bool _isPlayingHitTween = false;
        private float _lastCastAnimTime = -10f;
        private int _attackComboIndex = 0;
        private readonly List<int> _availableAttackComboIndices = new List<int> { 0, 1, 2 };
        private bool _isDead = false;
        private bool _isBroken = false;
        private int _lastKnownHp;
        private int _lastKnownShield;

        private RuntimeAnimatorController _cachedController;
        private readonly HashSet<int> _supportedParameters = new HashSet<int>();

        private bool HasValidAnimator => animator != null && animator.runtimeAnimatorController != null;

        public int CurrentAttackComboStep => _availableAttackComboIndices.Count > 0
            ? _availableAttackComboIndices[_attackComboIndex % _availableAttackComboIndices.Count] + 1
            : 1;
        public bool RecentlyPlayedCastAnimation(float windowSeconds = 0.25f) => (Time.unscaledTime - _lastCastAnimTime) <= windowSeconds;
        public void SetBaseLocalPosition(Vector3 localPos) { _initialLocalPosition = localPos; }
        public void ResetAttackCombo() { _attackComboIndex = 0; }

        /// <summary>
        /// Assigns a character-specific RuntimeAnimatorController (typically an AnimatorOverrideController)
        /// and syncs all persistent state parameters to match the bound CombatEntityBase.
        /// </summary>
        public void SetAnimatorController(RuntimeAnimatorController controller)
        {
            if (controller == null) return;
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
            if (animator == null) return;

            if (animator.runtimeAnimatorController != controller)
            {
                animator.runtimeAnimatorController = controller;
            }

            RebuildAnimatorParameterCache(force: true);
            SyncPersistentAnimatorState();
        }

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

            RebuildAnimatorParameterCache(force: true);
        }

        private void Start()
        {
            HookEntityEvents();
            SyncPersistentAnimatorState();
        }

        private void OnEnable()
        {
            if (HasValidAnimator && _supportedParameters.Count == 0)
            {
                RebuildAnimatorParameterCache(force: true);
                SyncPersistentAnimatorState();
            }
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
            SyncPersistentAnimatorState();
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
                _combatEntity.OnStatusChanged += HandleStatusChanged;
            }

            // Only hook Card Played if this entity is the local PlayerCombatEntity (not a RemotePlayerCombatVisual clone)
            if (_combatEntity != null && _combatEntity is PlayerCombatEntity && _combatEntity.GetComponent<Game.Gameplay.Combat.Visuals.RemotePlayerCombatVisual>() == null)
            {
                _boundDeckController = _combatEntity.GetComponent<PlayerDeckController>() ?? FindFirstObjectByType<PlayerDeckController>();
                if (_boundDeckController != null)
                {
                    _boundDeckController.OnCardPlayed += HandleCardPlayed;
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
                _combatEntity.OnStatusChanged -= HandleStatusChanged;
            }

            if (_boundDeckController != null)
            {
                _boundDeckController.OnCardPlayed -= HandleCardPlayed;
                _boundDeckController = null;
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

        #region Animator State & Parameter Helpers

        private void RebuildAnimatorParameterCache(bool force = false)
        {
            if (animator == null)
            {
                _cachedController = null;
                _supportedParameters.Clear();
                ResetAvailableAttackComboIndicesToDefault();
                return;
            }

            if (!force && _cachedController == animator.runtimeAnimatorController)
            {
                return;
            }

            if (animator.runtimeAnimatorController == null)
            {
                _cachedController = null;
                _supportedParameters.Clear();
                ResetAvailableAttackComboIndicesToDefault();
                return;
            }

            if (!animator.isInitialized)
            {
                if (!gameObject.activeInHierarchy)
                {
                    // Defer parameter caching until OnEnable when the GameObject becomes active
                    _cachedController = null;
                    _supportedParameters.Clear();
                    ResetAvailableAttackComboIndicesToDefault();
                    return;
                }

                // Force parameter metadata initialization if Animator has just received a controller
                animator.Rebind();
            }

            _cachedController = animator.runtimeAnimatorController;
            _supportedParameters.Clear();

            var parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                _supportedParameters.Add(parameters[i].nameHash);
            }

            RebuildAvailableAttackComboIndices();
        }

        private void ResetAvailableAttackComboIndicesToDefault()
        {
            _availableAttackComboIndices.Clear();
            _availableAttackComboIndices.Add(0);
            _availableAttackComboIndices.Add(1);
            _availableAttackComboIndices.Add(2);
            _attackComboIndex = 0;
        }

        private void RebuildAvailableAttackComboIndices()
        {
            _availableAttackComboIndices.Clear();

            bool[] hasParam = new bool[AttackComboTriggerHashes.Length];
            for (int i = 0; i < AttackComboTriggerHashes.Length; i++)
            {
                hasParam[i] = _supportedParameters.Contains(AttackComboTriggerHashes[i]);
            }

            if (_cachedController is AnimatorOverrideController aoc)
            {
                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                aoc.GetOverrides(overrides);

                bool[] hasOverride = new bool[AttackComboTriggerHashes.Length];
                bool anyOverrideSet = false;

                for (int i = 0; i < overrides.Count; i++)
                {
                    AnimationClip baseClip = overrides[i].Key;
                    AnimationClip overrideClip = overrides[i].Value;
                    if (baseClip == null || overrideClip == null) continue;

                    int attackIdx = ResolveAttackSlotIndexFromClipName(baseClip.name);
                    if (attackIdx >= 0 && attackIdx < hasOverride.Length)
                    {
                        hasOverride[attackIdx] = true;
                        anyOverrideSet = true;
                    }
                }

                if (anyOverrideSet)
                {
                    for (int i = 0; i < AttackComboTriggerHashes.Length; i++)
                    {
                        if (hasParam[i] && hasOverride[i])
                        {
                            _availableAttackComboIndices.Add(i);
                        }
                    }
                }
            }

            // Fallback: if not an AnimatorOverrideController (or no attack clips overridden yet), use all supported Attack1/2/3 parameters
            if (_availableAttackComboIndices.Count == 0)
            {
                for (int i = 0; i < AttackComboTriggerHashes.Length; i++)
                {
                    if (hasParam[i])
                    {
                        _availableAttackComboIndices.Add(i);
                    }
                }
            }

            if (_availableAttackComboIndices.Count == 0)
            {
                _availableAttackComboIndices.Add(0);
            }

            _attackComboIndex %= _availableAttackComboIndices.Count;
        }

        private static int ResolveAttackSlotIndexFromClipName(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return -1;
            string lower = clipName.ToLowerInvariant();
            if (lower.EndsWith("attack1") || lower.EndsWith("attack_1") || lower.EndsWith("atk1")) return 0;
            if (lower.EndsWith("attack2") || lower.EndsWith("attack_2") || lower.EndsWith("atk2")) return 1;
            if (lower.EndsWith("attack3") || lower.EndsWith("attack_3") || lower.EndsWith("atk3")) return 2;
            return -1;
        }

        private bool HasAnimatorParameter(int nameHash)
        {
            if (!HasValidAnimator) return false;
            RebuildAnimatorParameterCache();
            return _supportedParameters.Contains(nameHash);
        }

        private void SetAnimatorBoolSafe(int nameHash, bool value)
        {
            if (HasAnimatorParameter(nameHash))
            {
                animator.SetBool(nameHash, value);
            }
        }

        private void ResetAllActionTriggers()
        {
            if (!HasValidAnimator) return;
            RebuildAnimatorParameterCache();

            ResetTriggerIfPresent(Attack1TriggerHash);
            ResetTriggerIfPresent(Attack2TriggerHash);
            ResetTriggerIfPresent(Attack3TriggerHash);
            ResetTriggerIfPresent(HurtTriggerHash);
            ResetTriggerIfPresent(DefendTriggerHash);
            ResetTriggerIfPresent(LegacyAttackTriggerHash);
            ResetTriggerIfPresent(LegacyHitTriggerHash);
            ResetTriggerIfPresent(LegacyDieTriggerHash);
            ResetTriggerIfPresent(LegacyCastSpellTriggerHash);
        }

        private void ResetTriggerIfPresent(int triggerHash)
        {
            if (_supportedParameters.Contains(triggerHash))
            {
                animator.ResetTrigger(triggerHash);
            }
        }

        private bool TryTriggerAction(int triggerHash)
        {
            if (!HasAnimatorParameter(triggerHash)) return false;

            // Clear any queued one-shot triggers so rapid actions never fire delayed leftovers
            ResetAllActionTriggers();
            animator.SetTrigger(triggerHash);
            return true;
        }

        private void SyncPersistentAnimatorState()
        {
            if (_combatEntity != null)
            {
                _isDead = !_combatEntity.IsAlive;
                if (_combatEntity is BossCombatEntity boss)
                {
                    _isBroken = boss.IsBroken;
                }
                else if (_combatEntity is EnemyCombatEntity enemy)
                {
                    _isBroken = enemy.IsBroken;
                }
            }

            if (!HasValidAnimator) return;

            SetAnimatorBoolSafe(IsDeadBoolHash, _isDead);
            SetAnimatorBoolSafe(IsBrokenBoolHash, _isBroken);
            SyncDefendingBool();
        }

        private void SyncDefendingBool()
        {
            if (!HasValidAnimator || _combatEntity == null) return;

            bool isDefending = _combatEntity.IsAlive && (
                _combatEntity.CurrentShield > 0 ||
                _combatEntity.HasStatus(StatusEffectType.DefenseBuff) ||
                _combatEntity.HasStatus(StatusEffectType.Reflect)
            );
            SetAnimatorBoolSafe(IsDefendingBoolHash, isDefending);
        }

        #endregion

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

            SyncDefendingBool();
        }

        private void HandleDamageTaken(DamageInfo info)
        {
            if (_combatEntity != null && !_combatEntity.IsAlive) return;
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
            Vector3 jitter = new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), isShieldDamage ? 0.2f : 0f, 0f);
            Color tint = isShieldDamage ? shieldDamageColor : defaultDamageColor;
            DamagePopup.Spawn(damagePopupPrefab, transform.position + damagePopupOffset + jitter, amount, tint);
        }

        private void HandleStatusChanged(StatusEffectType statusType, float value)
        {
            if (statusType == StatusEffectType.Shield ||
                statusType == StatusEffectType.DefenseBuff ||
                statusType == StatusEffectType.Reflect)
            {
                SyncDefendingBool();
            }
        }

        private void HandleDeath()
        {
            PlayDeathAnimation();
        }

        private void HandleBossBreakStarted()
        {
            _isBroken = true;
            SetAnimatorBoolSafe(IsBrokenBoolHash, true);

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
            _isBroken = false;
            SetAnimatorBoolSafe(IsBrokenBoolHash, false);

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

        #region Card Classification & Attack Combo Cycling

        public static bool IsDefendCard(CardDataSO cardData)
        {
            if (cardData == null) return false;

            if (string.Equals(cardData.AnimationTriggerName, "Defend", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Offensive shield-based attacks (e.g. Shield Bash) should still animate as attacks
            if (cardData.Type == CardType.Attack)
            {
                return false;
            }

            if (cardData.PrimaryAIIntent == AIIntentTag.DefensiveBuff)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(cardData.CardId) &&
                cardData.CardId.StartsWith("def_", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var effects = cardData.Effects;
            if (effects != null)
            {
                for (int i = 0; i < effects.Count; i++)
                {
                    var effect = effects[i];
                    if (effect is ShieldEffectSO)
                    {
                        return true;
                    }

                    if (effect is ApplyStatusEffectSO applyStatus && applyStatus.StatusEffect != null)
                    {
                        var st = applyStatus.StatusEffect.StatusType;
                        if (st == StatusEffectType.Shield ||
                            st == StatusEffectType.DefenseBuff ||
                            st == StatusEffectType.Reflect ||
                            st == StatusEffectType.Taunt)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static bool IsAttackCard(CardDataSO cardData)
        {
            if (cardData == null) return false;

            if (cardData.Type == CardType.Attack ||
                cardData.PrimaryAIIntent == AIIntentTag.DirectDamage ||
                cardData.PrimaryAIIntent == AIIntentTag.BreakGaugeBuild)
            {
                return true;
            }

            var effects = cardData.Effects;
            if (effects != null)
            {
                for (int i = 0; i < effects.Count; i++)
                {
                    if (effects[i] is DamageEffectSO)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryParseExplicitAttackIndex(string triggerName, out int attackIndexZeroBased)
        {
            if (string.Equals(triggerName, "Attack1", StringComparison.OrdinalIgnoreCase))
            {
                attackIndexZeroBased = 0;
                return true;
            }
            if (string.Equals(triggerName, "Attack2", StringComparison.OrdinalIgnoreCase))
            {
                attackIndexZeroBased = 1;
                return true;
            }
            if (string.Equals(triggerName, "Attack3", StringComparison.OrdinalIgnoreCase))
            {
                attackIndexZeroBased = 2;
                return true;
            }
            attackIndexZeroBased = -1;
            return false;
        }

        /// <summary>
        /// Triggers the next available attack in the character's combo cycle (e.g., 1->2->3->1, 1->2->1, or 1->1).
        /// Automatically adapts to the attack clips overridden on the character's AnimatorOverrideController.
        /// </summary>
        public void PlayNextAttackAnimation()
        {
            if (_availableAttackComboIndices.Count == 0)
            {
                TriggerAttackByIndex(0);
                return;
            }

            int listPos = _attackComboIndex % _availableAttackComboIndices.Count;
            int attackIndex = _availableAttackComboIndices[listPos];
            _attackComboIndex = (listPos + 1) % _availableAttackComboIndices.Count;
            TriggerAttackByIndex(attackIndex);
        }

        private void TriggerAttackByIndex(int index)
        {
            if (!HasValidAnimator) return;

            int clamped = ((index % AttackComboTriggerHashes.Length) + AttackComboTriggerHashes.Length) % AttackComboTriggerHashes.Length;
            int hash = AttackComboTriggerHashes[clamped];

            if (TryTriggerAction(hash)) return;
            if (TryTriggerAction(LegacyAttackTriggerHash)) return;
            TryTriggerAction(LegacyCastSpellTriggerHash);
        }

        public void PlayDefendAnimation()
        {
            if (_combatEntity != null && !_combatEntity.IsAlive) return;

            if (HasValidAnimator)
            {
                if (!TryTriggerAction(DefendTriggerHash))
                {
                    TryTriggerAction(LegacyCastSpellTriggerHash);
                }

                if (!useProceduralTweenWithAnimator) return;
            }

            PlaySupportEffectReaction(defendColor);
        }

        #endregion

        #region Card & Combat Animations

        /// <summary>
        /// Plays cast animation when player plays a card:
        /// - Defend cards trigger the Defend animation.
        /// - Attack cards cycle through Attack1 -> Attack2 -> Attack3 -> Attack1.
        /// </summary>
        public void PlayCardCastAnimation(RuntimeCard card, ICombatEntity target)
        {
            PlayCardCastAnimation(card?.Data, target);
        }

        /// <summary>
        /// Plays cast animation from CardDataSO (used by both local RuntimeCard casts and resolved network casts).
        /// </summary>
        public void PlayCardCastAnimation(CardDataSO cardData, ICombatEntity target)
        {
            if (_combatEntity != null && !_combatEntity.IsAlive) return;

            _lastCastAnimTime = Time.unscaledTime;

            bool isDefend = IsDefendCard(cardData);
            if (isDefend)
            {
                PlayDefendAnimation();
                return;
            }

            if (HasValidAnimator)
            {
                if (cardData != null)
                {
                    string customTrigger = cardData.AnimationTriggerName;
                    if (TryParseExplicitAttackIndex(customTrigger, out int explicitAttackIdx))
                    {
                        int availablePos = _availableAttackComboIndices.IndexOf(explicitAttackIdx);
                        if (availablePos < 0 && _availableAttackComboIndices.Count > 0)
                        {
                            availablePos = explicitAttackIdx % _availableAttackComboIndices.Count;
                            explicitAttackIdx = _availableAttackComboIndices[availablePos];
                        }

                        if (_availableAttackComboIndices.Count > 0 && availablePos >= 0)
                        {
                            _attackComboIndex = (availablePos + 1) % _availableAttackComboIndices.Count;
                        }
                        TriggerAttackByIndex(explicitAttackIdx);
                    }
                    else if (IsAttackCard(cardData))
                    {
                        PlayNextAttackAnimation();
                    }
                    else if (!string.IsNullOrEmpty(customTrigger) &&
                             !string.Equals(customTrigger, "CastSpell", StringComparison.OrdinalIgnoreCase) &&
                             HasAnimatorParameter(Animator.StringToHash(customTrigger)))
                    {
                        TryTriggerAction(Animator.StringToHash(customTrigger));
                    }
                    else if (cardData.TargetType == TargetType.Self ||
                             cardData.TargetType == TargetType.SingleAlly ||
                             cardData.TargetType == TargetType.AllAllies ||
                             cardData.TargetType == TargetType.LowestHpAlly)
                    {
                        PlayDefendAnimation();
                        return;
                    }
                    else
                    {
                        PlayNextAttackAnimation();
                    }
                }
                else
                {
                    // Fallback when remote event has no CardDataSO: infer defensive vs offensive by target faction
                    bool targetsAlly = target != null && _combatEntity != null && target.FactionId == _combatEntity.FactionId;
                    if (targetsAlly)
                    {
                        PlayDefendAnimation();
                        return;
                    }

                    PlayNextAttackAnimation();
                }

                if (!useProceduralTweenWithAnimator) return;
            }

            if (!_isPlayingCastTween && !_isPlayingHitTween && !DOTween.IsTweening(transform))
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
        /// Plays attack animation for the Boss / Enemy.
        /// Cycles Attack1 -> Attack2 -> Attack3 when Animator uses the shared BaseCharacter controller.
        /// </summary>
        public void PlayBossAttackAnimation(ICombatEntity target)
        {
            if (_combatEntity != null && !_combatEntity.IsAlive) return;

            if (HasValidAnimator)
            {
                PlayNextAttackAnimation();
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
            if (_combatEntity != null && !_combatEntity.IsAlive) return;

            if (HasValidAnimator)
            {
                if (!TryTriggerAction(Attack3TriggerHash))
                {
                    PlayNextAttackAnimation();
                }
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
        /// Reaction when entity takes damage (Hurt clip or hit flash and shake).
        /// </summary>
        public void PlayHitReaction()
        {
            if (_isDead || (_combatEntity != null && !_combatEntity.IsAlive)) return;

            if (HasValidAnimator)
            {
                if (!TryTriggerAction(HurtTriggerHash))
                {
                    TryTriggerAction(LegacyHitTriggerHash);
                }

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
            _isPlayingHitTween = true;
            transform.DOShakePosition(0.2f, new Vector3(0.18f, 0.18f, 0f), 16, 90f)
                .OnComplete(() =>
                {
                    _isPlayingHitTween = false;
                    transform.localPosition = _initialLocalPosition;
                })
                .OnKill(() =>
                {
                    _isPlayingHitTween = false;
                });
        }

        /// <summary>
        /// Reaction on defeat (sets IsDead = true so Animator enters and holds Death state).
        /// </summary>
        public void PlayDeathAnimation()
        {
            if (_isDead) return;
            _isDead = true;

            if (HasValidAnimator)
            {
                ResetAllActionTriggers();
                if (HasAnimatorParameter(IsDeadBoolHash))
                {
                    animator.SetBool(IsDeadBoolHash, true);
                    SetAnimatorBoolSafe(IsDefendingBoolHash, false);
                }
                else
                {
                    TryTriggerAction(LegacyDieTriggerHash);
                }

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
            _isPlayingCastTween = false;
            _isPlayingHitTween = false;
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

            _isDead = false;
            _isBroken = false;
            _attackComboIndex = 0;

            if (HasValidAnimator)
            {
                ResetAllActionTriggers();
                SetAnimatorBoolSafe(IsDeadBoolHash, false);
                SetAnimatorBoolSafe(IsBrokenBoolHash, false);
                SyncDefendingBool();

                if (forceRevive && animator.HasState(0, IdleStateHash))
                {
                    animator.Play(IdleStateHash, 0, 0f);
                }
            }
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
