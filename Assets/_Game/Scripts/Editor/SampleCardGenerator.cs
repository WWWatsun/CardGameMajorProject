using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Cards.Effects;

namespace Game.Editor
{
    public static class SampleCardGenerator
    {
        private const string FolderCards = "Assets/_Game/ScriptableObjects/Cards";
        private const string FolderLeaders = "Assets/_Game/ScriptableObjects/Leaders";
        private const string FolderEffects = "Assets/_Game/ScriptableObjects/Cards/Effects";
        private const string FolderStatuses = "Assets/_Game/ScriptableObjects/Cards/Statuses";
        private const string DatabasePath = "Assets/_Game/ScriptableObjects/CardDatabase.asset";

        [MenuItem("Tools/Card Game/Generate Complete Card Set (4 Leaders + 40 Cards)")]
        public static void GenerateCompleteSet()
        {
            EnsureFolder(FolderCards);
            EnsureFolder(FolderLeaders);
            EnsureFolder(FolderEffects);
            EnsureFolder(FolderStatuses);

            // 0. Clean legacy assets
            CleanObsoleteAssets();

            // 1. Create all Status Effects
            var statuses = GenerateStatusEffects();

            // 2. Create 4 Leader Cards, Passives, and Ultimates
            var leaders = GenerateLeaders(statuses, out List<CardDataSO> ultimateCards);

            // 3. Create 40 Playable Cards
            var playableCards = GeneratePlayableCards(statuses);

            // 4. Combine all cards (40 playable + 4 leader ultimates = 44 cards)
            var allCards = new List<CardDataSO>(playableCards);
            allCards.AddRange(ultimateCards);

            // 5. Sync to CardDatabaseSO
            SyncCardDatabase(allCards, leaders);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<color=green><b>[CardGenerator]</b> Successfully generated 4 Leader Cards, 4 Ultimate Ability Cards, and 40 Playable Cards! (Total: {allCards.Count} cards, {leaders.Count} leaders registered in database)</color>");
        }

        private static void CleanObsoleteAssets()
        {
            string[] obsoleteCards = {
                $"{FolderCards}/Card_EarthSlam.asset",
                $"{FolderCards}/Card_Fireball.asset",
                $"{FolderCards}/Card_SwiftSlash.asset",
                $"{FolderCards}/Card_Ultimate_HeroicRally.asset",
                $"{FolderCards}/Card_card_new_8117.asset",
                $"{FolderLeaders}/Leader_KnightCommander.asset",
                $"{FolderLeaders}/Passive_VanguardWill.asset",
                $"{FolderEffects}/Effect_EarthSlam_Damage.asset",
                $"{FolderEffects}/Effect_EarthSlam_Stun.asset",
                $"{FolderEffects}/Effect_Fireball_Burn.asset",
                $"{FolderEffects}/Effect_Fireball_Damage.asset",
                $"{FolderEffects}/Effect_HealingRain_Cleanse.asset",
                $"{FolderEffects}/Effect_HealingRain_Heal.asset",
                $"{FolderEffects}/Effect_HeroicRally_Damage.asset",
                $"{FolderEffects}/Effect_Passive_VanguardShield.asset",
                $"{FolderEffects}/Effect_SwiftSlash_Damage.asset",
                $"{FolderEffects}/Effect_card_new_8117_Damage_e6e3.asset",
                $"{FolderEffects}/Effect_card_new_8117_Heal_3381.asset"
            };

            foreach (var path in obsoleteCards)
            {
                if (File.Exists(path))
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }
        }

        private static Dictionary<string, StatusEffectSO> GenerateStatusEffects()
        {
            var dict = new Dictionary<string, StatusEffectSO>();

            dict["Stun"] = CreateStatus("status_stun", "Status_Stun", "Stun", "Target is incapacitated and cannot move or cast cards.", StatusEffectType.Stun, true, StatusStackType.OverwriteDuration, 1, 0f);
            dict["Slow"] = CreateStatus("status_slow", "Status_Slow", "Slow", "Reduces action and movement speed.", StatusEffectType.Slow, true, StatusStackType.OverwriteDuration, 1, 0f);
            dict["Taunt"] = CreateStatus("status_taunt", "Status_Taunt", "Taunt", "Forces target to focus attacks on the taunter.", StatusEffectType.Taunt, true, StatusStackType.OverwriteDuration, 1, 0f);
            dict["Hypnosis"] = CreateStatus("status_hypnosis", "Status_Hypnosis", "Hypnosis", "Target is put into deep sleep until woken by direct damage.", StatusEffectType.Hypnosis, true, StatusStackType.OverwriteDuration, 1, 0f);
            dict["Reflect"] = CreateStatus("status_reflect", "Status_Reflect", "Reflect", "Reflects direct incoming damage back to attackers.", StatusEffectType.Reflect, false, StatusStackType.OverwriteDuration, 1, 0f);
            dict["Burn"] = CreateStatus("status_burn", "Status_Burn", "Burn", "Deals periodic Fire damage every second.", StatusEffectType.Burn, true, StatusStackType.StackIntensity, 5, 1.0f);
            dict["Bleed"] = CreateStatus("status_bleed", "Status_Bleed", "Bleed", "Target suffers damage whenever they execute an action.", StatusEffectType.Bleed, true, StatusStackType.AddDuration, 3, 1.0f);
            dict["Poison"] = CreateStatus("status_poison", "Status_Poison", "Poison", "Periodic poison damage that weakens enemy damage output.", StatusEffectType.Poison, true, StatusStackType.AddDuration, 3, 1.0f);
            dict["Break"] = CreateStatus("status_break", "Status_Break", "Break", "Increases incoming damage received per stack.", StatusEffectType.BreakWeakness, true, StatusStackType.StackIntensity, 5, 0f);
            dict["Weakness"] = CreateStatus("status_weakness", "Status_Weakness", "Weakness", "Reduces outgoing damage dealt.", StatusEffectType.Weakness, true, StatusStackType.StackIntensity, 3, 0f);
            dict["Silence"] = CreateStatus("status_silence", "Status_Silence", "Silence / Disarm", "Prevents casting special skills and abilities.", StatusEffectType.Silence, true, StatusStackType.OverwriteDuration, 1, 0f);
            dict["Shield"] = CreateStatus("status_shield", "Status_Shield", "Shield Barrier", "Absorbs incoming direct damage before health.", StatusEffectType.Shield, false, StatusStackType.StackIntensity, 10, 0f);
            dict["Immunity"] = CreateStatus("status_immunity", "Status_Immunity", "CC Immunity", "Grants complete immunity to crowd control effects.", StatusEffectType.Immunity, false, StatusStackType.OverwriteDuration, 1, 0f);
            dict["AttackBuff"] = CreateStatus("status_attack_buff", "Status_AttackBuff", "Battle Ferocity", "Increases outgoing damage output.", StatusEffectType.AttackBuff, false, StatusStackType.StackIntensity, 3, 0f);
            dict["DefenseBuff"] = CreateStatus("status_defense_buff", "Status_DefenseBuff", "Iron Defense", "Reduces incoming damage taken.", StatusEffectType.DefenseBuff, false, StatusStackType.StackIntensity, 3, 0f);
            dict["SpeedBuff"] = CreateStatus("status_speed_buff", "Status_SpeedBuff", "Adrenaline Surge", "Increases movement and attack/cast velocity.", StatusEffectType.SpeedBuff, false, StatusStackType.StackIntensity, 3, 0f);
            dict["CooldownSpeedBuff"] = CreateStatus("status_cooldown_speed_buff", "Status_CooldownSpeedBuff", "Temporal Haste", "Accelerates Initial Cooldown (ICD) recovery for drawn cards.", StatusEffectType.CooldownSpeedBuff, false, StatusStackType.StackIntensity, 3, 0f);
            dict["StaticField"] = CreateStatus("status_static_field", "Status_StaticField", "Static Field", "Target takes damage and micro-stuns upon acting.", StatusEffectType.Stun, true, StatusStackType.OverwriteDuration, 1, 0f);
            dict["GuardianStance"] = CreateStatus("status_guardian_stance", "Status_GuardianStance", "Guardian Stance", "Redirects damage taken by teammates to self.", StatusEffectType.DefenseBuff, false, StatusStackType.OverwriteDuration, 1, 0f);

            return dict;
        }

