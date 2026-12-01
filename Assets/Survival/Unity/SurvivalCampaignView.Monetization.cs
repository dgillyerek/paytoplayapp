#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Survival.Domain.Campaign;
using Survival.Domain.Ids;
using Survival.Domain.Ota;
using Survival.Domain.Session;
using Survival.Domain.Store;
using Survival.Domain.Theme;
using Survival.Unity.Ota;
using UnityEngine;
using UnityEngine.UI;

namespace Survival.Unity
{
    /// <summary>Featured hero bundles, skin shop, and live-event pack sheets (monetization 1A/2A).</summary>
    public sealed partial class SurvivalCampaignView
    {
        public const string FeaturedHeroSheetName = "FeaturedHeroSheet";
        public const string SkinsSheetName = "SkinsSheet";
        public const string EventPacksSheetName = "EventPacksSheet";

        private static FeaturedHeroShop? LoadFeaturedHeroes(SurvivalSession session, CampaignSession campaign)
        {
            var path = Path.Combine(SurvivalBootstrap.ResolveCatalogDir(), FeaturedHeroCatalog.FileName);
            if (session.Hook == null || !PlayerAssets.FileExists(path))
            {
                return null;
            }

            try
            {
                var shop = new FeaturedHeroShop(FeaturedHeroCatalog.Parse(PlayerAssets.ReadAllText(path)), session.Hook.Store, campaign);
                return shop.Store.Find(shop.Catalog.StoreId) != null && ReferenceEquals(shop.Store.Wallet, campaign.Wallet) ? shop : null;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return null;
            }
        }

        private static SkinShop? LoadSkinShop(SurvivalSession session, CampaignSession campaign)
        {
            var path = Path.Combine(SurvivalBootstrap.ResolveCatalogDir(), SkinCatalog.FileName);
            if (session.Hook == null || !PlayerAssets.FileExists(path))
            {
                return null;
            }

            try
            {
                var shop = new SkinShop(SkinCatalog.Parse(PlayerAssets.ReadAllText(path)), session.Hook.Store, campaign);
                return shop.Store.Find(shop.Catalog.StoreId) != null ? shop : null;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return null;
            }
        }

        private static EventPackShop? LoadEventPacks(SurvivalSession session, CampaignSession campaign)
        {
            var path = Path.Combine(SurvivalBootstrap.ResolveCatalogDir(), LiveEventCatalog.FileName);
            if (session.Hook == null || !PlayerAssets.FileExists(path))
            {
                return null;
            }

            try
            {
                var shop = new EventPackShop(LiveEventCatalog.Parse(PlayerAssets.ReadAllText(path)), session.Hook.Store, campaign);
                return shop.Catalog.Events.Count > 0 ? shop : null;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return null;
            }
        }

        /// <summary>Weekly featured hero ($9.99 unlock + shards). Hidden when every listed hero is owned.</summary>
        public void OpenFeaturedHero()
        {
            if (Campaign == null || FeaturedHeroes == null || _overlay == null)
            {
                return;
            }

            var shop = FeaturedHeroes;
            var featured = shop.Current(Campaign.Clock.Now);
            var panel = OpenSheet(FeaturedHeroSheetName, S("store.featured_heroes.title", "Featured Hero"), 0.55f);
            Ornaments.Grain(panel, new Color(1f, 1f, 1f, 0.9f));
            Ornaments.Frame(panel, Ornaments.Gold, 4f);
            ShowSandboxBanner(panel, 0f, 0.82f, 1f, 0.845f, 16);

            if (featured == null)
            {
                var done = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Done", S("store.featured_heroes.all_owned", "You own every featured hero."), 22, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.4f);
                HookSkin.Box(done.rectTransform, 0.08f, 0.35f, 0.92f, 0.7f);
            }
            else
            {
                var name = S(featured.OfferId + ".title", HeroName(featured.HeroId));
                var title = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Name", name, 28, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.8f);
                title.fontStyle = FontStyle.Bold;
                HookSkin.Box(title.rectTransform, 0.08f, 0.62f, 0.92f, 0.78f);
                var blurb = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Blurb",
                    Fmt("store.featured_heroes.blurb", "Unlock {0} and gain {1} shards.", HeroName(featured.HeroId), featured.Shards),
                    18, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.2f);
                HookSkin.Box(blurb.rectTransform, 0.08f, 0.42f, 0.92f, 0.60f);
                var price = SheetButton(panel, "Buy", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.25f, 0.18f, 0.75f, 0.32f, 26, out var buyBtn);
                price.text = shop.PriceLabel(featured);
                price.color = Color.white;
                var offerId = featured.OfferId;
                var buyRt = buyBtn.GetComponent<RectTransform>();
                Wire(buyBtn, () => shop.Buy(offerId, outcome =>
                {
                    if (outcome.Ok)
                    {
                        _hook?.Celebrate(name, new Dictionary<string, int> { ["shard:" + featured.HeroId] = featured.Shards });
                        SaveNow();
                        OpenFeaturedHero();
                        _refresh?.Invoke();
                    }
                    else
                    {
                        _hook?.Say(buyRt, S("store.power_packs.failed", "Purchase failed"), Warn);
                    }
                }));
            }

