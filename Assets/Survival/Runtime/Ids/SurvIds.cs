using System;
using System.Collections.Generic;

namespace Survival.Domain.Ids
{
    /// <summary>
    /// SURV-P0 stable IDs. Logic and data tables must use these strings only.
    /// Display names live in the baked ThemePack, never here.
    /// </summary>
    public static class SurvIds
    {
        public const string SystemsApi = "survival_core_v1";
        public const string SurvivalCoreApi = "survival_core.api";
        public const string PackSystemsApi = "pack.systems_api";
        public const string PackPath = "pack.path";

        public const string ThemeIdFantasyKingdomA = "theme.id.fantasy_kingdom_a";
        public const string FlavorIdFantasyKingdomA = "flavor.id.fantasy_kingdom_a";
        public const string FlavorBundleId = "flavor.bundle_id";
        public const string FlavorAppName = "flavor.app_name";
        public const string FlavorIcon = "flavor.icon";
        public const string FlavorSplash = "flavor.splash";
        public const string FlavorThemeId = "flavor.theme_id";

        public const string SysBase = "sys.base";
        public const string SysResearch = "sys.research";
        public const string SysHeroes = "sys.heroes";
        public const string SysAlliance = "sys.alliance";
        public const string SysWorld = "sys.world";
        public const string SysBattles = "sys.battles";
        public const string SysEnergy = "sys.energy";
        public const string SysEvents = "sys.events";
        public const string SysIap = "sys.iap";
        public const string SysFtue = "sys.ftue";
        public const string SysMeta = "sys.meta";

        public const string ResEnergy = "res.energy";
        public const string ResSoft = "res.soft";
        public const string ResHard = "res.hard";
        public const string ResSpeedupM = "res.speedup_m";
        public const string ResHeroXp = "res.hero_xp";
        public const string ResAllianceGift = "res.alliance_gift";
        public const string ResEventScore = "res.event_score";
        public const string ResStone = "res.stone";
        public const string ResWood = "res.wood";
        public const string ResFood = "res.food";

        /// <summary>War Banner charges: a runner squad boost, one charge per new runner level cleared (power_packs.json).</summary>
        public const string ResRunnerBoost = "res.runner_boost";

        /// <summary>Unopened War Chests: dropped by won battles and runner levels, opened for resources when an upgrade is short (Base/Resupply.cs).</summary>
        public const string ResWarChest = "res.war_chest";

        public const string BuildingHq = "building.hq";
        public const string BuildingBarracks = "building.barracks";
        public const string BuildingEconomy = "building.economy";
        public const string BuildingResearch = "building.research";
        public const string BuildingHeroHall = "building.hero_hall";
        public const string BuildingWall = "building.wall";
        public const string BuildingAlliance = "building.alliance";
        public const string BuildingWarehouse = "building.warehouse";
        public const string BuildingWorkshop = "building.workshop";

        public const string BaseQueueBuild = "base.queue.build";
        public const string BaseQueueUpgrade = "base.queue.upgrade";
        public const string BaseActionPlace = "base.action.place";
        public const string BaseActionUpgrade = "base.action.upgrade";
        public const string BaseActionCollect = "base.action.collect";

        public const string ResearchOffense1 = "research.offense_1";
        public const string ResearchDefense1 = "research.defense_1";
        public const string ResearchEconomy1 = "research.economy_1";
        public const string ResearchMarch1 = "research.march_1";
        public const string ResearchHero1 = "research.hero_1";

        public const string HeroSlot01 = "hero.slot_01";
        public const string HeroArchetypeTank = "hero.archetype.tank";
        public const string HeroArchetypeDps = "hero.archetype.dps";
        public const string HeroArchetypeSupport = "hero.archetype.support";
        public const string HeroArchetypeRanged = "hero.archetype.ranged";
        public const string HeroRarityCommon = "hero.rarity.common";
        public const string HeroRarityRare = "hero.rarity.rare";
        public const string HeroRarityEpic = "hero.rarity.epic";
        public const string HeroRarityLegendary = "hero.rarity.legendary";
        public const string HeroStatAtk = "hero.stat.atk";
        public const string HeroStatHp = "hero.stat.hp";
        public const string HeroStatDef = "hero.stat.def";
        public const string HeroStatPower = "hero.stat.power";