        private static List<LeaderCardSO> GenerateLeaders(Dictionary<string, StatusEffectSO> statuses, out List<CardDataSO> ultimateCards)
        {
            var leaders = new List<LeaderCardSO>();
            ultimateCards = new List<CardDataSO>();

            // --- LEADER 1: Valeria, the Iron Vanguard ---
            var valeriaShieldEffect = CreateShieldEffect("Effect_Valeria_BulwarkShield", 50f, statuses["Shield"], 10f);
            var valeriaPassive = CreatePassive("pas_valeria_bulwark_aura", "Passive_Valeria_BulwarkAura", "Bulwark Aura",
                "Increases all allies' Max HP by 15%. When Valeria drops below 30% HP, instantly gains 50 Shield (once per combat).",
                PassiveTrigger.OnHealthBelowThreshold, 0.3f, new CardEffectSO[] { valeriaShieldEffect });

            var aegisTaunt = CreateApplyStatusEffect("Effect_Aegis_Taunt", statuses["Taunt"], 5f, 0f);
            var aegisShield = CreateShieldEffect("Effect_Aegis_Shield", 80f, statuses["Shield"], 10f);
            var aegisReflect = CreateApplyStatusEffect("Effect_Aegis_Reflect", statuses["Reflect"], 5f, 50f);
            var aegisUltimate = CreateCard("ult_aegis_of_the_fallen", "Card_Ultimate_AegisOfTheFallen", "Aegis of the Fallen",
                "Taunts all enemies for 5s, grants Valeria 80 Shield, and reflects 50% of direct damage taken back to the attackers.",
                CardRarity.Legendary, ElementType.Earth, CardType.Skill, 0f, 0.8f, TargetType.AllEnemies, 15f, 0f,
                new CardEffectSO[] { aegisTaunt, aegisShield, aegisReflect }, AIIntentTag.DefensiveBuff, 95);
            ultimateCards.Add(aegisUltimate);

            var leaderValeria = CreateLeader("leader_valeria", "Leader_Valeria", "Valeria, the Iron Vanguard",
                "A stalwart frontline commander who fortifies allies with impenetrable bulwarks and shields the fallen.",
                200, 1.0f, ElementType.Earth, ElementType.Light, valeriaPassive, aegisUltimate, 100f);
            leaders.Add(leaderValeria);

            // --- LEADER 2: Ignis, the Spellreaver ---
            var ignisBurst = CreateDamageEffect("Effect_Ignis_Pyromania_Burst", 10f, ElementType.Fire, 5f);
            var ignisPassive = CreatePassive("pas_ignis_pyromania", "Passive_Ignis_Pyromania", "Pyromania",
                "Whenever Ignis inflicts Burn, trigger an instant burst dealing 10 bonus damage to the target.",
                PassiveTrigger.OnDamageDealt, 0f, new CardEffectSO[] { ignisBurst });

            var cataclysmDmg = CreateDamageEffect("Effect_Cataclysmic_Damage", 120f, ElementType.Fire, 25f);
            var cataclysmBurn = CreateApplyStatusEffect("Effect_Cataclysmic_Burn", statuses["Burn"], 5f, 8f);
            var cataclysmBreak = CreateApplyStatusEffect("Effect_Cataclysmic_Break", statuses["Break"], 5f, 1f);
            var cataclysmUltimate = CreateCard("ult_cataclysmic_flare", "Card_Ultimate_CataclysmicFlare", "Cataclysmic Flare",
                "Deals 120 AoE damage to all enemies, inflicting 5 stacks of Burn and 1 stack of Break.",
                CardRarity.Legendary, ElementType.Fire, CardType.Attack, 0f, 1.0f, TargetType.AllEnemies, 18f, 8f,
                new CardEffectSO[] { cataclysmDmg, cataclysmBurn, cataclysmBreak }, AIIntentTag.DirectDamage, 95);
            ultimateCards.Add(cataclysmUltimate);

            var leaderIgnis = CreateLeader("leader_ignis", "Leader_Ignis", "Ignis, the Spellreaver",
                "A pyromancer who channels chaotic flame bursts whenever fire engulfs his adversaries.",
                100, 1.05f, ElementType.Fire, ElementType.Dark, ignisPassive, cataclysmUltimate, 100f);
            leaders.Add(leaderIgnis);

            // --- LEADER 3: Lyra, Weaver of Souls ---
            var lyraMendingHeal = CreateHealEffect("Effect_Lyra_MendingHeal", 6f, false);
            var lyraPassive = CreatePassive("pas_lyra_mending_harmony", "Passive_Lyra_MendingHarmony", "Mending Harmony",
                "Playing any card restores 6 HP to the lowest-health ally.",
                PassiveTrigger.OnCardPlayed, 0f, new CardEffectSO[] { lyraMendingHeal });

            var resplendentHeal = CreateHealEffect("Effect_Resplendent_Heal", 70f, false);
            var resplendentCleanse = CreateCleanseEffect("Effect_Resplendent_Cleanse", StatusEffectType.None);
            var resplendentRevive = CreateHealEffect("Effect_Resplendent_Revive", 40f, true);
            var resplendentUltimate = CreateCard("ult_resplendent_bloom", "Card_Ultimate_ResplendentBloom", "Resplendent Bloom",
                "Heals all allies for 70 HP, removes all debuffs, and revives one fallen ally at 40% HP.",
                CardRarity.Legendary, ElementType.Light, CardType.Skill, 0f, 1.0f, TargetType.AllAllies, 15f, 0f,
                new CardEffectSO[] { resplendentHeal, resplendentCleanse, resplendentRevive }, AIIntentTag.EmergencyHeal, 95, 0.35f);
            ultimateCards.Add(resplendentUltimate);

            var leaderLyra = CreateLeader("leader_lyra", "Leader_Lyra", "Lyra, Weaver of Souls",
                "A serene spiritualist who weaves restorative soul light into every cadence of combat.",
                120, 1.0f, ElementType.Light, ElementType.Water, lyraPassive, resplendentUltimate, 100f);
            leaders.Add(leaderLyra);

            // --- LEADER 4: Zephyr, the Windwalker ---
            var zephyrTempoBuff = CreateApplyStatusEffect("Effect_Zephyr_TempoBuff", statuses["CooldownSpeedBuff"], 999f, 20f);
            var zephyrPassive = CreatePassive("pas_zephyr_swift_tempo", "Passive_Zephyr_SwiftTempo", "Swift Tempo",
                "Decreases the Initial Cooldown (ICD) of all drawn cards by 20% for the entire team.",
                PassiveTrigger.OnCombatStart, 0f, new CardEffectSO[] { zephyrTempoBuff });

            var tempestStun = CreateApplyStatusEffect("Effect_Tempest_Stun", statuses["Stun"], 3.5f, 0f);
            var tempestCooldown = CreateApplyStatusEffect("Effect_Tempest_CooldownBuff", statuses["CooldownSpeedBuff"], 6f, 50f);
            var tempestUltimate = CreateCard("ult_tempest_lock", "Card_Ultimate_TempestLock", "Tempest Lock",
                "Stuns all enemies for 3.5s and reduces ally draw-to-hand cooldowns by 50% for 6s.",
                CardRarity.Legendary, ElementType.Air, CardType.Skill, 0f, 0.8f, TargetType.AllEnemies, 15f, 0f,
                new CardEffectSO[] { tempestStun, tempestCooldown }, AIIntentTag.CrowdControl, 95);
            ultimateCards.Add(tempestUltimate);

            var leaderZephyr = CreateLeader("leader_zephyr", "Leader_Zephyr", "Zephyr, the Windwalker",
                "A tempest scout who quickens the party's reflexes and halts foes with crushing air currents.",
                110, 1.20f, ElementType.Air, ElementType.Water, zephyrPassive, tempestUltimate, 100f);
            leaders.Add(leaderZephyr);

            return leaders;
        }

