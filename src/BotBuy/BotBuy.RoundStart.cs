using System;
using System.Collections.Generic;
using System.Linq;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.GameEvents;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    [GameEventHandler(HookMode.Post)]
    public HookResult OnRoundStart_Buy(EventRoundStart @event)
    {
        // Skip if bot_loadout is configured (scouts/special mode)
        var botLoadout = Core.ConVar.Find<string>("bot_loadout")?.Value;
        if (!string.IsNullOrEmpty(botLoadout)) return HookResult.Continue;

        // Immediate: cosmetic weapon substitutions (no money change)
        foreach (var player in Core.PlayerManager.GetBots())
        {
            if (player?.IsValid != true) continue;
            var pawn = player.PlayerPawn;
            if (pawn == null) continue;
            var weaponSvc = pawn.WeaponServices;
            var itemSvc = pawn.ItemServices;
            if (weaponSvc == null || itemSvc == null) continue;

            byte team = player.Controller.TeamNum;

            // CT: 80% chance replace HKP2000 with USP-S (if holding HKP2000)
            if (team == 3 && _buyRandom.Next(100) < 80)
            {
                var active = weaponSvc.ActiveWeapon.Value;
                if (active?.DesignerName == "weapon_hkp2000")
                {
                    weaponSvc.RemoveWeaponByDesignerName("weapon_hkp2000");
                    itemSvc.GiveItem("weapon_usp_silencer");
                }
            }

            // Replace AUG: 47% M4A1, 47% M4A1-S, 6% keep
            if (weaponSvc.MyValidWeapons.Any(w => w.DesignerName == "weapon_aug"))
            {
                int roll = _buyRandom.Next(100);
                string? replacement = roll < 47 ? "weapon_m4a1"
                    : roll < 94 ? "weapon_m4a1_silencer"
                    : null;
                if (replacement != null)
                {
                    weaponSvc.RemoveWeaponByDesignerName("weapon_aug");
                    itemSvc.GiveItem(replacement);
                }
            }
        }

        // 0.4s delay: economy purchases and weapon variety
        Core.Scheduler.DelayBySeconds(0.4f, () =>
        {
            var botLoadout = Core.ConVar.Find<string>("bot_loadout")?.Value;
            if (!string.IsNullOrEmpty(botLoadout)) return;

            foreach (var player in Core.PlayerManager.GetBots())
            {
                if (player?.IsValid != true) continue;
                var pawn = player.PlayerPawn;
                if (pawn == null) continue;
                var weaponSvc = pawn.WeaponServices;
                if (weaponSvc == null) continue;

                byte team = player.Controller.TeamNum;
                int money = player.Controller.InGameMoneyServices?.Account ?? 0;

                // ── Save round / economy round ($1000–$2800 range, all bots saving) ──
                bool isSavingRound = IsSavingRound();
                if (isSavingRound && money >= 1000 && money <= 2800)
                {
                    if (team == 3) // CT saving
                    {
                        int roll = _buyRandom.Next(100);
                        if (roll < 10) Buy(player, "weapon_fiveseven");
                        else if (roll < 20) Buy(player, "weapon_mp9");
                    }
                    else if (team == 2) // T saving
                    {
                        int roll = _buyRandom.Next(100);
                        if (roll < 10) Swap(player, "weapon_glock", "weapon_tec9");
                        else if (roll < 20) Buy(player, "weapon_mac10");
                    }
                    // Skip expensive weapon purchases this round
                    continue;
                }

                // ── Pistol round ($800 competitive) ──
                if (money == 800)
                {
                    ExecutePistolRoundBuy(player, team, money, competitive: true);
                    continue;
                }

                // ── Pistol round ($1000 casual) ──
                if (money == 1000 && !HasPrimaryWeapon(player))
                {
                    ExecutePistolRoundBuy(player, team, money, competitive: false);
                    continue;
                }

                // ── Full buy round: P90 variety ──
                if (weaponSvc.MyValidWeapons.Any(w => w.DesignerName == "weapon_p90"))
                {
                    int roll = _buyRandom.Next(100);
                    if (roll < 30) Swap(player, "weapon_p90", "weapon_bizon");
                    else if (roll < 40) Swap(player, "weapon_p90", "weapon_mp7");
                    else if (roll < 50) Swap(player, "weapon_p90", "weapon_mp5sd");
                    else if (roll < 60) Swap(player, "weapon_p90", "weapon_ump45");
                    // else 50% keep P90
                }

                // ── XM1014 variety ──
                if (weaponSvc.MyValidWeapons.Any(w => w.DesignerName == "weapon_xm1014"))
                {
                    int roll = _buyRandom.Next(100);
                    if (roll < 50) Swap(player, "weapon_xm1014", "weapon_negev");
                    else if (team == 3 && roll < 60) Swap(player, "weapon_xm1014", "weapon_mag7");
                    else if (team == 2 && roll < 65) Swap(player, "weapon_xm1014", "weapon_sawedoff");
                }
            }
        });

        // 0.5s delay: big advantage and SSG08 variety
        Core.Scheduler.DelayBySeconds(0.5f, () =>
        {
            var botLoadout = Core.ConVar.Find<string>("bot_loadout")?.Value;
            if (!string.IsNullOrEmpty(botLoadout)) return;
            bool firstHalf = IsFirstRoundOfHalf();

            foreach (var player in Core.PlayerManager.GetBots())
            {
                if (player?.IsValid != true) continue;
                var pawn = player.PlayerPawn;
                if (pawn == null) continue;
                var weaponSvc = pawn.WeaponServices;
                if (weaponSvc == null) continue;

                byte team = player.Controller.TeamNum;
                int money = player.Controller.InGameMoneyServices?.Account ?? 0;

                // ── Big advantage: upgrade to auto-sniper / M249 ──
                if (!firstHalf && money >= 5200 && HasPrimaryWeapon(player))
                {
                    int roll = _buyRandom.Next(100);
                    if (roll < 10)
                    {
                        // 10% chance: auto-sniper
                        string autoSniper = team == 3 ? "weapon_scar20" : "weapon_g3sg1";
                        // swap out current primary
                        var primary = weaponSvc.MyValidWeapons.FirstOrDefault(w => IsPrimaryWeapon(w.DesignerName));
                        if (primary != null)
                            Swap(player, primary.DesignerName, autoSniper);
                    }
                    else if (roll < 14)
                    {
                        // 4% chance: M249
                        var primary = weaponSvc.MyValidWeapons.FirstOrDefault(w => IsPrimaryWeapon(w.DesignerName));
                        if (primary != null)
                            Swap(player, primary.DesignerName, "weapon_m249");
                    }
                }

                // ── SSG08 variety (skip in scouts mode) ──
                bool isScoutsMode = Core.ConVar.Find<string>("bot_loadout")?.Value?.Contains("ssg08") == true;
                if (!isScoutsMode && weaponSvc.MyValidWeapons.Any(w => w.DesignerName == "weapon_ssg08"))
                {
                    int roll = _buyRandom.Next(100);
                    if (roll < 15)
                    {
                        // Replace SSG08 with Deagle (refund current pistol first)
                        var pistol = weaponSvc.MyValidWeapons
                            .FirstOrDefault(w => IsDefaultPistol(w.DesignerName, team));
                        if (pistol != null) Refund(player, pistol.DesignerName);
                        Swap(player, "weapon_ssg08", "weapon_deagle");
                    }
                    else if (roll < 30)
                    {
                        // Replace SSG08 with SMG
                        string smg = team == 3 ? "weapon_mp9" : "weapon_mac10";
                        Swap(player, "weapon_ssg08", smg);
                    }
                }
            }
        });

        // 1s delay: armor value preservation (protect partially damaged armor)
        Core.Scheduler.DelayBySeconds(1.0f, () =>
        {
            if (IsFirstRoundOfHalf()) return;

            foreach (var player in Core.PlayerManager.GetBots())
            {
                if (player?.IsValid != true) continue;
                var pawn = player.PlayerPawn;
                if (pawn == null) continue;

                if (!_inventorySnapshots.TryGetValue(player.Slot, out var snap)) continue;

                int prevArmor = snap.Armor;
                if (prevArmor < 40 || prevArmor >= 100) continue;

                // Bot bought new armor this round; refund it and restore old armor value
                if (pawn.ArmorValue > prevArmor)
                {
                    Refund(player, "item_assaultsuit");
                    pawn.ArmorValue = prevArmor;
                    pawn.ArmorValueUpdated();
                }
            }
        });

        // 2s delay: CT bots buy defuser
        Core.Scheduler.DelayBySeconds(2.0f, () =>
        {
            foreach (var player in Core.PlayerManager.GetBots())
            {
                if (player?.IsValid != true) continue;
                if (player.Controller.TeamNum != 3) continue; // CT only

                var pawn = player.PlayerPawn;
                if (pawn == null) continue;

                var itemSvc = pawn.ItemServices?.As<CCSPlayer_ItemServices>();
                if (itemSvc == null || itemSvc.HasDefuser) continue;

                int money = player.Controller.InGameMoneyServices?.Account ?? 0;
                if (money < 400) continue;

                // Poor bots (< $2800) skip defuser to save for next round
                if (money < 2800) continue;

                Buy(player, "item_defuser");
            }
        });

        // 3s delay: rich bots drop weapons to poor bots
        Core.Scheduler.DelayBySeconds(3.0f, () =>
        {
            if (IsFirstRoundOfHalf()) return;

            var allBots = Core.PlayerManager.GetBots()
                .Where(p => p?.IsValid == true)
                .ToList();

            // Process CT side, then T side
            DropWeaponsToTeam(allBots, 3); // CT
            DropWeaponsToTeam(allBots, 2); // T
        });

        return HookResult.Continue;
    }

    // ─── Helper Methods ───────────────────────────────────────────────────────

    // Returns true if all bots in both teams appear to be in an economy/save round
    private bool IsSavingRound()
    {
        var bots = Core.PlayerManager.GetBots().Where(p => p?.IsValid == true).ToList();
        if (bots.Count == 0) return false;

        // Saving round: all bots have $1000-$2800 (no one went full buy)
        return bots.All(p =>
        {
            int money = p.Controller.InGameMoneyServices?.Account ?? 0;
            return money >= 1000 && money <= 2800;
        });
    }

    private void ExecutePistolRoundBuy(IPlayer player, byte team, int money, bool competitive)
    {
        if (team == 3) // CT
        {
            if (competitive)
            {
                // $800 competitive CT pistol round
                int roll = _buyRandom.Next(100);
                if (roll < 50) Buy(player, "item_assaultsuit");
                else if (roll < 65) Swap(player, "weapon_hkp2000", "weapon_elite");
                else if (roll < 75) Swap(player, "weapon_usp_silencer", "weapon_p250");
                else if (roll < 83) Swap(player, "weapon_usp_silencer", "weapon_deagle");
                else if (roll < 91) Swap(player, "weapon_usp_silencer", "weapon_cz75a");
                else if (roll < 98) Swap(player, "weapon_usp_silencer", "weapon_fiveseven");
                else Swap(player, "weapon_usp_silencer", "weapon_revolver");
            }
            else
            {
                // $1000 casual CT
                int roll = _buyRandom.Next(100);
                if (roll < 40) Buy(player, "item_assaultsuit");
                else if (roll < 55) Swap(player, "weapon_usp_silencer", "weapon_deagle");
                else if (roll < 70) Swap(player, "weapon_usp_silencer", "weapon_fiveseven");
                else if (roll < 80) Swap(player, "weapon_usp_silencer", "weapon_p250");
                else if (roll < 88) Swap(player, "weapon_usp_silencer", "weapon_cz75a");
                else if (roll < 95) Swap(player, "weapon_hkp2000", "weapon_elite");
                else Swap(player, "weapon_usp_silencer", "weapon_revolver");
            }
        }
        else // T
        {
            if (competitive)
            {
                // $800 competitive T pistol round
                int roll = _buyRandom.Next(100);
                if (roll < 45) Buy(player, "item_assaultsuit");
                else if (roll < 60) Swap(player, "weapon_glock", "weapon_tec9");
                else if (roll < 72) Swap(player, "weapon_glock", "weapon_p250");
                else if (roll < 82) Swap(player, "weapon_glock", "weapon_deagle");
                else if (roll < 90) Swap(player, "weapon_glock", "weapon_cz75a");
                else if (roll < 98) Buy(player, "weapon_mac10");
                else Swap(player, "weapon_glock", "weapon_revolver");
            }
            else
            {
                // $1000 casual T
                int roll = _buyRandom.Next(100);
                if (roll < 35) Buy(player, "item_assaultsuit");
                else if (roll < 50) Swap(player, "weapon_glock", "weapon_deagle");
                else if (roll < 65) Swap(player, "weapon_glock", "weapon_tec9");
                else if (roll < 75) Swap(player, "weapon_glock", "weapon_p250");
                else if (roll < 83) Swap(player, "weapon_glock", "weapon_cz75a");
                else if (roll < 90) Buy(player, "weapon_mac10");
                else if (roll < 97) Swap(player, "weapon_glock", "weapon_revolver");
                else Buy(player, "item_assaultsuit");
            }
        }
    }

    private void DropWeaponsToTeam(List<IPlayer> allBots, byte team)
    {
        var teamBots = allBots.Where(p => p.Controller.TeamNum == team).ToList();
        if (teamBots.Count < 2) return;

        var richBots = teamBots
            .Where(p => (p.Controller.InGameMoneyServices?.Account ?? 0) > 2900 && HasPrimaryWeapon(p))
            .ToList();
        var poorBots = teamBots
            .Where(p => (p.Controller.InGameMoneyServices?.Account ?? 0) < 2800 && !HasPrimaryWeapon(p))
            .ToList();

        if (richBots.Count == 0 || poorBots.Count == 0) return;

        // Shuffle both lists
        Shuffle(richBots);
        Shuffle(poorBots);

        int pairCount = Math.Min(richBots.Count, poorBots.Count);
        for (int i = 0; i < pairCount; i++)
        {
            var rich = richBots[i];
            var poor = poorBots[i];

            string weaponToDrop = team == 3
                ? (_buyRandom.Next(2) == 0 ? "weapon_m4a1" : "weapon_m4a1_silencer")
                : "weapon_ak47";

            int weaponCost = GetItemCost(weaponToDrop);
            var richMoney = rich.Controller.InGameMoneyServices;
            if (richMoney == null || richMoney.Account < weaponCost) continue;

            // Give weapon to poor bot
            poor.PlayerPawn?.ItemServices?.GiveItem(weaponToDrop);

            // Deduct cost from rich bot
            richMoney.Account -= weaponCost;
            richMoney.AccountUpdated();

            // Notify via chat
            Core.PlayerManager.SendChat(
                $"[BotBuy] {rich.Name} dropped {weaponToDrop} to {poor.Name}");
        }
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _buyRandom.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static bool IsDefaultPistol(string name, byte team)
    {
        return team == 3
            ? name is "weapon_hkp2000" or "weapon_usp_silencer"
            : name is "weapon_glock";
    }
}