            var close = SheetButton(panel, "Close", HookArtKeys.ButtonRed, SurvivalVisuals.PanelSoft, 0.30f, 0.04f, 0.70f, 0.12f, 24, out var closeBtn);
            close.text = S("hook.close", "Close");
            Wire(closeBtn, CloseSheet);
        }

        /// <summary>Cosmetic skins: buy RowanCoat, equip / unequip owned skins.</summary>
        public void OpenSkins()
        {
            if (Campaign == null || Skins == null || _overlay == null)
            {
                return;
            }

            var shop = Skins;
            var panel = OpenSheet(SkinsSheetName, S("store.skins.title", "Skins"), 0.62f);
            Ornaments.Grain(panel, new Color(1f, 1f, 1f, 0.9f));
            Ornaments.Frame(panel, Ornaments.Gold, 4f);
            ShowSandboxBanner(panel, 0f, 0.82f, 1f, 0.845f, 16);

            var y = 0.72f;
            foreach (var skin in shop.Catalog.Skins)
            {
                var owned = Campaign.Skins.Owns(skin.Id);
                var equipped = Campaign.Skins.IsEquipped(skin.Id);
                var row = HookSkin.Panel(panel, "Skin_" + skin.Id, HookArtKeys.Plate, SurvivalVisuals.RowFill, 0.45f);
                HookSkin.Box(row.rectTransform, 0.05f, y - 0.16f, 0.95f, y);
                var label = HookSkin.Outlined(SurvivalVisuals.Text(row.transform, "Name", S(skin.OfferId + ".title", "Rowan's Coat"), 22, TextAnchor.MiddleLeft, SurvivalVisuals.Cream), 1.4f);
                label.fontStyle = FontStyle.Bold;
                HookSkin.Box(label.rectTransform, 0.04f, 0.45f, 0.55f, 0.92f);
                var state = equipped ? S("store.skins.equipped", "Equipped") : owned ? S("store.skins.owned", "Owned") : shop.PriceLabel(skin);
                if (!owned)
                {
                    var price = SheetButton((RectTransform)row.transform, "Buy", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.58f, 0.18f, 0.96f, 0.82f, 22, out var buyBtn);
                    price.text = state;
                    price.color = Color.white;
                    var offerId = skin.OfferId;
                    var buyRt = buyBtn.GetComponent<RectTransform>();
                    Wire(buyBtn, () => shop.Buy(offerId, outcome =>
                    {
                        if (outcome.Ok)
                        {
                            RowanCoatAppearance.Sync(Campaign.Skins);
                            _hook?.Celebrate(S(skin.OfferId + ".title", skin.Id), new Dictionary<string, int>());
                            SaveNow();
                            OpenSkins();
                        }
                        else
                        {
                            _hook?.Say(buyRt, S("store.power_packs.failed", "Purchase failed"), Warn);
                        }
                    }));
                }
                else
                {
                    var action = SheetButton((RectTransform)row.transform, "Equip", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.58f, 0.18f, 0.96f, 0.82f, 20, out var eqBtn);
                    action.text = equipped ? S("store.skins.unequip", "Unequip") : S("store.skins.equip", "Equip");
                    action.color = Color.white;
                    var skinId = skin.Id;
                    var wasEquipped = equipped;
                    Wire(eqBtn, () =>
                    {
                        if (wasEquipped)
                        {
                            Campaign.Skins.Unequip();
                        }
                        else
                        {
                            Campaign.Skins.Equip(skinId);
                        }

                        RowanCoatAppearance.Sync(Campaign.Skins);
                        Campaign.Touch();
                        SaveNow();
                        OpenSkins();
                    });
                }

                y -= 0.20f;
            }

            var close = SheetButton(panel, "Close", HookArtKeys.ButtonRed, SurvivalVisuals.PanelSoft, 0.30f, 0.04f, 0.70f, 0.12f, 24, out var closeBtn);
            close.text = S("hook.close", "Close");
            Wire(closeBtn, CloseSheet);
        }