        private static List<CardDataSO> GeneratePlayableCards(Dictionary<string, StatusEffectSO> statuses)
        {
            var cards = new List<CardDataSO>();

            // ==========================================
            // GROUP 1: Frontline & Defense (Cards 1 - 10)
            // ==========================================

            // 1. Iron Wall | ICD: 1.5s — Gain 30 Shield.
            var effIronWall = CreateShieldEffect("Effect_IronWall_Shield", 30f, statuses["Shield"], 8f);
            cards.Add(CreateCard("def_iron_wall", "Card_IronWall", "Iron Wall",
                "Gain 30 Shield.",
                CardRarity.Common, ElementType.Earth, CardType.Skill, 1.5f, 0.2f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effIronWall }, AIIntentTag.DefensiveBuff, 60));

            // 2. Roar of Challenge | ICD: 1.0s — Taunt target enemy for 4s and gain 20 Shield.
            var effRoarTaunt = CreateApplyStatusEffect("Effect_RoarOfChallenge_Taunt", statuses["Taunt"], 4f, 0f);
            var effRoarShield = CreateShieldEffect("Effect_RoarOfChallenge_Shield", 20f, statuses["Shield"], 8f);
            cards.Add(CreateCard("def_roar_of_challenge", "Card_RoarOfChallenge", "Roar of Challenge",
                "Taunt target enemy for 4s and gain 20 Shield.",
                CardRarity.Common, ElementType.Neutral, CardType.Skill, 1.0f, 0.3f, TargetType.SingleEnemy, 10f, 0f,
                new CardEffectSO[] { effRoarTaunt, effRoarShield }, AIIntentTag.DefensiveBuff, 65));

            // 3. Spike Fortress | ICD: 3.0s — Gain 40 Shield and grant Reflect (return 45% of incoming physical damage for 5s).
            var effSpikeShield = CreateShieldEffect("Effect_SpikeFortress_Shield", 40f, statuses["Shield"], 8f);
            var effSpikeReflect = CreateApplyStatusEffect("Effect_SpikeFortress_Reflect", statuses["Reflect"], 5f, 45f);
            cards.Add(CreateCard("def_spike_fortress", "Card_SpikeFortress", "Spike Fortress",
                "Gain 40 Shield and grant Reflect (return 45% of incoming physical damage for 5s).",
                CardRarity.Rare, ElementType.Earth, CardType.Skill, 3.0f, 0.4f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effSpikeShield, effSpikeReflect }, AIIntentTag.DefensiveBuff, 70));

            // 4. Shield Bash | ICD: 2.0s — Deal damage equal to your current Shield value (capped at 50) and interrupt the target's action.
            var effBashDmg = CreateShieldBashEffect("Effect_ShieldBash_Damage", 35f, ElementType.Neutral, 15f, 50);
            var effBashInterrupt = CreateApplyStatusEffect("Effect_ShieldBash_Interrupt", statuses["Stun"], 0.5f, 0f);
            cards.Add(CreateCard("atk_shield_bash", "Card_ShieldBash", "Shield Bash",
                "Deal damage equal to your current Shield value (capped at 50) and interrupt the target's action.",
                CardRarity.Uncommon, ElementType.Neutral, CardType.Attack, 2.0f, 0.3f, TargetType.SingleEnemy, 3.5f, 0f,
                new CardEffectSO[] { effBashDmg, effBashInterrupt }, AIIntentTag.DirectDamage, 65));