        public const string AllianceOrg = "alliance.org";
        public const string AllianceRankLeader = "alliance.rank.leader";
        public const string AllianceRankOfficer = "alliance.rank.officer";
        public const string AllianceRankMember = "alliance.rank.member";
        public const string AllianceActionCreate = "alliance.action.create";
        public const string AllianceActionJoin = "alliance.action.join";
        public const string AllianceActionLeave = "alliance.action.leave";
        public const string AllianceActionKick = "alliance.action.kick";
        public const string AllianceChat = "alliance.chat";
        public const string AllianceGift = "alliance.gift";
        public const string AllianceWar = "alliance.war";

        public const string WorldNodeTypeHome = "world.node_type.home";
        public const string WorldNodeTypeGather = "world.node_type.gather";
        public const string WorldNodeTypeBuild = "world.node_type.build";
        public const string WorldNodeTypeGuild = "world.node_type.guild";
        public const string WorldNodeTypeFight = "world.node_type.fight";
        public const string WorldNodeTypeExplore = "world.node_type.explore";
        public const string WorldNodeHome01 = "world.node.home_01";
        public const string WorldNodeGather01 = "world.node.gather_01";
        public const string WorldNodeBuild01 = "world.node.build_01";
        public const string WorldNodeGuild01 = "world.node.guild_01";
        public const string WorldNodeFight01 = "world.node.fight_01";
        public const string WorldNodeExplore01 = "world.node.explore_01";
        public const string WorldMapCampaign = "world.map.campaign";
        public const string WorldActionMarch = "world.action.march";
        public const string WorldActionScout = "world.action.scout";
        public const string WorldActionGather = "world.action.gather";
        public const string WorldFog = "world.fog";

        public const string BattleModePve = "battle.mode.pve";
        public const string BattleModePvp = "battle.mode.pvp";
        public const string BattleFormationFront = "battle.formation.front";
        public const string BattleFormationMid = "battle.formation.mid";
        public const string BattleFormationBack = "battle.formation.back";
        public const string BattleResultWin = "battle.result.win";
        public const string BattleResultLose = "battle.result.lose";
        public const string BattleResultFlee = "battle.result.flee";
        public const string BattleActionStart = "battle.action.start";
        public const string BattleActionAuto = "battle.action.auto";
        public const string BattleActionSkip = "battle.action.skip";

        public const string EnergyMeterMain = "energy.meter.main";
        public const string EnergyActionMarch = "energy.action.march";
        public const string EnergyActionBattle = "energy.action.battle";
        public const string EnergyActionGather = "energy.action.gather";
        public const string EnergyActionBuildRush = "energy.action.build_rush";

        public const string EventTypeSiege = "event.type.siege";
        public const string EventTypeGuildCrusade = "event.type.guild_crusade";
        public const string EventTypeBanner = "event.type.banner";

        public const string SkuEnergyS = "sku.energy_s";
        public const string SkuEnergyM = "sku.energy_m";
        public const string SkuEnergyL = "sku.energy_l";
        public const string SkuHardS = "sku.hard_s";
        public const string SkuHardM = "sku.hard_m";
        public const string SkuHardL = "sku.hard_l";
        public const string SkuHardXl = "sku.hard_xl";
        public const string SkuHardXxl = "sku.hard_xxl";
        public const string SkuHardMega = "sku.hard_mega";
        public const string SkuPowerT1 = "sku.power_t1";
        public const string SkuPowerT2 = "sku.power_t2";
        public const string SkuPowerT3 = "sku.power_t3";
        public const string SkuPowerT4 = "sku.power_t4";
        public const string SkuPowerT5 = "sku.power_t5";
        public const string SkuPowerT6 = "sku.power_t6";
        public const string SkuPowerBreakthrough = "sku.power_breakthrough";
        public const string SkuSpeedupBundle = "sku.speedup_bundle";
        public const string SkuStarterPack = "sku.starter_pack";

