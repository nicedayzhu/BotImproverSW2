using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.GameEvents;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Players;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    private const float SmokeExpandedValue = 4000f;
    private const float SmokeNormalValue   = 100f;
    private const float SmokeRestoreDelay  = 1.0f;
    private bool _smokeIsExpanded = false;

    private void BotState_Load()
    {
        Core.Event.OnTick += BotState_OnTick;
    }

    private void BotState_Unload()
    {
        Core.Event.OnTick -= BotState_OnTick;
        Core.Engine.ExecuteCommand($"bot_max_visible_smoke_length {SmokeNormalValue}");
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerHurt_BotState(EventPlayerHurt @event)
    {
        var victim = @event.UserIdPlayer;
        if (victim == null || !victim.IsFakeClient) return HookResult.Continue;

        if (!_smokeIsExpanded)
        {
            _smokeIsExpanded = true;
            Core.Engine.ExecuteCommand($"bot_max_visible_smoke_length {SmokeExpandedValue}");
            Core.Scheduler.DelayBySeconds(SmokeRestoreDelay, () =>
            {
                Core.Engine.ExecuteCommand($"bot_max_visible_smoke_length {SmokeNormalValue}");
                _smokeIsExpanded = false;
            });
        }
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerBlind_BotState(EventPlayerBlind @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;
        if (player.Controller.HasBeenControlledByPlayerThisRound) return HookResult.Continue;

        if (_random.NextDouble() <= 0.6)
        {
            @event.BlindDuration = 0f;
            var pawn = player.PlayerPawn;
            if (pawn != null)
            {
                pawn.BlindStartTime.Value = 0f;
                pawn.BlindUntilTime.Value = 0f;
                pawn.FlashDuration = 0f;
                pawn.FlashMaxAlpha = 0f;
            }
        }
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerSpawn_BotState(EventPlayerSpawn @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        Core.Scheduler.NextTick(() =>
        {
            if (player == null || !player.IsValid) return;
            BotState_ApplySpawnState(player);
        });
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnRoundFreezeEnd_BotState(EventRoundFreezeEnd @event)
    {
        _isFreezeTime = false;
        foreach (var player in Core.PlayerManager.GetBots())
            BotState_ApplySpawnState(player);
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnRoundStart_BotState(EventRoundStart @event)
    {
        _isFreezeTime = true;
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnWeaponFire_BotState(EventWeaponFire @event)
    {
        var shooter = @event.UserIdPlayer;
        if (shooter == null || !shooter.IsFakeClient) return HookResult.Continue;

        int idx = shooter.Slot;
        var pawn = shooter.PlayerPawn;
        if (pawn == null) return HookResult.Continue;

        var bot = pawn.Bot;
        if (bot == null) return HookResult.Continue;

        _hasFiredThisAttack.Add(idx);

        if (_isFreezeTime || pawn.IsDefusing || !bot.IsAttacking) return HookResult.Continue;

        string? wpn = pawn.WeaponServices?.ActiveWeapon.Value?.DesignerName;
        double crouchChance = 0.0;
        if (wpn != null)
        {
            if (wpn is "weapon_glock" or "weapon_hkp2000" or "weapon_p250" or "weapon_fiveseven")
                crouchChance = 0.20;
            else if (wpn is "weapon_usp_silencer" or "weapon_deagle")
                crouchChance = 0.30;
            else if (wpn is "weapon_elite" or "weapon_tec9" or "weapon_cz75a" or "weapon_revolver"
                         or "weapon_scar20" or "weapon_g3sg1")
                crouchChance = 0.10;
            else if (wpn is "weapon_mac10" or "weapon_mp9" or "weapon_bizon")
                crouchChance = 0.03;
            else if (wpn is "weapon_mp5sd" or "weapon_ump45" or "weapon_p90"
                         or "weapon_nova" or "weapon_xm1014" or "weapon_sawedoff" or "weapon_mag7"
                         or "weapon_ssg08" or "weapon_awp")
                crouchChance = 0.05;
            else if (wpn is "weapon_galilar" or "weapon_ak47" or "weapon_sg556"
                         or "weapon_famas" or "weapon_m4a1" or "weapon_m4a1_silencer" or "weapon_aug"
                         or "weapon_m249")
                crouchChance = 0.50;
            else if (wpn == "weapon_negev")
                crouchChance = 0.90;
        }

        bot.IsCrouching = _random.NextDouble() < crouchChance;

        var sneakTimer = bot.SneakTimer;
        sneakTimer.Duration = 0f;
        sneakTimer.Timestamp.Value = 0f;
        sneakTimer.Timescale = 1f;

        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnBombPlanted_BotState(EventBombPlanted @event)
    {
        float now = Core.Engine.GlobalVars.CurrentTime;
        foreach (var player in Core.PlayerManager.GetBots())
        {
            if (!player.Controller.PawnIsAlive) continue;
            if (player.Controller.HasBeenControlledByPlayerThisRound) continue;

            var pawn = player.PlayerPawn;
            if (pawn == null) continue;

            var bot = pawn.Bot;
            if (bot == null) continue;

            var hurryTimer = bot.HurryTimer;
            hurryTimer.Duration = 40f;
            hurryTimer.Timestamp.Value = now + 40f;
            hurryTimer.Timescale = 1f;

            bot.IsRunning = true;
        }
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnBombBeginDefuse_BotState(EventBombBegindefuse @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        var pawn = player.PlayerPawn;
        if (pawn == null) return HookResult.Continue;

        var bot = pawn.Bot;
        if (bot == null) return HookResult.Continue;

        BotState_ResetLookAround(bot);

        if (player.Controller.HasBeenControlledByPlayerThisRound) return HookResult.Continue;

        bool hasLivingEnemies = Core.PlayerManager.GetAllPlayers()
            .Any(p => p.IsValid
                   && p.Controller.PawnIsAlive
                   && p.Controller.TeamNum != 0
                   && p.Controller.TeamNum != player.Controller.TeamNum);

        if (hasLivingEnemies && _random.NextDouble() < 0.66)
        {
            float yaw  = pawn.EyeAngles.Y * MathF.PI / 180f;
            float side = _random.NextDouble() < 0.5 ? 1f : -1f;

            pawn.AbsVelocity.X += -MathF.Sin(yaw) * side * 150f;
            pawn.AbsVelocity.Y +=  MathF.Cos(yaw) * side * 150f;
            pawn.AbsVelocity.Z += 255f;

            BotState_ResetLookAround(bot);
        }
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnDoorOpen_BotState(EventDoorOpen @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        _doorEventCooldown[player.Slot] = Core.Engine.GlobalVars.CurrentTime + 1.0f;
        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnDoorClose_BotState(EventDoorClose @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        _doorEventCooldown[player.Slot] = Core.Engine.GlobalVars.CurrentTime + 1.0f;
        return HookResult.Continue;
    }

    private static void BotState_ApplySpawnState(IPlayer player)
    {
        var pawn = player.PlayerPawn;
        if (pawn == null) return;

        var bot = pawn.Bot;
        if (bot == null) return;

        bot.SafeTime = 0f;
        bot.HasVisitedEnemySpawn = true;
    }
}

