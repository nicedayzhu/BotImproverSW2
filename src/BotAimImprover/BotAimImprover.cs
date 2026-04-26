using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    private void BotAimImprover_Load()
    {
        Core.Event.OnEntityTakeDamage += OnEntityTakeDamage_AimImprover;
        Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation("[BotAimImprover] Loaded.");
    }

    private void BotAimImprover_Unload()
    {
        Core.Event.OnEntityTakeDamage -= OnEntityTakeDamage_AimImprover;
    }

    private void OnEntityTakeDamage_AimImprover(IOnEntityTakeDamageEvent @event)
    {
        ref var info = ref @event.Info;

        // Only process bullet damage that is NOT a headshot
        if ((info.DamageType & DamageTypes_t.DMG_BULLET) == 0) return;
        if (info.ActualHitGroup == HitGroup_t.HITGROUP_HEAD) return;

        // Check attacker is a bot via player slot
        if (info.AttackerInfo.IsPawn == 0) return;
        int slot = info.AttackerInfo.AttackerPlayerSlot;
        var attacker = Core.PlayerManager.GetAllPlayers().FirstOrDefault(p => p.Slot == slot);
        if (attacker == null || !attacker.IsFakeClient) return;

        // Replace DMG_BULLET with DMG_GENERIC to bypass CS2's bullet damage attenuation
        info.DamageType &= ~DamageTypes_t.DMG_BULLET;
        info.DamageType |= DamageTypes_t.DMG_GENERIC;
    }
}