        /// <summary>$1.99: one extra builder for 12 hours (offered when every builder is busy).</summary>
        public const string SkuTempBuilder = "sku.temp_builder";

        /// <summary>$4.99 one-time: permanent second builder slot.</summary>
        public const string SkuPermanentBuilder = "sku.permanent_builder";

        /// <summary>$4.99/mo subscription: Royal Charter (daily gems, second builder while subscribed, auto-collecting farms).</summary>
        public const string SkuRoyalCharter = "sku.royal_charter";

        /// <summary>Rotating $1.99 Wandering Merchant bundles tailored to upgrade shortages.</summary>
        public const string SkuMerchantBundle = "sku.merchant_bundle";
        public const string SkuMerchantMason = "sku.merchant_mason";
        public const string SkuMerchantTimber = "sku.merchant_timber";
        public const string SkuMerchantHarvest = "sku.merchant_harvest";
        public const string SkuMerchantClockmaker = "sku.merchant_clockmaker";

        public const string SkuPassSeason = "sku.pass_season";
        public const string SkuTrackPremium = "sku.track_premium";
        public const string SkuTrackRoyal = "sku.track_royal";
        public const string SkuTrackRoyalUpgrade = "sku.track_royal_upgrade";

        /// <summary>Featured hero bundle product-id suffix prefix: sku.hero_bundle_&lt;hero slug&gt;.</summary>
        public const string SkuHeroBundlePrefix = "sku.hero_bundle_";
        public const string SkuHeroBundleOakenshield = "sku.hero_bundle_oakenshield";
        public const string SkuHeroBundleStormcrest = "sku.hero_bundle_stormcrest";
        public const string SkuHeroBundleEmberfang = "sku.hero_bundle_emberfang";
        public const string SkuHeroBundleSeraphine = "sku.hero_bundle_seraphine";
        public const string SkuHeroBundleKaelen = "sku.hero_bundle_kaelen";

        public const string SkuSkinRowanCoat = "sku.skin_rowan_coat";
        public const string SkuEventSiegePack = "sku.event_siege_pack";
        public const string SkuEventGuildCrusadePack = "sku.event_guild_crusade_pack";
        public const string SkuEventBannerPack = "sku.event_banner_pack";

        public const string EntSkinRowanCoat = "ent.skin.rowan_coat";
        public const string SkinRowanCoat = "skin.rowan_coat";

        public const string FtueStepBoot = "ftue.step.boot";
        public const string FtueStepPlaceHq = "ftue.step.place_hq";
        public const string FtueStepFirstBuild = "ftue.step.first_build";
        public const string FtueStepFirstMarch = "ftue.step.first_march";
        public const string FtueStepFirstBattle = "ftue.step.first_battle";
        public const string FtueStepAllianceIntro = "ftue.step.alliance_intro";
        public const string FtueFlagComplete = "ftue.flag.complete";

        public const string ThemeABuildingHqKeep = "theme_a.building.hq.keep";
        public const string ThemeAHeroKnight01 = "theme_a.hero.knight_01";
        public const string ThemeAHeroSirAldricRear = "theme_a.hero.sir_aldric_rear";
        public const string ThemeAHeroSirAldricRear512 = "theme_a.hero.sir_aldric_rear_512";
        public const string ThemeAThreatDarkness01 = "theme_a.threat.darkness_01";
        public const string ThemeAWorldChipDarkKeep = "theme_a.world.chip.dark_keep";
        public const string ThemeAStoreIcon = "theme_a.store.icon";
        public const string ThemeAAllianceLabel = "theme_a.alliance.label";
        public const string ThemeAMapLabel = "theme_a.map.label";
        public const string ThemeANodeHomeCottage = "theme_a.node.home_cottage";
        public const string ThemeANodeGatherQuarry = "theme_a.node.gather_quarry";
        public const string ThemeANodeGatherQuarryMap = "theme_a.node.gather_quarry_map";
        public const string ThemeANodeBuildOutpost = "theme_a.node.build_outpost";
        public const string ThemeANodeGuildFort = "theme_a.node.guild_fort";
        public const string ThemeANodeFightDarkKeep = "theme_a.node.fight_dark_keep";
        public const string ThemeANodeExploreRuins = "theme_a.node.explore_ruins";

