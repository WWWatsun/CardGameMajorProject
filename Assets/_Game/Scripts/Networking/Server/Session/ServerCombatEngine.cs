using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Server.Session
{
    public struct CombatCalculationResult
    {
        public int RawDamage;
        public int FinalDamage;
        public int ShieldAbsorbed;
        public int ActualHpDamage;
        public float BreakDamageApplied;
        public bool IsTargetKilled;
        public bool WasBreakTriggered;
    }

    /// <summary>
    /// Động cơ tính toán chiến đấu Authoritative trên Server (Combat Engine).
    /// Chịu trách nhiệm xử lý chính xác theo thứ tự quy tắc:
    /// 1. Tính toán hệ số Buff / Debuff (AttackBuff, Weakness, DefenseBuff, Break).
    /// 2. Nhân hệ số sát thương khi Boss bị vỡ thế trận (Break State Multiplier = 1.5x).
    /// 3. Khấu trừ vào Giáp (Shield) trước, phần dư mới trừ vào HP.
    /// 4. Tích lũy thanh Break Gauge và kích hoạt trạng thái kiệt sức (Stun/Break) của Boss.
    /// 5. Xử lý hồi máu (Heal), cấp khiên (Shield) và gán hiệu ứng trạng thái (Status Effects).
    /// </summary>
    public class ServerCombatEngine
    {
        public float BossBreakDamageMultiplier { get; set; } = 1.5f;
        public float DefaultBreakStunDuration { get; set; } = 5.0f;
        public float AttackBuffMultiplier { get; set; } = 0.25f;
        public float DefenseBuffReduction { get; set; } = 0.25f;

        /// <summary>
        /// Xử lý tấn công từ Player lên Boss.
        /// </summary>
        public CombatCalculationResult ApplyAttackToBoss(
            PlayerSessionState attacker,
            BossSessionState boss,
            int rawDamage,
            float breakGaugeDamage)
        {
            var result = new CombatCalculationResult
            {
                RawDamage = rawDamage
            };

            if (boss == null || !boss.IsAlive)
            {
                return result;
            }

            // 1. Tính hệ số Buff/Debuff
            float multiplier = 1.0f;

            if (attacker != null)
            {
                if (attacker.HasStatus(StatusEffectType.AttackBuff)) multiplier += AttackBuffMultiplier;
                if (attacker.HasStatus(StatusEffectType.Weakness)) multiplier -= 0.25f;
            }

            if (boss.HasStatus(StatusEffectType.DefenseBuff)) multiplier -= DefenseBuffReduction;
            if (boss.HasStatus(StatusEffectType.BreakWeakness)) multiplier += 0.20f;

            // 2. Thưởng sát thương khi Boss đang trong trạng thái Break
            if (boss.IsBroken)
            {
                multiplier *= BossBreakDamageMultiplier;
            }

            multiplier = Mathf.Max(0.1f, multiplier);
            int finalDamage = Mathf.Max(0, Mathf.RoundToInt(rawDamage * multiplier));
            result.FinalDamage = finalDamage;

            // 3. Khấu trừ vào Shield
            int remainingDamage = finalDamage;
            if (boss.CurrentShield > 0)
            {
                int absorbed = Mathf.Min(boss.CurrentShield, remainingDamage);
                boss.CurrentShield -= absorbed;
                remainingDamage -= absorbed;
                result.ShieldAbsorbed = absorbed;
            }

            // 4. Trừ vào HP
            result.ActualHpDamage = remainingDamage;
            boss.CurrentHp = Mathf.Max(0, boss.CurrentHp - remainingDamage);
            if (boss.CurrentHp <= 0)
            {
                result.IsTargetKilled = true;
            }

            // 5. Tích lũy Break Gauge (chỉ tích khi Boss chưa bị Break và còn sống)
            if (!boss.IsBroken && boss.IsAlive && breakGaugeDamage > 0f)
            {
                result.BreakDamageApplied = breakGaugeDamage;
                boss.CurrentBreakGauge = Mathf.Max(0f, boss.CurrentBreakGauge - breakGaugeDamage);

                if (boss.CurrentBreakGauge <= 0f)
                {
                    boss.CurrentBreakGauge = 0f;
                    boss.IsBroken = true;
                    boss.BreakStunRemaining = DefaultBreakStunDuration;
                    result.WasBreakTriggered = true;
                }
            }

            return result;
        }

        /// <summary>
        /// Xử lý sát thương từ Boss hoặc quái lên Player.
        /// </summary>
        public CombatCalculationResult ApplyDamageToPlayer(
            PlayerSessionState targetPlayer,
            int rawDamage)
        {
            var result = new CombatCalculationResult
            {
                RawDamage = rawDamage
            };

            if (targetPlayer == null || !targetPlayer.IsAlive)
            {
                return result;
            }

            float multiplier = 1.0f;
            if (targetPlayer.HasStatus(StatusEffectType.DefenseBuff)) multiplier -= DefenseBuffReduction;
            if (targetPlayer.HasStatus(StatusEffectType.Weakness)) multiplier += 0.25f;

            multiplier = Mathf.Max(0.1f, multiplier);
            int finalDamage = Mathf.Max(0, Mathf.RoundToInt(rawDamage * multiplier));
            result.FinalDamage = finalDamage;

            // Khấu trừ Shield
            int remainingDamage = finalDamage;
            if (targetPlayer.CurrentShield > 0)
            {
                int absorbed = Mathf.Min(targetPlayer.CurrentShield, remainingDamage);
                targetPlayer.CurrentShield -= absorbed;
                remainingDamage -= absorbed;
                result.ShieldAbsorbed = absorbed;
            }

            result.ActualHpDamage = remainingDamage;
            targetPlayer.CurrentHp = Mathf.Max(0, targetPlayer.CurrentHp - remainingDamage);
            if (targetPlayer.CurrentHp <= 0)
            {
                result.IsTargetKilled = true;
            }

            return result;
        }

        /// <summary>
        /// Cấp khiên (Shield) cho mục tiêu (không vượt quá MaxHP).
        /// </summary>
        public int ApplyShield(PlayerSessionState player, int amount)
        {
            if (player == null || !player.IsAlive || amount <= 0) return 0;
            int actual = Mathf.Min(amount, Mathf.Max(0, player.MaxHp - player.CurrentShield));
            player.CurrentShield += actual;
            return actual;
        }

        /// <summary>
        /// Hồi máu cho mục tiêu (không vượt quá MaxHP).
        /// </summary>
        public int ApplyHeal(PlayerSessionState player, int amount)
        {
            if (player == null || !player.IsAlive || amount <= 0) return 0;
            int actual = Mathf.Min(amount, player.MaxHp - player.CurrentHp);
            player.CurrentHp += actual;
            return actual;
        }
    }
}
