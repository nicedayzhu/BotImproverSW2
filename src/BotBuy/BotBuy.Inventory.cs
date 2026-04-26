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
    // slot → persistent inventory snapshot (survives round boundaries)
    private readonly Dictionary<int, BotInventorySnapshot> _inventorySnapshots = new();
    private readonly Random _buyRandom = new();

    private record BotInventorySnapshot(List<string> Weapons, int Money, int Armor);

    internal void BotBuy_Load()
    {
        _inventorySnapshots.Clear();
    }

    internal void BotBuy_Unload()
    {
        _inventorySnapshots.Clear();
    }

    // ─── Inventory Snapshot Events ────────────────────────────────────────────

    [GameEventHandler(HookMode.Post)]
    public HookResult OnRoundEnd_Inventory(EventRoundEnd @event)
    {
        foreach (var player in Core.PlayerManager.GetBots())
        {
            if (player?.IsValid != true) continue;
            var pawn = player.PlayerPawn;
            if (pawn == null) continue;

            var weapons = pawn.WeaponServices?.MyValidWeapons
                .Select(w => w.DesignerName)
                .Where(n => !string.IsNullOrEmpty(n))
                .ToList() ?? new List<string>();

            int money = player.Controller.InGameMoneyServices?.Account ?? 0;
            int armor = pawn.ArmorValue;

            _inventorySnapshots[player.Slot] = new BotInventorySnapshot(weapons, money, armor);
        }
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerDeath_Inventory(EventPlayerDeath @event)
    {
        var player = @event.UserIdPlayer;
        if (player?.IsFakeClient == true)
            _inventorySnapshots.Remove(player.Slot);
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerDisconnect_Inventory(EventPlayerDisconnect @event)
    {
        var player = @event.UserIdPlayer;
        if (player != null)
            _inventorySnapshots.Remove(player.Slot);
        return HookResult.Continue;
    }

    // ─── Utility Methods ──────────────────────────────────────────────────────

    private bool IsFirstRoundOfHalf()
    {
        var rules = Core.EntitySystem.GetGameRules();
        if (rules == null) return true;

        int played = rules.TotalRoundsPlayed;
        int maxRounds = Core.ConVar.Find<int>("mp_maxrounds")?.Value ?? 24;
        int half = maxRounds / 2;
        int otHalf = Math.Max(1, (Core.ConVar.Find<int>("mp_overtime_maxrounds")?.Value ?? 6) / 2);

        return played == 0
            || played == half
            || played == maxRounds
            || (played > maxRounds && (played - maxRounds) % otHalf == 0);
    }

    // Returns true if this weapon was NOT in the bot's last-round inventory
    // (only weapons the bot bought THIS round can be refunded)
    private bool CanRefund(IPlayer player, string weaponName)
    {
        if (!_inventorySnapshots.TryGetValue(player.Slot, out var snap))
            return true; // no snapshot = first round, everything is refundable
        return !snap.Weapons.Contains(weaponName);
    }

    // Give weapon and deduct money. Returns true on success.
    private bool Buy(IPlayer player, string itemName)
    {
        var ctrl = player.Controller;
        var pawn = player.PlayerPawn;
        if (ctrl == null || pawn == null) return false;

        var money = ctrl.InGameMoneyServices;
        if (money == null) return false;

        if (!IsValidForTeam(itemName, ctrl.TeamNum)) return false;

        int cost = GetItemCost(itemName);
        if (money.Account < cost) return false;

        pawn.ItemServices?.GiveItem(itemName);
        money.Account -= cost;
        money.AccountUpdated();
        return true;
    }

    // Remove weapon and refund money. Armor handled specially.
    // Returns true if refund was performed.
    private bool Refund(IPlayer player, string itemName)
    {
        if (!CanRefund(player, itemName)) return false;

        var ctrl = player.Controller;
        var pawn = player.PlayerPawn;
        if (ctrl == null || pawn == null) return false;

        var money = ctrl.InGameMoneyServices;
        if (money == null) return false;

        if (itemName is "item_assaultsuit" or "item_kevlar")
        {
            pawn.ArmorValue = 0;
            pawn.ArmorValueUpdated();
            var csItems = pawn.ItemServices?.As<CCSPlayer_ItemServices>();
            if (csItems != null && csItems.HasHelmet)
            {
                csItems.HasHelmet = false;
                csItems.HasHelmetUpdated();
            }
        }
        else
        {
            pawn.WeaponServices?.RemoveWeaponByDesignerName(itemName);
        }

        money.Account = Math.Min(16000, money.Account + GetItemCost(itemName));
        money.AccountUpdated();
        return true;
    }

    // Refund old item then buy new item. Pre-checks money balance.
    private bool Swap(IPlayer player, string oldItem, string newItem)
    {
        if (!CanRefund(player, oldItem)) return false;

        var ctrl = player.Controller;
        var pawn = player.PlayerPawn;
        if (ctrl == null || pawn == null) return false;

        var money = ctrl.InGameMoneyServices;
        if (money == null) return false;

        if (!IsValidForTeam(newItem, ctrl.TeamNum)) return false;

        int refundAmt = GetItemCost(oldItem);
        int buyCost = GetItemCost(newItem);

        // Pre-check: can afford after refund?
        if (money.Account + refundAmt < buyCost) return false;

        Refund(player, oldItem);
        Buy(player, newItem);
        return true;
    }

    private static bool HasPrimaryWeapon(IPlayer player)
    {
        return player.PlayerPawn?.WeaponServices?.MyValidWeapons
            .Any(w => IsPrimaryWeapon(w.DesignerName)) == true;
    }

    private static bool IsPrimaryWeapon(string name)
    {
        return name is "weapon_ak47" or "weapon_m4a1" or "weapon_m4a1_silencer"
            or "weapon_aug" or "weapon_sg556" or "weapon_famas" or "weapon_galilar"
            or "weapon_awp" or "weapon_ssg08" or "weapon_scar20" or "weapon_g3sg1"
            or "weapon_mp5sd" or "weapon_mp7" or "weapon_mp9" or "weapon_mac10"
            or "weapon_ump45" or "weapon_p90" or "weapon_bizon"
            or "weapon_xm1014" or "weapon_nova" or "weapon_sawedoff" or "weapon_mag7"
            or "weapon_negev" or "weapon_m249";
    }

    // Check team restriction (CT-only or T-only weapons)
    private static bool IsValidForTeam(string itemName, byte teamNum)
    {
        // CT-only
        if (itemName is "weapon_m4a1" or "weapon_m4a1_silencer" or "weapon_aug"
            or "weapon_mp9" or "weapon_mag7" or "weapon_scar20" or "weapon_fiveseven"
            or "weapon_usp_silencer" or "item_defuser")
            return teamNum == 3;

        // T-only
        if (itemName is "weapon_ak47" or "weapon_galilar" or "weapon_sg556"
            or "weapon_mac10" or "weapon_sawedoff" or "weapon_g3sg1" or "weapon_tec9")
            return teamNum == 2;

        return true; // both teams
    }

    private static int GetItemCost(string itemName) => itemName switch
    {
        "weapon_ak47" => 2700,
        "weapon_m4a1" => 3100,
        "weapon_m4a1_silencer" => 2900,
        "weapon_aug" => 3300,
        "weapon_sg556" => 3500,
        "weapon_famas" => 2050,
        "weapon_galilar" => 2000,
        "weapon_awp" => 4750,
        "weapon_ssg08" => 1700,
        "weapon_scar20" => 5000,
        "weapon_g3sg1" => 5000,
        "weapon_m249" => 5200,
        "weapon_negev" => 2000,
        "weapon_p90" => 2350,
        "weapon_mp5sd" => 1500,
        "weapon_mp7" => 1700,
        "weapon_mp9" => 1250,
        "weapon_mac10" => 1050,
        "weapon_ump45" => 1200,
        "weapon_bizon" => 1400,
        "weapon_xm1014" => 2000,
        "weapon_nova" => 1200,
        "weapon_sawedoff" => 1200,
        "weapon_mag7" => 1800,
        "weapon_deagle" => 700,
        "weapon_revolver" => 600,
        "weapon_fiveseven" => 500,
        "weapon_tec9" => 500,
        "weapon_p250" => 300,
        "weapon_cz75a" => 500,
        "weapon_elite" => 300,
        "weapon_hkp2000" => 0,
        "weapon_usp_silencer" => 0,
        "weapon_glock" => 0,
        "item_assaultsuit" => 650,
        "item_kevlar" => 650,
        "item_defuser" => 400,
        _ => 0,
    };
}