        // Hook slice (world + quest): base plots are instances of existing buildings.
        public const string BasePlotHq01 = "base.plot.hq_01";
        public const string BasePlotFarm01 = "base.plot.farm_01";
        public const string BasePlotLumber01 = "base.plot.lumber_01";
        public const string BasePlotFarm02 = "base.plot.farm_02";
        public const string BasePlotLumber02 = "base.plot.lumber_02";

        /// <summary>Village Forge: an instance of <see cref="BuildingWorkshop"/> (no new building id).</summary>
        public const string BasePlotForge01 = "base.plot.forge_01";

        public const string QuestChainStarter = "quest.chain.starter";
        public const string QuestStarterCollect = "quest.starter.collect";
        public const string QuestStarterGather = "quest.starter.gather";
        public const string QuestStarterUpgradeHq = "quest.starter.upgrade_hq";
        public const string QuestFreeCollect5 = "quest.free.collect_5";
        public const string QuestFreeEconomyLv2 = "quest.free.economy_lv2";
        public const string QuestFreeForgeLv2 = "quest.free.forge_lv2";
        public const string QuestFreeHq3 = "quest.free.hq_3";
        public const string QuestFreeGather2 = "quest.free.gather_2";
        public const string QuestFreeCollect10 = "quest.free.collect_10";
        public const string QuestFreeEconomyLv3 = "quest.free.economy_lv3";
        public const string QuestFreeHq4 = "quest.free.hq_4";
        public const string QuestFreeForgeLv3 = "quest.free.forge_lv3";
        public const string QuestFreeCollect20 = "quest.free.collect_20";
        public const string QuestFreeHq5 = "quest.free.hq_5";
        public const string QuestFreeEconomyLv4 = "quest.free.economy_lv4";
        public const string QuestFreeGather3 = "quest.free.gather_3";
        public const string QuestFreeHq6 = "quest.free.hq_6";
        public const string QuestFreeForgeLv4 = "quest.free.forge_lv4";
        public const string QuestFreeCollect40 = "quest.free.collect_40";
        public const string QuestFreeHq7 = "quest.free.hq_7";
        public const string QuestFreeEconomyLv5 = "quest.free.economy_lv5";
        public const string QuestFreeCollect60 = "quest.free.collect_60";
        public const string QuestFreeHq8 = "quest.free.hq_8";
        public const string QuestFreeForgeLv5 = "quest.free.forge_lv5";
        public const string QuestFreeEconomyLv6 = "quest.free.economy_lv6";
        public const string QuestFreeGather3b = "quest.free.gather_3b";
        public const string QuestFreeCollect100 = "quest.free.collect_100";
        public const string QuestFreeHq9 = "quest.free.hq_9";
        public const string QuestFreeForgeLv6 = "quest.free.forge_lv6";
        public const string QuestFreeCollect150 = "quest.free.collect_150";
        public const string QuestFreeHq10 = "quest.free.hq_10";
        public const string QuestFreeCollect250 = "quest.free.collect_250";
        public const string QuestObjectiveCollect = "quest.objective.collect";
        public const string QuestObjectiveGather = "quest.objective.gather";
        public const string QuestObjectiveReachLevel = "quest.objective.reach_level";

        public const string StoreGemShop = "store.gem_shop";
        public const string OfferGemsS = "offer.gems_s";
        public const string OfferGemsM = "offer.gems_m";
        public const string OfferGemsL = "offer.gems_l";
        public const string OfferGemsXl = "offer.gems_xl";
        public const string OfferGemsXxl = "offer.gems_xxl";
        public const string OfferGemsMega = "offer.gems_mega";
        public const string OfferSpeedup15 = "offer.speedup_15";
        public const string OfferFreeGift = "offer.free_gift";