        /// <summary>Active live-event packs ($4.99) and a thin score readout.</summary>
        public void OpenEventPacks()
        {
            if (Campaign == null || EventPacks == null || _overlay == null)
            {
                return;
            }

            var shop = EventPacks;
            var now = DateTime.UtcNow;
            RemoteEventSchedule? Remote(string id) => OtaRuntime.EventSchedule(id);
            var active = shop.Available(now, Remote);
            var panel = OpenSheet(EventPacksSheetName, S("store.event_packs.title", "Events"), 0.70f);
            Ornaments.Grain(panel, new Color(1f, 1f, 1f, 0.9f));
            Ornaments.Frame(panel, Ornaments.Gold, 4f);
            ShowSandboxBanner(panel, 0f, 0.82f, 1f, 0.845f, 16);

            var score = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Score",
                Fmt("store.event_packs.score", "Event score: {0}", Campaign.Wallet.Get(SurvIds.ResEventScore)),
                18, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.2f);
            HookSkin.Box(score.rectTransform, 0.08f, 0.74f, 0.92f, 0.82f);

            if (active.Count == 0)
            {
                var empty = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Empty", S("store.event_packs.none", "No events are live right now."), 20, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.3f);
                HookSkin.Box(empty.rectTransform, 0.08f, 0.35f, 0.92f, 0.65f);
            }
            else
            {
                var top = 0.70f;
                var h = Mathf.Min(0.14f, (top - 0.14f) / Mathf.Max(1, active.Count));
                for (var i = 0; i < active.Count; i++)
                {
                    var ev = active[i];
                    var y1 = top - (i * h);
                    var row = HookSkin.Panel(panel, "Ev_" + ev.TypeId, HookArtKeys.Plate, SurvivalVisuals.RowFill, 0.45f);
                    HookSkin.Box(row.rectTransform, 0.04f, y1 - h + 0.01f, 0.96f, y1);
                    var title = HookSkin.Outlined(SurvivalVisuals.Text(row.transform, "Name", S(ev.OfferId + ".title", ev.TypeId), 20, TextAnchor.MiddleLeft, SurvivalVisuals.Cream), 1.3f);
                    title.fontStyle = FontStyle.Bold;
                    HookSkin.Box(title.rectTransform, 0.04f, 0.45f, 0.55f, 0.92f);
                    var price = SheetButton((RectTransform)row.transform, "Buy", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.58f, 0.18f, 0.96f, 0.82f, 20, out var buyBtn);
                    price.text = shop.PriceLabel(ev);
                    price.color = Color.white;
                    var offerId = ev.OfferId;
                    var buyRt = buyBtn.GetComponent<RectTransform>();
                    var grants = new Dictionary<string, int>(shop.Store.FindOffer(offerId)?.Grants ?? PurchaseOutcome.NoGrants);
                    Wire(buyBtn, () => shop.Buy(offerId, DateTime.UtcNow, outcome =>
                    {
                        if (outcome.Ok)
                        {
                            _hook?.Celebrate(S(offerId + ".title", offerId), grants);
                            SaveNow();
                            OpenEventPacks();
                            _refresh?.Invoke();
                        }
                        else
                        {
                            _hook?.Say(buyRt, S("store.power_packs.failed", "Purchase failed"), Warn);
                        }
                    }, Remote));
                }
            }

            var close = SheetButton(panel, "Close", HookArtKeys.ButtonRed, SurvivalVisuals.PanelSoft, 0.30f, 0.03f, 0.70f, 0.10f, 24, out var closeBtn);
            close.text = S("hook.close", "Close");
            Wire(closeBtn, CloseSheet);
        }
    }
}
