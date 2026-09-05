using System.IO;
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

        [MenuItem("Tools/Card Game/Generate Sample Cards & Leader")]
        public static void GenerateSamples()
        {
            EnsureFolder(FolderCards);
            EnsureFolder(FolderLeaders);
            EnsureFolder(FolderEffects);
            EnsureFolder(FolderStatuses);

            // 1. Create Sample Status Effects
            var stunStatus = CreateOrLoadAsset<StatusEffectSO>(FolderStatuses, "Status_Stun");
            SetPrivateField(stunStatus, "statusId", "status_stun");
            SetPrivateField(stunStatus, "statusName", "Stun");
            SetPrivateField(stunStatus, "description", "Target is immobilized and cannot move or cast cards.");
            SetPrivateField(stunStatus, "statusType", StatusEffectType.Stun);
            SetPrivateField(stunStatus, "isHarmful", true);
            EditorUtility.SetDirty(stunStatus);

            var burnStatus = CreateOrLoadAsset<StatusEffectSO>(FolderStatuses, "Status_Burn");
            SetPrivateField(burnStatus, "statusId", "status_burn");
            SetPrivateField(burnStatus, "statusName", "Burn");
            SetPrivateField(burnStatus, "description", "Target is ignited, taking periodic Fire damage every second.");
            SetPrivateField(burnStatus, "statusType", StatusEffectType.Burn);
            SetPrivateField(burnStatus, "isHarmful", true);
            SetPrivateField(burnStatus, "tickInterval", 1.0f);
            EditorUtility.SetDirty(burnStatus);

            var defenseBuff = CreateOrLoadAsset<StatusEffectSO>(FolderStatuses, "Status_DefenseBuff");
            SetPrivateField(defenseBuff, "statusId", "status_defense_buff");
            SetPrivateField(defenseBuff, "statusName", "Iron Defense");
            SetPrivateField(defenseBuff, "description", "Hardens defenses, reducing incoming damage.");
            SetPrivateField(defenseBuff, "statusType", StatusEffectType.DefenseBuff);
            SetPrivateField(defenseBuff, "isHarmful", false);
            EditorUtility.SetDirty(defenseBuff);

            // 2. Create Sample Card Effects (No stat scaling)
            var fireballDmg = CreateOrLoadAsset<DamageEffectSO>(FolderEffects, "Effect_Fireball_Damage");
            SetPrivateField(fireballDmg, "baseValue", 25f);
            SetPrivateField(fireballDmg, "element", ElementType.Fire);
            SetPrivateField(fireballDmg, "breakGaugeDamage", 15f);
            EditorUtility.SetDirty(fireballDmg);

            var fireballBurn = CreateOrLoadAsset<ApplyStatusEffectSO>(FolderEffects, "Effect_Fireball_Burn");
            SetPrivateField(fireballBurn, "baseValue", 5f);
            SetPrivateField(fireballBurn, "statusEffect", burnStatus);
            SetPrivateField(fireballBurn, "duration", 4f);
            EditorUtility.SetDirty(fireballBurn);

            var swiftSlashDmg = CreateOrLoadAsset<DamageEffectSO>(FolderEffects, "Effect_SwiftSlash_Damage");
            SetPrivateField(swiftSlashDmg, "baseValue", 14f);
            SetPrivateField(swiftSlashDmg, "element", ElementType.Neutral);
            SetPrivateField(swiftSlashDmg, "breakGaugeDamage", 5f);
            EditorUtility.SetDirty(swiftSlashDmg);

            var teamHeal = CreateOrLoadAsset<HealEffectSO>(FolderEffects, "Effect_HealingRain_Heal");
            SetPrivateField(teamHeal, "baseValue", 30f);
            SetPrivateField(teamHeal, "isPercentOfMaxHp", false);
            EditorUtility.SetDirty(teamHeal);

            var cleanseDebuff = CreateOrLoadAsset<CleanseEffectSO>(FolderEffects, "Effect_HealingRain_Cleanse");
            EditorUtility.SetDirty(cleanseDebuff);

            var shockwaveDmg = CreateOrLoadAsset<DamageEffectSO>(FolderEffects, "Effect_EarthSlam_Damage");
            SetPrivateField(shockwaveDmg, "baseValue", 18f);
            SetPrivateField(shockwaveDmg, "element", ElementType.Earth);
            SetPrivateField(shockwaveDmg, "breakGaugeDamage", 35f);
            EditorUtility.SetDirty(shockwaveDmg);

            var shockwaveStun = CreateOrLoadAsset<ApplyStatusEffectSO>(FolderEffects, "Effect_EarthSlam_Stun");
            SetPrivateField(shockwaveStun, "baseValue", 0f);
            SetPrivateField(shockwaveStun, "statusEffect", stunStatus);
            SetPrivateField(shockwaveStun, "duration", 2f);
            EditorUtility.SetDirty(shockwaveStun);

            // 3. Create Sample Play Cards
            // Card 1: Fireball
            var cardFireball = CreateOrLoadAsset<CardDataSO>(FolderCards, "Card_Fireball");
            SetPrivateField(cardFireball, "cardId", "atk_fireball_01");
            SetPrivateField(cardFireball, "cardName", "Fireball");
            SetPrivateField(cardFireball, "description", "Launches a blazing sphere dealing 25 Fire damage, applying 15 Break points, and inflicting Burn for 4 seconds.");
            SetPrivateField(cardFireball, "rarity", CardRarity.Common);
            SetPrivateField(cardFireball, "element", ElementType.Fire);
            SetPrivateField(cardFireball, "cardType", CardType.Attack);
            SetPrivateField(cardFireball, "energyCost", 2);
            SetPrivateField(cardFireball, "initialDrawCooldown", 1.0f);
            SetPrivateField(cardFireball, "castTime", 0.3f);
            SetPrivateField(cardFireball, "cardCooldown", 3.0f);
            SetPrivateField(cardFireball, "targetType", TargetType.SingleEnemy);
            SetPrivateField(cardFireball, "castRange", 12f);
            SetPrivateListField(cardFireball, "effects", new CardEffectSO[] { fireballDmg, fireballBurn });
            SetPrivateField(cardFireball, "primaryAIIntent", AIIntentTag.DirectDamage);
            SetPrivateField(cardFireball, "baseUtilityWeight", 70);
            EditorUtility.SetDirty(cardFireball);

            // Card 2: Swift Slash
            var cardSwiftSlash = CreateOrLoadAsset<CardDataSO>(FolderCards, "Card_SwiftSlash");
            SetPrivateField(cardSwiftSlash, "cardId", "atk_swift_slash_01");
            SetPrivateField(cardSwiftSlash, "cardName", "Swift Slash");
            SetPrivateField(cardSwiftSlash, "description", "A swift physical strike dealing 14 damage with very low draw lockout and recovery cooldown.");
            SetPrivateField(cardSwiftSlash, "rarity", CardRarity.Common);
            SetPrivateField(cardSwiftSlash, "element", ElementType.Neutral);
            SetPrivateField(cardSwiftSlash, "cardType", CardType.Attack);
            SetPrivateField(cardSwiftSlash, "energyCost", 1);
            SetPrivateField(cardSwiftSlash, "initialDrawCooldown", 0.5f);
            SetPrivateField(cardSwiftSlash, "castTime", 0.0f);
            SetPrivateField(cardSwiftSlash, "cardCooldown", 1.2f);
            SetPrivateField(cardSwiftSlash, "targetType", TargetType.SingleEnemy);
            SetPrivateField(cardSwiftSlash, "castRange", 3f);
            SetPrivateListField(cardSwiftSlash, "effects", new CardEffectSO[] { swiftSlashDmg });
            SetPrivateField(cardSwiftSlash, "primaryAIIntent", AIIntentTag.DirectDamage);
            SetPrivateField(cardSwiftSlash, "baseUtilityWeight", 55);
            EditorUtility.SetDirty(cardSwiftSlash);

            // Card 3: Healing Rain
            var cardHealingRain = CreateOrLoadAsset<CardDataSO>(FolderCards, "Card_HealingRain");
            SetPrivateField(cardHealingRain, "cardId", "skl_healing_rain_01");
            SetPrivateField(cardHealingRain, "cardName", "Healing Rain");
            SetPrivateField(cardHealingRain, "description", "Summons purifying rain that restores 30 Health to all allies and cleanses harmful status effects.");
            SetPrivateField(cardHealingRain, "rarity", CardRarity.Rare);
            SetPrivateField(cardHealingRain, "element", ElementType.Water);
            SetPrivateField(cardHealingRain, "cardType", CardType.Skill);
            SetPrivateField(cardHealingRain, "energyCost", 2);
            SetPrivateField(cardHealingRain, "initialDrawCooldown", 1.5f);
            SetPrivateField(cardHealingRain, "castTime", 0.5f);
            SetPrivateField(cardHealingRain, "cardCooldown", 6.0f);
            SetPrivateField(cardHealingRain, "targetType", TargetType.AllAllies);
            SetPrivateField(cardHealingRain, "castRange", 15f);
            SetPrivateListField(cardHealingRain, "effects", new CardEffectSO[] { teamHeal, cleanseDebuff });
            SetPrivateField(cardHealingRain, "primaryAIIntent", AIIntentTag.EmergencyHeal);
            SetPrivateField(cardHealingRain, "baseUtilityWeight", 85);
            SetPrivateField(cardHealingRain, "emergencyThreshold", 0.4f);
            EditorUtility.SetDirty(cardHealingRain);

            // Card 4: Earth Slam (AoE Stun & High Break)
            var cardEarthSlam = CreateOrLoadAsset<CardDataSO>(FolderCards, "Card_EarthSlam");
            SetPrivateField(cardEarthSlam, "cardId", "atk_earth_slam_01");
            SetPrivateField(cardEarthSlam, "cardName", "Earth Slam");
            SetPrivateField(cardEarthSlam, "description", "Slams the ground dealing 18 Earth damage, 35 Break points, and stunning all enemies for 2 seconds.");
            SetPrivateField(cardEarthSlam, "rarity", CardRarity.Epic);
            SetPrivateField(cardEarthSlam, "element", ElementType.Earth);
            SetPrivateField(cardEarthSlam, "cardType", CardType.Attack);
            SetPrivateField(cardEarthSlam, "energyCost", 3);
            SetPrivateField(cardEarthSlam, "initialDrawCooldown", 2.0f);
            SetPrivateField(cardEarthSlam, "castTime", 0.8f);
            SetPrivateField(cardEarthSlam, "cardCooldown", 7.0f);
            SetPrivateField(cardEarthSlam, "targetType", TargetType.AllEnemies);
            SetPrivateField(cardEarthSlam, "castRange", 8f);
            SetPrivateField(cardEarthSlam, "effectRadius", 5f);
            SetPrivateListField(cardEarthSlam, "effects", new CardEffectSO[] { shockwaveDmg, shockwaveStun });
            SetPrivateField(cardEarthSlam, "primaryAIIntent", AIIntentTag.CrowdControl);
            SetPrivateField(cardEarthSlam, "baseUtilityWeight", 80);
            EditorUtility.SetDirty(cardEarthSlam);

            // 4. Create Leader Card & Ultimate
            // Ultimate: Heroic Rally
            var ultimateEffectDmg = CreateOrLoadAsset<DamageEffectSO>(FolderEffects, "Effect_HeroicRally_Damage");
            SetPrivateField(ultimateEffectDmg, "baseValue", 50f);
            SetPrivateField(ultimateEffectDmg, "element", ElementType.Light);
            SetPrivateField(ultimateEffectDmg, "breakGaugeDamage", 50f);
            EditorUtility.SetDirty(ultimateEffectDmg);

            var ultimateCard = CreateOrLoadAsset<CardDataSO>(FolderCards, "Card_Ultimate_HeroicRally");
            SetPrivateField(ultimateCard, "cardId", "ult_heroic_rally");
            SetPrivateField(ultimateCard, "cardName", "Heroic Rally");
            SetPrivateField(ultimateCard, "description", "Leader Ultimate: Unleashes a radiant strike dealing 50 Light damage, 50 Break points, and fortifying all allies.");
            SetPrivateField(ultimateCard, "rarity", CardRarity.Legendary);
            SetPrivateField(ultimateCard, "element", ElementType.Light);
            SetPrivateField(ultimateCard, "cardType", CardType.Skill);
            SetPrivateField(ultimateCard, "energyCost", 0);
            SetPrivateField(ultimateCard, "initialDrawCooldown", 0f);
            SetPrivateField(ultimateCard, "castTime", 1.0f);
            SetPrivateField(ultimateCard, "cardCooldown", 15.0f);
            SetPrivateField(ultimateCard, "targetType", TargetType.AllEnemies);
            SetPrivateListField(ultimateCard, "effects", new CardEffectSO[] { ultimateEffectDmg });
            EditorUtility.SetDirty(ultimateCard);

            // Leader Passive: Vanguard Will
            var passiveEffect = CreateOrLoadAsset<ApplyStatusEffectSO>(FolderEffects, "Effect_Passive_VanguardShield");
            SetPrivateField(passiveEffect, "baseValue", 50f);
            SetPrivateField(passiveEffect, "statusEffect", defenseBuff);
            SetPrivateField(passiveEffect, "duration", 6f);
            EditorUtility.SetDirty(passiveEffect);

            var leaderPassive = CreateOrLoadAsset<PassiveSkillSO>(FolderLeaders, "Passive_VanguardWill");
            SetPrivateField(leaderPassive, "skillId", "pas_vanguard_will");
            SetPrivateField(leaderPassive, "skillName", "Vanguard Will");
            SetPrivateField(leaderPassive, "description", "When Health drops below 30%, automatically grants Iron Defense for 6 seconds.");
            SetPrivateField(leaderPassive, "trigger", PassiveTrigger.OnHealthBelowThreshold);
            SetPrivateField(leaderPassive, "triggerThreshold", 0.3f);
            SetPrivateListField(leaderPassive, "effects", new CardEffectSO[] { passiveEffect });
            EditorUtility.SetDirty(leaderPassive);

            // Leader Card: Aiden, Vanguard Commander
            var leaderKnight = CreateOrLoadAsset<LeaderCardSO>(FolderLeaders, "Leader_KnightCommander");
            SetPrivateField(leaderKnight, "leaderId", "leader_knight_commander");
            SetPrivateField(leaderKnight, "leaderName", "Aiden, Vanguard Commander");
            SetPrivateField(leaderKnight, "characterLore", "A steadfast commander who protects allies on the frontline and turns the tide of battle.");
            SetPrivateField(leaderKnight, "baseBonusHp", 150);
            SetPrivateField(leaderKnight, "baseEnergyRegenRate", 1.2f);
            SetPrivateField(leaderKnight, "primaryElement", ElementType.Light);
            SetPrivateField(leaderKnight, "passiveSkill", leaderPassive);
            SetPrivateField(leaderKnight, "ultimateAbilityCard", ultimateCard);
            SetPrivateField(leaderKnight, "ultimateChargeRequired", 100f);
            EditorUtility.SetDirty(leaderKnight);

            // 5. Create / Update Card Database
            var database = CreateOrLoadAsset<CardDatabaseSO>("Assets/_Game/ScriptableObjects", "CardDatabase");
            SetPrivateListField(database, "allCards", new CardDataSO[] { cardFireball, cardSwiftSlash, cardHealingRain, cardEarthSlam, ultimateCard });
            SetPrivateListField(database, "allLeaders", new LeaderCardSO[] { leaderKnight });
            EditorUtility.SetDirty(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=green><b>[SampleCardGenerator]</b> Successfully generated English sample cards, leader, ultimate, passives, and status effects!</color>");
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
            var field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }

        private static void SetPrivateListField<T>(object target, string fieldName, T[] items)
        {
            var field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                var list = new System.Collections.Generic.List<T>(items);
                field.SetValue(target, list);
            }
        }
    }
}