        // Power-up pack ladder (power_packs.json): one-time starter & breakthrough, then tiers t1..t6 ($0.99 .. $39.99 in Theme A).
        public const string StorePowerPacks = "store.power_packs";
        public const string OfferPowerStarter = "offer.power_starter";
        public const string OfferPowerBreakthrough = "offer.power_breakthrough";
        public const string OfferPowerT1 = "offer.power_t1";
        public const string OfferPowerT2 = "offer.power_t2";
        public const string OfferPowerT3 = "offer.power_t3";
        public const string OfferPowerT4 = "offer.power_t4";
        public const string OfferPowerT5 = "offer.power_t5";
        public const string OfferPowerT6 = "offer.power_t6";

        public const string StoreRewardTrack = "store.reward_track";
        public const string OfferTrackPremium = "offer.track_premium";
        public const string OfferTrackRoyal = "offer.track_royal";
        public const string OfferTrackRoyalUpgrade = "offer.track_royal_upgrade";

        public const string StoreFeaturedHeroes = "store.featured_heroes";
        public const string OfferHeroBundlePrefix = "offer.hero_bundle_";
        public const string OfferHeroBundleOakenshield = "offer.hero_bundle_oakenshield";
        public const string OfferHeroBundleStormcrest = "offer.hero_bundle_stormcrest";
        public const string OfferHeroBundleEmberfang = "offer.hero_bundle_emberfang";
        public const string OfferHeroBundleSeraphine = "offer.hero_bundle_seraphine";
        public const string OfferHeroBundleKaelen = "offer.hero_bundle_kaelen";

        public const string StoreSkins = "store.skins";
        public const string OfferSkinRowanCoat = "offer.skin_rowan_coat";

        public const string StoreEventSiege = "store.event_siege";
        public const string StoreEventGuildCrusade = "store.event_guild_crusade";
        public const string StoreEventBanner = "store.event_banner";
        public const string OfferEventSiegePack = "offer.event_siege_pack";
        public const string OfferEventGuildCrusadePack = "offer.event_guild_crusade_pack";
        public const string OfferEventBannerPack = "offer.event_banner_pack";

        public const string GiftSchedulerFree = "gift.scheduler.free";
        public const string GiftGold = "gift.gold";
        public const string GiftSpeedup5 = "gift.speedup_5";
        public const string GiftEnergy = "gift.energy";
        public const string GiftGems = "gift.gems";
        public const string GiftGemsRare = "gift.gems_rare";

        public static readonly IReadOnlyList<string> BasePlots = new[]
        {
            BasePlotHq01, BasePlotFarm01, BasePlotLumber01, BasePlotFarm02, BasePlotLumber02, BasePlotForge01
        };

        public static readonly IReadOnlyList<string> QuestStepsStarter = new[]
        {
            QuestStarterCollect, QuestStarterGather, QuestStarterUpgradeHq,
            QuestFreeCollect5, QuestFreeEconomyLv2, QuestFreeForgeLv2,
            QuestFreeHq3, QuestFreeGather2, QuestFreeCollect10,
            QuestFreeEconomyLv3, QuestFreeHq4, QuestFreeForgeLv3,
            QuestFreeCollect20, QuestFreeHq5, QuestFreeEconomyLv4,
            QuestFreeGather3, QuestFreeHq6, QuestFreeForgeLv4,
            QuestFreeCollect40, QuestFreeHq7, QuestFreeEconomyLv5,
            QuestFreeCollect60, QuestFreeHq8, QuestFreeForgeLv5,
            QuestFreeEconomyLv6, QuestFreeGather3b, QuestFreeCollect100,
            QuestFreeHq9, QuestFreeForgeLv6, QuestFreeCollect150,
            QuestFreeHq10, QuestFreeCollect250
        };

        public static readonly IReadOnlyList<string> Stores = new[]
        {
            StoreGemShop, StorePowerPacks, StoreRewardTrack, StoreFeaturedHeroes, StoreSkins,
            StoreEventSiege, StoreEventGuildCrusade, StoreEventBanner
        };

        public static readonly IReadOnlyList<string> Offers = new[]
        {
            OfferGemsS, OfferGemsM, OfferGemsL, OfferGemsXl, OfferGemsXxl, OfferGemsMega, OfferSpeedup15, OfferFreeGift
        };

        public static readonly IReadOnlyList<string> PowerOffers = new[]
        {
            OfferPowerStarter, OfferPowerBreakthrough, OfferPowerT1, OfferPowerT2, OfferPowerT3, OfferPowerT4, OfferPowerT5, OfferPowerT6
        };

