using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.Players;
using System;
using System.Collections.Generic;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    // Per-bot state tracking (key = player.Slot)
    private readonly Dictionary<int, bool>   _prevInAir        = new();
    private readonly Dictionary<int, float>  _lastForwardDir   = new();
    private readonly Dictionary<int, float>  _ladderExitTime   = new();
    private readonly Dictionary<int, float>  _lastLateralDir   = new();
    private readonly Dictionary<int, float>  _doorEventCooldown = new();

    private readonly Dictionary<int, float>  _stuckStartTime   = new();
    private readonly Dictionary<int, Vector> _stuckStartPos    = new();
    private readonly Dictionary<int, bool>   _stuckJumpDone    = new();
    private readonly Dictionary<int, int>    _stuckJumpCount   = new();
    private readonly Dictionary<int, float>  _stuckMaxSpeed    = new();
    private readonly Dictionary<int, float>  _idleStartTime    = new();
    private readonly Dictionary<int, float>  _lastRepathTime   = new();

    private readonly HashSet<int>            _hasFiredThisAttack = new();
    private readonly Dictionary<int, bool>   _prevIsAttacking    = new();
    private bool _isFreezeTime = false;

    private void BotState_OnTick()
    {
        float now = Core.Engine.GlobalVars.CurrentTime;

        foreach (var player in Core.PlayerManager.GetBots())
        {
            var pawn = player.PlayerPawn;
            if (pawn == null || !player.Controller.PawnIsAlive)
                continue;

            var bot = pawn.Bot;
            if (bot == null)
                continue;

            // Skip taken-over bots
            if (player.Controller.HasBeenControlledByPlayerThisRound)
                continue;

            int idx = player.Slot;

            // Door Stuck Fix cooldown check
            bool inDoorCooldown = _doorEventCooldown.TryGetValue(idx, out float doorCooldownEnd)
                               && now < doorCooldownEnd;

            // ---- Persistent state forcing ----
            bot.IsSleeping   = false;
            bot.AllowActive  = true;
            bot.IsRapidFiring = true;
            bot.PeripheralTimestamp = 0f;
            bot.FireWeaponTimestamp.Value = 0f;

            // Alert timer: keep bot alert for 600s
            var alertTimer = bot.AlertTimer;
            alertTimer.Duration = 600f;
            alertTimer.Timestamp.Value = now + 600f;
            alertTimer.Timescale = 1f;

            // Never ignore enemies
            var ignoreEnemiesTimer = bot.IgnoreEnemiesTimer;
            ignoreEnemiesTimer.Duration = 0f;
            ignoreEnemiesTimer.Timestamp.Value = 0f;
            ignoreEnemiesTimer.Timescale = 1f;

            // Never panic
            var panicTimer = bot.PanicTimer;
            panicTimer.Duration = 0f;
            panicTimer.Timestamp.Value = 0f;
            panicTimer.Timescale = 1f;

            // Always dodge
            bot.IsEnemySniperVisible = true;
            var sawEnemySniperTimer = bot.SawEnemySniperTimer;
            sawEnemySniperTimer.Duration = 600f;
            sawEnemySniperTimer.Timestamp.Value = now + 600f;
            sawEnemySniperTimer.Timescale = 1f;

            // Teammate stuck fix
            bot.IsWaitingBehindFriend = false;
            var politeTimer = bot.PoliteTimer;
            politeTimer.Duration = 0f;
            politeTimer.Timestamp.Value = 0f;
            politeTimer.Timescale = 1f;

            // ---- Sniper Peek (AWP/SSG08 lateral exit) ----
            bool curIsAttacking = bot.IsAttacking;
            if (curIsAttacking && !_isFreezeTime && _hasFiredThisAttack.Remove(idx))
            {
                string? wpn = pawn.WeaponServices?.ActiveWeapon.Value?.DesignerName;
                if (wpn == "weapon_awp" || wpn == "weapon_ssg08")
                {
                    _lastLateralDir.TryGetValue(idx, out float lastDir);
                    if (lastDir != 0f)
                    {
                        float yawS = pawn.EyeAngles.Y * MathF.PI / 180f;
                        float rx   = -MathF.Sin(yawS);
                        float ry   =  MathF.Cos(yawS);
                        pawn.AbsVelocity.X += rx * (-lastDir) * 250f;
                        pawn.AbsVelocity.Y += ry * (-lastDir) * 250f;

                        BotState_ResetLookAround(bot);
                    }
                }
            }

            // Avoid confusion: disable pathfinder eye control while attacking
            if (curIsAttacking)
            {
                bot.EyeAnglesUnderPathFinderControl = false;
                bot.InhibitLookAroundTimestamp = 0f;
            }

            // Force attack if aiming but not shooting
            if (bot.IsAimingAtEnemy && !curIsAttacking)
                bot.IsAttacking = true;

            // Cancel crouch after attack ends
            if (_prevIsAttacking.TryGetValue(idx, out bool prevAttack) && prevAttack && !curIsAttacking)
                bot.IsCrouching = false;

            _prevIsAttacking[idx] = curIsAttacking;

            // Track lateral direction for peek
            if (!curIsAttacking)
            {
                _hasFiredThisAttack.Remove(idx);
                float yawL2 = pawn.EyeAngles.Y * MathF.PI / 180f;
                float latX  = -MathF.Sin(yawL2);
                float latY  =  MathF.Cos(yawL2);
                float latSpd = pawn.AbsVelocity.X * latX + pawn.AbsVelocity.Y * latY;
                if (MathF.Abs(latSpd) > 10f)
                    _lastLateralDir[idx] = latSpd > 0f ? 1f : -1f;
            }

            // ---- Ladder Stuck Fix ----
            var moveServices = pawn.MovementServices?.As<CCSPlayer_MovementServices>();
            bool hasLadderNormal = false;
            if (moveServices != null)
            {
                ref Vector ladderNormal = ref moveServices.LadderNormal;
                hasLadderNormal = ladderNormal.X != 0f || ladderNormal.Y != 0f || ladderNormal.Z != 0f;
            }
            bool nearLadder = pawn.MoveType == MoveType_t.MOVETYPE_LADDER || hasLadderNormal;

            if (nearLadder) _ladderExitTime[idx] = now;

            bool inLadderCooldown = nearLadder
                || (_ladderExitTime.TryGetValue(idx, out float exitTime) && now - exitTime < 5.0f);

            bool inAir = !inLadderCooldown
                      && (pawn.GroundEntity.Value == null || !pawn.GroundEntity.Value.IsValid);

            _prevInAir.TryGetValue(idx, out bool prevInAir);

            // ---- Door Stuck Fix: skip physics manipulation during cooldown ----
            if (inDoorCooldown)
            {
                _prevInAir[idx] = inAir;
                continue;
            }

            // ---- Jump Crouch (air movement control) ----
            float yawDir  = pawn.EyeAngles.Y * MathF.PI / 180f;
            float fwdX    = MathF.Cos(yawDir);
            float fwdY    = MathF.Sin(yawDir);
            float currentFwd = pawn.AbsVelocity.X * fwdX + pawn.AbsVelocity.Y * fwdY;

            if (currentFwd >= 20f || currentFwd <= -20f)
                _lastForwardDir[idx] = currentFwd > 0f ? 1f : -1f;

            if (inAir)
            {
                if (!_isFreezeTime && !pawn.IsDefusing)
                    bot.IsCrouching = true;

                if (!curIsAttacking)
                {
                    float targetSpeed;
                    if (currentFwd <= -20f)
                        targetSpeed = -215f;
                    else if (currentFwd >= 20f)
                        targetSpeed = 215f;
                    else
                    {
                        float lastDir = _lastForwardDir.TryGetValue(idx, out float d) ? d : 1f;
                        targetSpeed = lastDir > 0f ? 215f : -215f;
                    }

                    const float accel = 12f;
                    const float tickInterval = 0.015625f;
                    float delta = targetSpeed - currentFwd;

                    if ((targetSpeed > 0 && delta > 0) || (targetSpeed < 0 && delta < 0))
                    {
                        float addSpeed = delta * accel * tickInterval;
                        pawn.AbsVelocity.X += fwdX * addSpeed;
                        pawn.AbsVelocity.Y += fwdY * addSpeed;
                    }
                }
            }

            // Cancel crouch on landing
            if (prevInAir && !inAir)
                bot.IsCrouching = false;

            _prevInAir[idx] = inAir;

            // ---- Normal Un-Stuck Process ----
            if (bot.IsStuck)
            {
                bot.IsRunning = true;
                bot.JumpTimestamp = 0f;

                var stuckJumpTimer = bot.StuckJumpTimer;
                stuckJumpTimer.Duration = 0f;
                stuckJumpTimer.Timestamp.Value = now;
                stuckJumpTimer.Timescale = 1f;

                var curPos = pawn.AbsOrigin;
                if (curPos.HasValue)
                {
                    float speed2D = MathF.Sqrt(
                        pawn.AbsVelocity.X * pawn.AbsVelocity.X +
                        pawn.AbsVelocity.Y * pawn.AbsVelocity.Y);

                    if (!_stuckStartTime.ContainsKey(idx))
                    {
                        _stuckStartTime[idx] = now;
                        _stuckStartPos[idx]  = curPos.Value;
                        _stuckJumpDone[idx]  = false;
                        _stuckMaxSpeed[idx]  = 0f;
                    }

                    if (speed2D > _stuckMaxSpeed.GetValueOrDefault(idx))
                        _stuckMaxSpeed[idx] = speed2D;

                    float elapsed = now - _stuckStartTime.GetValueOrDefault(idx);
                    Vector sp     = _stuckStartPos.GetValueOrDefault(idx, curPos.Value);
                    float dist2D  = MathF.Sqrt(
                        MathF.Pow(curPos.Value.X - sp.X, 2) +
                        MathF.Pow(curPos.Value.Y - sp.Y, 2));
                    float maxSpd  = _stuckMaxSpeed.GetValueOrDefault(idx);

                    bool condA = elapsed >= 1.0f && maxSpd <= 10f;
                    bool condB = elapsed >= 3.0f && maxSpd > 10f && dist2D < 75f;

                    if ((condA || condB) && !_stuckJumpDone.GetValueOrDefault(idx))
                    {
                        bot.IsCrouching = false;
                        _stuckJumpDone[idx] = true;

                        int jumpCount = _stuckJumpCount.GetValueOrDefault(idx);
                        _stuckJumpCount[idx] = jumpCount + 1;

                        float sideSign  = (jumpCount % 2 == 0) ? 1f : -1f;
                        float offsetRad = 30f * MathF.PI / 180f * sideSign;
                        float baseYaw   = pawn.EyeAngles.Y * MathF.PI / 180f;
                        float backYaw   = baseYaw + MathF.PI + offsetRad;

                        pawn.AbsVelocity.X = MathF.Cos(backYaw) * 100f;
                        pawn.AbsVelocity.Y = MathF.Sin(backYaw) * 100f;

                        var repathTimer = bot.RepathTimer;
                        repathTimer.Duration = 0f;
                        repathTimer.Timestamp.Value = now;
                        repathTimer.Timescale = 1f;

                        _stuckStartTime[idx] = now;
                        _stuckStartPos[idx]  = curPos.Value;
                        _stuckMaxSpeed[idx]  = 0f;
                    }
                }
            }
            else
            {
                _stuckStartTime.Remove(idx);
                _stuckStartPos.Remove(idx);
                _stuckJumpDone.Remove(idx);
                _stuckMaxSpeed.Remove(idx);

                // Idle repath: speed < 5 for 5s → force repath
                float speed2DIdle = MathF.Sqrt(
                    pawn.AbsVelocity.X * pawn.AbsVelocity.X +
                    pawn.AbsVelocity.Y * pawn.AbsVelocity.Y);

                if (speed2DIdle < 5f)
                {
                    if (!_idleStartTime.ContainsKey(idx))
                        _idleStartTime[idx] = now;

                    float idleElapsed = now - _idleStartTime[idx];
                    float lastRepath  = _lastRepathTime.GetValueOrDefault(idx, -999f);

                    if (idleElapsed >= 5f && now - lastRepath >= 5f
                        && !curIsAttacking && !pawn.IsDefusing)
                    {
                        bot.IsCrouching = false;
                        _lastRepathTime[idx] = now;

                        var repathTimer = bot.RepathTimer;
                        repathTimer.Duration = 0f;
                        repathTimer.Timestamp.Value = now;
                        repathTimer.Timescale = 1f;

                        BotState_ResetLookAround(bot);
                    }
                }
                else
                {
                    _idleStartTime.Remove(idx);
                }
            }

            // ---- Inferno Sewer Stuck Fix ----
            var absOrigin = pawn.AbsOrigin;
            if (absOrigin.HasValue)
            {
                bool isInferno = string.Equals(
                    Core.Engine.GlobalVars.MapName.ToString(),
                    "de_inferno",
                    StringComparison.OrdinalIgnoreCase);

                if (isInferno)
                {
                    float dx = absOrigin.Value.X - 285f;
                    float dy = absOrigin.Value.Y - 450f;
                    if (MathF.Sqrt(dx * dx + dy * dy) < 50f)
                    {
                        var repathTimer = bot.RepathTimer;
                        repathTimer.Duration = 0f;
                        repathTimer.Timestamp.Value = now;
                        repathTimer.Timescale = 1f;
                    }
                }
            }
        }
    }

    private static void BotState_ResetLookAround(CCSBot bot)
    {
        bot.InhibitLookAroundTimestamp = 0f;
        bot.CheckedHidingSpotCount = 0;
        bot.LookAroundStateTimestamp = 0f;
    }
}