            // 5. Guardian Stance | ICD: 2.5s — Redirect 35% of damage taken by teammates to yourself for 6s.
            var effGuardianStance = CreateApplyStatusEffect("Effect_GuardianStance_Buff", statuses["GuardianStance"], 6f, 35f);
            cards.Add(CreateCard("def_guardian_stance", "Card_GuardianStance", "Guardian Stance",
                "Redirect 35% of damage taken by teammates to yourself for 6s.",
                CardRarity.Rare, ElementType.Earth, CardType.Skill, 2.5f, 0.4f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effGuardianStance }, AIIntentTag.DefensiveBuff, 70));

            // 6. Crushing Mace | ICD: 2.0s — Deal 25 damage; deals double damage against shielded targets and applies 1 Break.
            var effCrushingDmg = CreateDamageEffect("Effect_CrushingMace_Damage", 25f, ElementType.Neutral, 20f);
            var effCrushingBreak = CreateApplyStatusEffect("Effect_CrushingMace_Break", statuses["Break"], 5f, 1f);
            cards.Add(CreateCard("atk_crushing_mace", "Card_CrushingMace", "Crushing Mace",
                "Deal 25 damage; deals double damage against shielded targets and applies 1 Break.",
                CardRarity.Common, ElementType.Neutral, CardType.Attack, 2.0f, 0.4f, TargetType.SingleEnemy, 4f, 0f,
                new CardEffectSO[] { effCrushingDmg, effCrushingBreak }, AIIntentTag.BreakGaugeBuild, 65));

            // 7. Stand Your Ground | ICD: 2.5s — Grant all allies 20 Shield.
            var effStandShield = CreateShieldEffect("Effect_StandYourGround_Shield", 20f, statuses["Shield"], 8f);
            cards.Add(CreateCard("def_stand_your_ground", "Card_StandYourGround", "Stand Your Ground",
                "Grant all allies 20 Shield.",
                CardRarity.Uncommon, ElementType.Earth, CardType.Skill, 2.5f, 0.5f, TargetType.AllAllies, 15f, 0f,
                new CardEffectSO[] { effStandShield }, AIIntentTag.DefensiveBuff, 75));

            // 8. Parry & Riposte | ICD: 1.0s — Block the next incoming attack within 2.5s; retaliate against the attacker for 40 damage.
            var effParryReflect = CreateApplyStatusEffect("Effect_ParryRiposte_Reflect", statuses["Reflect"], 2.5f, 100f);
            var effParryDmg = CreateDamageEffect("Effect_ParryRiposte_Damage", 40f, ElementType.Neutral, 10f);
            cards.Add(CreateCard("def_parry_riposte", "Card_ParryAndRiposte", "Parry & Riposte",
                "Block the next incoming attack within 2.5s; retaliate against the attacker for 40 damage.",
                CardRarity.Uncommon, ElementType.Neutral, CardType.Skill, 1.0f, 0.1f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effParryReflect, effParryDmg }, AIIntentTag.DefensiveBuff, 70));

            // 9. Armor Sunder | ICD: 2.0s — Deal 20 damage and inflict 2 stacks of Break (Break increases incoming damage by 20% per stack for 5s).
            var effArmorSunderDmg = CreateDamageEffect("Effect_ArmorSunder_Damage", 20f, ElementType.Neutral, 25f);
            var effArmorSunderBreak = CreateApplyStatusEffect("Effect_ArmorSunder_Break", statuses["Break"], 5f, 2f);
            cards.Add(CreateCard("atk_armor_sunder", "Card_ArmorSunder", "Armor Sunder",
                "Deal 20 damage and inflict 2 stacks of Break (Break increases incoming damage by 20% per stack for 5s).",
                CardRarity.Uncommon, ElementType.Neutral, CardType.Attack, 2.0f, 0.3f, TargetType.SingleEnemy, 4f, 0f,
                new CardEffectSO[] { effArmorSunderDmg, effArmorSunderBreak }, AIIntentTag.BreakGaugeBuild, 70));

            // 10. Bastion Protocol | ICD: 4.5s — Remove all debuffs from yourself, gain 70 Shield, and grant immunity to Crowd Control for 4s.
            var effBastionCleanse = CreateCleanseEffect("Effect_BastionProtocol_Cleanse", StatusEffectType.None);
            var effBastionShield = CreateShieldEffect("Effect_BastionProtocol_Shield", 70f, statuses["Shield"], 10f);
            var effBastionImmunity = CreateApplyStatusEffect("Effect_BastionProtocol_Immunity", statuses["Immunity"], 4f, 0f);
            cards.Add(CreateCard("def_bastion_protocol", "Card_BastionProtocol", "Bastion Protocol",
                "Remove all debuffs from yourself, gain 70 Shield, and grant immunity to Crowd Control for 4s.",
                CardRarity.Epic, ElementType.Light, CardType.Skill, 4.5f, 0.6f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effBastionCleanse, effBastionShield, effBastionImmunity }, AIIntentTag.Cleanse, 85));

            // ==========================================
            // GROUP 2: Offensive & Status Cards (Cards 11 - 20)
            // ==========================================

            // 11. Quick Slash | ICD: 0.8s — Strike quickly for 24 damage.
            var effQuickSlash = CreateDamageEffect("Effect_QuickSlash_Damage", 24f, ElementType.Neutral, 5f);
            cards.Add(CreateCard("atk_quick_slash", "Card_QuickSlash", "Quick Slash",
                "Strike quickly for 24 damage.",
                CardRarity.Common, ElementType.Neutral, CardType.Attack, 0.8f, 0.1f, TargetType.SingleEnemy, 3.5f, 0f,
                new CardEffectSO[] { effQuickSlash }, AIIntentTag.DirectDamage, 55));

            // 12. Twin Strike | ICD: 1.8s — Deal 2 consecutive hits of 18 damage each (36 total).
            var effTwinStrike = CreateDamageEffect("Effect_TwinStrike_Damage", 36f, ElementType.Neutral, 10f);
            cards.Add(CreateCard("atk_twin_strike", "Card_TwinStrike", "Twin Strike",
                "Deal 2 consecutive hits of 18 damage each (36 total).",
                CardRarity.Common, ElementType.Neutral, CardType.Attack, 1.8f, 0.3f, TargetType.SingleEnemy, 3.5f, 0f,
                new CardEffectSO[] { effTwinStrike }, AIIntentTag.DirectDamage, 60));

            // 13. Ignite | ICD: 1.5s — Deal 12 damage and apply Burn (deals 8 damage per second for 5s).
            var effIgniteDmg = CreateDamageEffect("Effect_Ignite_Damage", 12f, ElementType.Fire, 10f);
            var effIgniteBurn = CreateApplyStatusEffect("Effect_Ignite_Burn", statuses["Burn"], 5f, 8f);
            cards.Add(CreateCard("atk_ignite", "Card_Ignite", "Ignite",
                "Deal 12 damage and apply Burn (deals 8 damage per second for 5s).",
                CardRarity.Common, ElementType.Fire, CardType.Attack, 1.5f, 0.3f, TargetType.SingleEnemy, 12f, 0f,
                new CardEffectSO[] { effIgniteDmg, effIgniteBurn }, AIIntentTag.DirectDamage, 65));

            // 14. Flame Cascade | ICD: 3.0s — Deal 30 damage to target; explodes outwards dealing 18 splash damage and spreading Burn to adjacent targets.
            var effCascadeDmg = CreateDamageEffect("Effect_FlameCascade_Damage", 30f, ElementType.Fire, 15f);
            var effCascadeBurn = CreateApplyStatusEffect("Effect_FlameCascade_Burn", statuses["Burn"], 4f, 6f);
            cards.Add(CreateCard("atk_flame_cascade", "Card_FlameCascade", "Flame Cascade",
                "Deal 30 damage to target; explodes outwards dealing 18 splash damage and spreading Burn to adjacent targets.",
                CardRarity.Rare, ElementType.Fire, CardType.Attack, 3.0f, 0.5f, TargetType.SingleEnemy, 12f, 4f,
                new CardEffectSO[] { effCascadeDmg, effCascadeBurn }, AIIntentTag.DirectDamage, 75));

            // 15. Rend Flesh | ICD: 1.5s — Deal 16 damage and inflict Bleed (target takes 6 damage every time they execute an action for 6s).
            var effRendDmg = CreateDamageEffect("Effect_RendFlesh_Damage", 16f, ElementType.Dark, 10f);
            var effRendBleed = CreateApplyStatusEffect("Effect_RendFlesh_Bleed", statuses["Bleed"], 6f, 6f);
            cards.Add(CreateCard("atk_rend_flesh", "Card_RendFlesh", "Rend Flesh",
                "Deal 16 damage and inflict Bleed (target takes 6 damage every time they execute an action for 6s).",
                CardRarity.Uncommon, ElementType.Dark, CardType.Attack, 1.5f, 0.3f, TargetType.SingleEnemy, 3.5f, 0f,
                new CardEffectSO[] { effRendDmg, effRendBleed }, AIIntentTag.DirectDamage, 65));

            // 16. Executioner's Blade | ICD: 4.0s — Deal 65 damage; increases damage by 60% if the target is below 35% HP.
            var effExecutionerDmg = CreateDamageEffect("Effect_ExecutionersBlade_Damage", 65f, ElementType.Dark, 20f);
            cards.Add(CreateCard("atk_executioners_blade", "Card_ExecutionersBlade", "Executioner's Blade",
                "Deal 65 damage; increases damage by 60% if the target is below 35% HP.",
                CardRarity.Epic, ElementType.Dark, CardType.Attack, 4.0f, 0.6f, TargetType.SingleEnemy, 4f, 0f,
                new CardEffectSO[] { effExecutionerDmg }, AIIntentTag.DirectDamage, 80));

            // 17. Venom Dart | ICD: 1.0s — Inflict Poison dealing 7 damage per second for 6s, reducing enemy damage output by 10%.
            var effVenomPoison = CreateApplyStatusEffect("Effect_VenomDart_Poison", statuses["Poison"], 6f, 7f);
            var effVenomWeakness = CreateApplyStatusEffect("Effect_VenomDart_Weakness", statuses["Weakness"], 6f, 10f);
            cards.Add(CreateCard("atk_venom_dart", "Card_VenomDart", "Venom Dart",
                "Inflict Poison dealing 7 damage per second for 6s, reducing enemy damage output by 10%.",
                CardRarity.Common, ElementType.Dark, CardType.Attack, 1.0f, 0.2f, TargetType.SingleEnemy, 12f, 0f,
                new CardEffectSO[] { effVenomPoison, effVenomWeakness }, AIIntentTag.DirectDamage, 60));

            // 18. Chain Lightning | ICD: 2.8s — Deal 35 damage, leaping to up to 2 additional nearby targets.
            var effChainLightning = CreateDamageEffect("Effect_ChainLightning_Damage", 35f, ElementType.Air, 15f);
            cards.Add(CreateCard("atk_chain_lightning", "Card_ChainLightning", "Chain Lightning",
                "Deal 35 damage, leaping to up to 2 additional nearby targets.",
                CardRarity.Rare, ElementType.Air, CardType.Attack, 2.8f, 0.4f, TargetType.SingleEnemy, 12f, 6f,
                new CardEffectSO[] { effChainLightning }, AIIntentTag.DirectDamage, 75));

            // 19. Blood Offering | ICD: 1.0s — Sacrifice 15 HP to reduce the ICD of all remaining cards in hand by 1.5s.
            var effBloodDmg = CreateDamageEffect("Effect_BloodOffering_Damage", 15f, ElementType.Dark, 0f);
            var effBloodCooldown = CreateCooldownEffect("Effect_BloodOffering_Cooldown", 1.5f, false);
            cards.Add(CreateCard("skl_blood_offering", "Card_BloodOffering", "Blood Offering",
                "Sacrifice 15 HP to reduce the ICD of all remaining cards in hand by 1.5s.",
                CardRarity.Rare, ElementType.Dark, CardType.Skill, 1.0f, 0.2f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effBloodDmg, effBloodCooldown }, AIIntentTag.OffensiveBuff, 65));

            // 20. Whirlwind | ICD: 3.8s — Strike all active enemies for 35 damage.
            var effWhirlwind = CreateDamageEffect("Effect_Whirlwind_Damage", 35f, ElementType.Air, 15f);
            cards.Add(CreateCard("atk_whirlwind", "Card_Whirlwind", "Whirlwind",
                "Strike all active enemies for 35 damage.",
                CardRarity.Rare, ElementType.Air, CardType.Attack, 3.8f, 0.6f, TargetType.AllEnemies, 8f, 6f,
                new CardEffectSO[] { effWhirlwind }, AIIntentTag.DirectDamage, 80));

            // ==========================================
            // GROUP 3: Control & Manipulation (Cards 21 - 30)
            // ==========================================

            // 21. Concussive Blow | ICD: 2.5s — Deal 15 damage and Stun the target for 1.8s.
            var effConcussiveDmg = CreateDamageEffect("Effect_ConcussiveBlow_Damage", 15f, ElementType.Earth, 20f);
            var effConcussiveStun = CreateApplyStatusEffect("Effect_ConcussiveBlow_Stun", statuses["Stun"], 1.8f, 0f);
            cards.Add(CreateCard("atk_concussive_blow", "Card_ConcussiveBlow", "Concussive Blow",
                "Deal 15 damage and Stun the target for 1.8s.",
                CardRarity.Common, ElementType.Earth, CardType.Attack, 2.5f, 0.3f, TargetType.SingleEnemy, 4f, 0f,
                new CardEffectSO[] { effConcussiveDmg, effConcussiveStun }, AIIntentTag.CrowdControl, 70));

            // 22. Frost Shackles | ICD: 1.5s — Apply Slow to target enemy (reduces action and movement speed by 40% for 4s).
            var effFrostSlow = CreateApplyStatusEffect("Effect_FrostShackles_Slow", statuses["Slow"], 4f, 40f);
            cards.Add(CreateCard("skl_frost_shackles", "Card_FrostShackles", "Frost Shackles",
                "Apply Slow to target enemy (reduces action and movement speed by 40% for 4s).",
                CardRarity.Common, ElementType.Water, CardType.Skill, 1.5f, 0.3f, TargetType.SingleEnemy, 12f, 0f,
                new CardEffectSO[] { effFrostSlow }, AIIntentTag.CrowdControl, 60));

            // 23. Mesmerize | ICD: 3.5s — Hypnosis: Put target enemy to sleep for 5s; target cannot act but wakes upon taking direct damage.
            var effMesmerize = CreateApplyStatusEffect("Effect_Mesmerize_Hypnosis", statuses["Hypnosis"], 5f, 0f);
            cards.Add(CreateCard("skl_mesmerize", "Card_Mesmerize", "Mesmerize",
                "Hypnosis: Put target enemy to sleep for 5s; target cannot act but wakes upon taking direct damage.",
                CardRarity.Rare, ElementType.Light, CardType.Skill, 3.5f, 0.5f, TargetType.SingleEnemy, 10f, 0f,
                new CardEffectSO[] { effMesmerize }, AIIntentTag.CrowdControl, 75));

            // 24. Crippling Hex | ICD: 2.0s — Apply Weakness to target (reduces outgoing damage by 30% for 6s).
            var effCripplingWeakness = CreateApplyStatusEffect("Effect_CripplingHex_Weakness", statuses["Weakness"], 6f, 30f);
            cards.Add(CreateCard("skl_crippling_hex", "Card_CripplingHex", "Crippling Hex",
                "Apply Weakness to target (reduces outgoing damage by 30% for 6s).",
                CardRarity.Uncommon, ElementType.Dark, CardType.Skill, 2.0f, 0.3f, TargetType.SingleEnemy, 12f, 0f,
                new CardEffectSO[] { effCripplingWeakness }, AIIntentTag.CrowdControl, 65));

            // 25. Flashbang | ICD: 1.0s — Interrupt the target enemy's skill cast and apply a 2s Slow.
            var effFlashInterrupt = CreateApplyStatusEffect("Effect_Flashbang_Interrupt", statuses["Stun"], 0.5f, 0f);
            var effFlashSlow = CreateApplyStatusEffect("Effect_Flashbang_Slow", statuses["Slow"], 2f, 30f);
            cards.Add(CreateCard("skl_flashbang", "Card_Flashbang", "Flashbang",
                "Interrupt the target enemy's skill cast and apply a 2s Slow.",
                CardRarity.Common, ElementType.Light, CardType.Skill, 1.0f, 0.1f, TargetType.SingleEnemy, 12f, 0f,
                new CardEffectSO[] { effFlashInterrupt, effFlashSlow }, AIIntentTag.CrowdControl, 65));

            // 26. Mind Rot | ICD: 3.5s — Hypnosis: Force the target to hit the nearest enemy unit once, then Stun them for 1s.
            var effMindHypnosis = CreateApplyStatusEffect("Effect_MindRot_Hypnosis", statuses["Hypnosis"], 2f, 0f);
            var effMindStun = CreateApplyStatusEffect("Effect_MindRot_Stun", statuses["Stun"], 1.0f, 0f);
            cards.Add(CreateCard("skl_mind_rot", "Card_MindRot", "Mind Rot",
                "Hypnosis: Force the target to hit the nearest enemy unit once, then Stun them for 1s.",
                CardRarity.Epic, ElementType.Dark, CardType.Skill, 3.5f, 0.5f, TargetType.SingleEnemy, 10f, 0f,
                new CardEffectSO[] { effMindHypnosis, effMindStun }, AIIntentTag.CrowdControl, 80));

            // 27. Blizzard Blast | ICD: 4.0s — Deal 22 damage to all enemies and Slow them by 35% for 4s.
            var effBlizzardDmg = CreateDamageEffect("Effect_BlizzardBlast_Damage", 22f, ElementType.Water, 20f);
            var effBlizzardSlow = CreateApplyStatusEffect("Effect_BlizzardBlast_Slow", statuses["Slow"], 4f, 35f);
            cards.Add(CreateCard("atk_blizzard_blast", "Card_BlizzardBlast", "Blizzard Blast",
                "Deal 22 damage to all enemies and Slow them by 35% for 4s.",
                CardRarity.Epic, ElementType.Water, CardType.Attack, 4.0f, 0.7f, TargetType.AllEnemies, 15f, 8f,
                new CardEffectSO[] { effBlizzardDmg, effBlizzardSlow }, AIIntentTag.CrowdControl, 85));

            // 28. Static Field | ICD: 2.5s — Afflict target for 4s; whenever they act, they suffer 14 damage and a 0.5s micro-stun.
            var effStaticStatus = CreateApplyStatusEffect("Effect_StaticField_Status", statuses["StaticField"], 4f, 14f);
            cards.Add(CreateCard("skl_static_field", "Card_StaticField", "Static Field",
                "Afflict target for 4s; whenever they act, they suffer 14 damage and a 0.5s micro-stun.",
                CardRarity.Uncommon, ElementType.Air, CardType.Skill, 2.5f, 0.4f, TargetType.SingleEnemy, 12f, 0f,
                new CardEffectSO[] { effStaticStatus }, AIIntentTag.CrowdControl, 70));

            // 29. Disarm | ICD: 2.0s — Silence target enemy, preventing all special abilities and skill casts for 3s.
            var effDisarmSilence = CreateApplyStatusEffect("Effect_Disarm_Silence", statuses["Silence"], 3f, 0f);
            cards.Add(CreateCard("skl_disarm", "Card_Disarm", "Disarm",
                "Silence target enemy, preventing all special abilities and skill casts for 3s.",
                CardRarity.Uncommon, ElementType.Neutral, CardType.Skill, 2.0f, 0.3f, TargetType.SingleEnemy, 8f, 0f,
                new CardEffectSO[] { effDisarmSilence }, AIIntentTag.CrowdControl, 70));

            // 30. Overwhelming Dread | ICD: 3.0s — Apply 1 stack of Break and 1 stack of Weakness to all active enemies.
            var effDreadBreak = CreateApplyStatusEffect("Effect_OverwhelmingDread_Break", statuses["Break"], 5f, 1f);
            var effDreadWeakness = CreateApplyStatusEffect("Effect_OverwhelmingDread_Weakness", statuses["Weakness"], 5f, 20f);
            cards.Add(CreateCard("skl_overwhelming_dread", "Card_OverwhelmingDread", "Overwhelming Dread",
                "Apply 1 stack of Break and 1 stack of Weakness to all active enemies.",
                CardRarity.Rare, ElementType.Dark, CardType.Skill, 3.0f, 0.5f, TargetType.AllEnemies, 15f, 0f,
                new CardEffectSO[] { effDreadBreak, effDreadWeakness }, AIIntentTag.CrowdControl, 75));

            // ==========================================
            // GROUP 4: Utility, Summons & Support (Cards 31 - 40)
            // ==========================================

            // 31. First Aid | ICD: 1.5s — Restore 30 HP to target ally.
            var effFirstAid = CreateHealEffect("Effect_FirstAid_Heal", 30f, false);
            cards.Add(CreateCard("skl_first_aid", "Card_FirstAid", "First Aid",
                "Restore 30 HP to target ally.",
                CardRarity.Common, ElementType.Light, CardType.Skill, 1.5f, 0.3f, TargetType.SingleAlly, 15f, 0f,
                new CardEffectSO[] { effFirstAid }, AIIntentTag.EmergencyHeal, 75, 0.4f));

            // 32. Healing Rain | ICD: 3.0s — Restore 14 HP per second to all allies for 4s.
            var effHealingRain = CreateHealEffect("Effect_HealingRain_Heal", 14f, false);
            var effHealingRainBuff = CreateApplyStatusEffect("Effect_HealingRain_Defense", statuses["DefenseBuff"], 4f, 10f);
            cards.Add(CreateCard("skl_healing_rain", "Card_HealingRain", "Healing Rain",
                "Restore 14 HP per second to all allies for 4s.",
                CardRarity.Rare, ElementType.Water, CardType.Skill, 3.0f, 0.5f, TargetType.AllAllies, 15f, 0f,
                new CardEffectSO[] { effHealingRain, effHealingRainBuff }, AIIntentTag.SustainHeal, 80, 0.5f));

            // 33. Battle Cry | ICD: 2.5s — Increase all allies' damage output by 20% for 5s.
            var effBattleCry = CreateApplyStatusEffect("Effect_BattleCry_Buff", statuses["AttackBuff"], 5f, 20f);
            cards.Add(CreateCard("skl_battle_cry", "Card_BattleCry", "Battle Cry",
                "Increase all allies' damage output by 20% for 5s.",
                CardRarity.Uncommon, ElementType.Fire, CardType.Skill, 2.5f, 0.4f, TargetType.AllAllies, 15f, 0f,
                new CardEffectSO[] { effBattleCry }, AIIntentTag.OffensiveBuff, 70));

            // 34. Adrenaline Rush | ICD: 1.5s — Increase ally attack/cast speed by 35% and reduce current ICDs by 0.5s for 4s.
            var effAdrenalineSpeed = CreateApplyStatusEffect("Effect_AdrenalineRush_Speed", statuses["SpeedBuff"], 4f, 35f);
            var effAdrenalineCooldown = CreateCooldownEffect("Effect_AdrenalineRush_Cooldown", 0.5f, false);
            cards.Add(CreateCard("skl_adrenaline_rush", "Card_AdrenalineRush", "Adrenaline Rush",
                "Increase ally attack/cast speed by 35% and reduce current ICDs by 0.5s for 4s.",
                CardRarity.Rare, ElementType.Air, CardType.Skill, 1.5f, 0.2f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effAdrenalineSpeed, effAdrenalineCooldown }, AIIntentTag.OffensiveBuff, 75));

            // 35. Summon: Spirit Wolf | ICD: 3.5s — Summon a wolf (40 HP) that attacks targets for 12 damage every 1.5s.
            var effWolfSummon = CreateSummonEffect("Effect_SpiritWolf_Summon", 20f);
            cards.Add(CreateCard("smn_spirit_wolf", "Card_SummonSpiritWolf", "Summon: Spirit Wolf",
                "Summon a wolf (40 HP) that attacks targets for 12 damage every 1.5s.",
                CardRarity.Rare, ElementType.Earth, CardType.Summon, 3.5f, 0.7f, TargetType.GroundArea, 10f, 2f,
                new CardEffectSO[] { effWolfSummon }, AIIntentTag.SummonUnit, 70));

            // 36. Summon: Clockwork Ward | ICD: 3.5s — Summon a ward (45 HP) pulsing an 8 Shield barrier onto all nearby allies every 2s.
            var effWardSummon = CreateSummonEffect("Effect_ClockworkWard_Summon", 20f);
            cards.Add(CreateCard("smn_clockwork_ward", "Card_SummonClockworkWard", "Summon: Clockwork Ward",
                "Summon a ward (45 HP) pulsing an 8 Shield barrier onto all nearby allies every 2s.",
                CardRarity.Rare, ElementType.Light, CardType.Summon, 3.5f, 0.7f, TargetType.GroundArea, 10f, 2f,
                new CardEffectSO[] { effWardSummon }, AIIntentTag.SummonUnit, 75));

            // 37. Cleanse | ICD: 1.0s — Clear all negative status effects from target ally and grant 15 Shield.
            var effCleanseDebuffs = CreateCleanseEffect("Effect_Cleanse_Debuffs", StatusEffectType.None);
            var effCleanseShield = CreateShieldEffect("Effect_Cleanse_Shield", 15f, statuses["Shield"], 8f);
            cards.Add(CreateCard("skl_cleanse", "Card_Cleanse", "Cleanse",
                "Clear all negative status effects from target ally and grant 15 Shield.",
                CardRarity.Common, ElementType.Light, CardType.Skill, 1.0f, 0.2f, TargetType.SingleAlly, 15f, 0f,
                new CardEffectSO[] { effCleanseDebuffs, effCleanseShield }, AIIntentTag.Cleanse, 80));

            // 38. Tactical Cycle | ICD: 0.5s — Discard 1 selected card from hand and immediately draw a replacement with 0s ICD.
            var effTacticalCooldown = CreateCooldownEffect("Effect_TacticalCycle_Cooldown", 0f, false);
            cards.Add(CreateCard("skl_tactical_cycle", "Card_TacticalCycle", "Tactical Cycle",
                "Discard 1 selected card from hand and immediately draw a replacement with 0s ICD.",
                CardRarity.Common, ElementType.Neutral, CardType.Skill, 0.5f, 0.1f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effTacticalCooldown }, AIIntentTag.OffensiveBuff, 65));

            // 39. Blessing of Vitality | ICD: 2.5s — Increase an ally's Max HP by 25 for the remainder of the battle and heal them for 25.
            var effBlessingHeal = CreateHealEffect("Effect_BlessingOfVitality_Heal", 25f, false);
            cards.Add(CreateCard("skl_blessing_of_vitality", "Card_BlessingOfVitality", "Blessing of Vitality",
                "Increase an ally's Max HP by 25 for the remainder of the battle and heal them for 25.",
                CardRarity.Uncommon, ElementType.Light, CardType.Skill, 2.5f, 0.4f, TargetType.SingleAlly, 15f, 0f,
                new CardEffectSO[] { effBlessingHeal }, AIIntentTag.EmergencyHeal, 70));

            // 40. Accelerate | ICD: 2.0s — Instantly complete the ICD of all other cards currently held in your hand.
            var effAccelerate = CreateCooldownEffect("Effect_Accelerate_Complete", 0f, true);
            cards.Add(CreateCard("skl_accelerate", "Card_Accelerate", "Accelerate",
                "Instantly complete the ICD of all other cards currently held in your hand.",
                CardRarity.Epic, ElementType.Air, CardType.Skill, 2.0f, 0.3f, TargetType.Self, 0f, 0f,
                new CardEffectSO[] { effAccelerate }, AIIntentTag.OffensiveBuff, 85));

            return cards;
        }

        // ==========================================
        // Helper Factory Methods
        // ==========================================

        private static StatusEffectSO CreateStatus(string id, string assetName, string displayName, string desc, StatusEffectType type, bool isHarmful, StatusStackType stackType, int maxStacks, float tickInterval)
        {
            var status = CreateOrLoadAsset<StatusEffectSO>(FolderStatuses, assetName);
            SetPrivateField(status, "statusId", id);
            SetPrivateField(status, "statusName", displayName);
            SetPrivateField(status, "description", desc);
            SetPrivateField(status, "statusType", type);
            SetPrivateField(status, "isHarmful", isHarmful);
            SetPrivateField(status, "stackType", stackType);
            SetPrivateField(status, "maxStacks", maxStacks);
            SetPrivateField(status, "tickInterval", tickInterval);
            EditorUtility.SetDirty(status);
            return status;
        }

        private static DamageEffectSO CreateDamageEffect(string assetName, float damage, ElementType element, float breakGauge)
        {
            var effect = CreateOrLoadAsset<DamageEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "baseValue", damage);
            SetPrivateField(effect, "element", element);
            SetPrivateField(effect, "breakGaugeDamage", breakGauge);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static ShieldBashEffectSO CreateShieldBashEffect(string assetName, float damage, ElementType element, float breakGauge, int maxShieldCap = 50)
        {
            var effect = CreateOrLoadAsset<ShieldBashEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "baseValue", damage);
            SetPrivateField(effect, "element", element);
            SetPrivateField(effect, "breakGaugeDamage", breakGauge);
            SetPrivateField(effect, "maxShieldCap", maxShieldCap);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static HealEffectSO CreateHealEffect(string assetName, float heal, bool isPercent)
        {
            var effect = CreateOrLoadAsset<HealEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "baseValue", heal);
            SetPrivateField(effect, "isPercentOfMaxHp", isPercent);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static ShieldEffectSO CreateShieldEffect(string assetName, float shieldAmount, StatusEffectSO shieldStatus, float duration)
        {
            var effect = CreateOrLoadAsset<ShieldEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "baseValue", shieldAmount);
            SetPrivateField(effect, "shieldStatus", shieldStatus);
            SetPrivateField(effect, "duration", duration);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static ApplyStatusEffectSO CreateApplyStatusEffect(string assetName, StatusEffectSO status, float duration, float intensity)
        {
            var effect = CreateOrLoadAsset<ApplyStatusEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "baseValue", intensity);
            SetPrivateField(effect, "statusEffect", status);
            SetPrivateField(effect, "duration", duration);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static CleanseEffectSO CreateCleanseEffect(string assetName, StatusEffectType specificStatus)
        {
            var effect = CreateOrLoadAsset<CleanseEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "specificStatusToCleanse", specificStatus);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static CooldownModifierEffectSO CreateCooldownEffect(string assetName, float modifier, bool instantlyComplete)
        {
            var effect = CreateOrLoadAsset<CooldownModifierEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "baseValue", modifier);
            SetPrivateField(effect, "instantlyComplete", instantlyComplete);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static SummonEffectSO CreateSummonEffect(string assetName, float duration)
        {
            var effect = CreateOrLoadAsset<SummonEffectSO>(FolderEffects, assetName);
            SetPrivateField(effect, "duration", duration);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static PassiveSkillSO CreatePassive(string id, string assetName, string displayName, string desc, PassiveTrigger trigger, float threshold, CardEffectSO[] effects)
        {
            var passive = CreateOrLoadAsset<PassiveSkillSO>(FolderLeaders, assetName);
            SetPrivateField(passive, "skillId", id);
            SetPrivateField(passive, "skillName", displayName);
            SetPrivateField(passive, "description", desc);
            SetPrivateField(passive, "trigger", trigger);
            SetPrivateField(passive, "triggerThreshold", threshold);
            SetPrivateListField(passive, "effects", effects);
            EditorUtility.SetDirty(passive);
            return passive;
        }

        private static LeaderCardSO CreateLeader(string id, string assetName, string displayName, string lore, int bonusHp, float cdRecovery, ElementType primaryElement, ElementType secondaryElement, PassiveSkillSO passive, CardDataSO ultimate, float ultCharge)
        {
            var leader = CreateOrLoadAsset<LeaderCardSO>(FolderLeaders, assetName);
            SetPrivateField(leader, "leaderId", id);
            SetPrivateField(leader, "leaderName", displayName);
            SetPrivateField(leader, "characterLore", lore);
            SetPrivateField(leader, "baseBonusHp", bonusHp);
            SetPrivateField(leader, "cooldownRecoveryRate", cdRecovery);
            SetPrivateField(leader, "primaryElement", primaryElement);
            SetPrivateField(leader, "secondaryElement", secondaryElement);
            SetPrivateField(leader, "passiveSkill", passive);
            SetPrivateField(leader, "ultimateAbilityCard", ultimate);
            SetPrivateField(leader, "ultimateChargeRequired", ultCharge);
            EditorUtility.SetDirty(leader);
            return leader;
        }

        private static CardDataSO CreateCard(string id, string assetName, string displayName, string desc,
            CardRarity rarity, ElementType element, CardType type, float icd, float castTime,
            TargetType targetType, float castRange, float effectRadius, CardEffectSO[] effects,
            AIIntentTag aiIntent, int baseUtility, float emergencyThreshold = 0.3f)
        {
            var card = CreateOrLoadAsset<CardDataSO>(FolderCards, assetName);
            SetPrivateField(card, "cardId", id);
            SetPrivateField(card, "cardName", displayName);
            SetPrivateField(card, "description", desc);
            SetPrivateField(card, "rarity", rarity);
            SetPrivateField(card, "element", element);
            SetPrivateField(card, "cardType", type);
            SetPrivateField(card, "initialCooldown", icd);
            SetPrivateField(card, "castTime", castTime);
            SetPrivateField(card, "targetType", targetType);
            SetPrivateField(card, "castRange", castRange);
            SetPrivateField(card, "effectRadius", effectRadius);
            SetPrivateListField(card, "effects", effects);
            SetPrivateField(card, "primaryAIIntent", aiIntent);
            SetPrivateField(card, "baseUtilityWeight", baseUtility);
            SetPrivateField(card, "emergencyThreshold", emergencyThreshold);
            EditorUtility.SetDirty(card);
            return card;
        }

        private static void SyncCardDatabase(List<CardDataSO> cards, List<LeaderCardSO> leaders)
        {
            var database = CreateOrLoadAsset<CardDatabaseSO>("Assets/_Game/ScriptableObjects", "CardDatabase");
            SetPrivateListField(database, "allCards", cards.ToArray());
            SetPrivateListField(database, "allLeaders", leaders.ToArray());
            EditorUtility.SetDirty(database);
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace("\\", "/");
                string folder = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent))
                {
                    EnsureFolder(parent);
                }
                AssetDatabase.CreateFolder(parent, folder);
            }
        }

        private static T CreateOrLoadAsset<T>(string folder, string name) where T : ScriptableObject
        {
            string assetPath = $"{folder}/{name}.asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            return asset;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }

        private static void SetPrivateListField<T>(object target, string fieldName, T[] items)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                var list = new List<T>(items);
                field.SetValue(target, list);
            }
        }
    }
}