        public static readonly IReadOnlyList<string> TrackOffers = new[]
        {
            OfferTrackPremium, OfferTrackRoyal, OfferTrackRoyalUpgrade
        };

        public static readonly IReadOnlyList<string> FeaturedHeroOffers = new[]
        {
            OfferHeroBundleOakenshield, OfferHeroBundleStormcrest, OfferHeroBundleEmberfang,
            OfferHeroBundleSeraphine, OfferHeroBundleKaelen
        };

        public static readonly IReadOnlyList<string> SkinOffers = new[] { OfferSkinRowanCoat };

        public static readonly IReadOnlyList<string> EventPackOffers = new[]
        {
            OfferEventSiegePack, OfferEventGuildCrusadePack, OfferEventBannerPack
        };

        public static readonly IReadOnlyList<string> Gifts = new[]
        {
            GiftGold, GiftSpeedup5, GiftEnergy, GiftGems, GiftGemsRare
        };

        public static readonly IReadOnlyList<string> Modules = new[]
        {
            SysBase, SysResearch, SysHeroes, SysAlliance, SysWorld, SysBattles,
            SysEnergy, SysEvents, SysIap, SysFtue, SysMeta
        };

        public static readonly IReadOnlyList<string> Resources = new[]
        {
            ResEnergy, ResSoft, ResHard, ResSpeedupM, ResHeroXp, ResAllianceGift, ResEventScore,
            ResStone, ResWood, ResFood, ResRunnerBoost, ResWarChest
        };

        public static readonly IReadOnlyList<string> Buildings = new[]
        {
            BuildingHq, BuildingBarracks, BuildingEconomy, BuildingResearch, BuildingHeroHall,
            BuildingWall, BuildingAlliance, BuildingWarehouse, BuildingWorkshop
        };

        public static readonly IReadOnlyList<string> WorldNodeTypes = new[]
        {
            WorldNodeTypeHome, WorldNodeTypeGather, WorldNodeTypeBuild,
            WorldNodeTypeGuild, WorldNodeTypeFight, WorldNodeTypeExplore
        };

        public static readonly IReadOnlyList<string> WorldNodeInstances = new[]
        {
            WorldNodeHome01, WorldNodeGather01, WorldNodeBuild01,
            WorldNodeGuild01, WorldNodeFight01, WorldNodeExplore01
        };

        public static readonly IReadOnlyDictionary<string, string> WorldNodeInstanceTypes =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [WorldNodeHome01] = WorldNodeTypeHome,
                [WorldNodeGather01] = WorldNodeTypeGather,
                [WorldNodeBuild01] = WorldNodeTypeBuild,
                [WorldNodeGuild01] = WorldNodeTypeGuild,
                [WorldNodeFight01] = WorldNodeTypeFight,
                [WorldNodeExplore01] = WorldNodeTypeExplore
            };

        public static readonly IReadOnlyDictionary<string, string> WorldNodeTypeThemeAKeys =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [WorldNodeTypeHome] = ThemeANodeHomeCottage,
                [WorldNodeTypeGather] = ThemeANodeGatherQuarry,
                [WorldNodeTypeBuild] = ThemeANodeBuildOutpost,
                [WorldNodeTypeGuild] = ThemeANodeGuildFort,
                [WorldNodeTypeFight] = ThemeANodeFightDarkKeep,
                [WorldNodeTypeExplore] = ThemeANodeExploreRuins
            };

        public static readonly IReadOnlyList<string> ForbiddenPrefixes = new[]
        {
            "grove.", "merge.", "maya."
        };

        public static readonly IReadOnlyList<string> ForbiddenIds = new[]
        {
            "runtime_theme_switch", "player_selectable_skin"
        };

        public static bool IsForbidden(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return true;
            }

            for (var i = 0; i < ForbiddenIds.Count; i++)
            {
                if (string.Equals(id, ForbiddenIds[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            for (var i = 0; i < ForbiddenPrefixes.Count; i++)
            {
                if (id.StartsWith(ForbiddenPrefixes[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
