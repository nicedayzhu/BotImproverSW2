using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEvents;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.Misc;
using BotImproverSW2.Utils;
using System.Runtime.InteropServices;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    private record PatchState(string Name, nint Address, byte[] OriginalBytes);
    private readonly List<PatchState> _appliedPatches = [];

    private bool _isLinux = false;
    private bool _botAIGameDataReady = false;

    private void BotAI_Load()
    {
        _isLinux = !System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows);
        _botAIGameDataReady = BotAI_LoadPatchDefinitions();
        if (!_botAIGameDataReady)
        {
            Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError("[BotAI] Failed to load gamedata patch definitions. BotAI patches disabled.");
            return;
        }

        int applied = 0;

        foreach (var def in _patchDefinitions.Values)
        {
            if (BotAI_ApplyPatch(def))
                applied++;
            else
                Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] '{def.Name}': FAILED to apply.");
        }
        Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation($"[BotAI] Applied {applied}/{_patchDefinitions.Count} patches.");
    }

    private void BotAI_Unload()
    {
        foreach (var p in _appliedPatches) BotAI_RestorePatch(p);
        _appliedPatches.Clear();
        _patchDefinitions.Clear();
        _botAIGameDataReady = false;
        Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation("[BotAI] All patches restored.");
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerSpawn_BotAI(EventPlayerSpawn @event)
    {
        if (!_botAIGameDataReady) return HookResult.Continue;

        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        var ctrl = player.Controller;
        var pawn = player.PlayerPawn;
        if (pawn == null || ctrl.TeamNum <= 1 || !pawn.BotAllowActive)
            return HookResult.Continue;

        var gameRules = Core.EntitySystem.GetGameRules();
        if (gameRules == null || gameRules.BombPlanted) return HookResult.Continue;

        BotAI_UpdateBotBombState(pawn, ctrl.PlayerName);
        return HookResult.Continue;
    }

    private bool BotAI_ApplyPatch(BotAIPatchDefinition def)
    {
        try
        {
            if (!Core.GameData.TryGetSignature(def.Name, out var sigAddr))
            {
                Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] '{def.Name}': signature not found in signatures.jsonc.");
                return false;
            }
            if (def.PatchBytes.Length == 0)
            {
                Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] '{def.Name}': patch bytes are empty.");
                return false;
            }
            nint targetAddr = sigAddr + def.PatchOffset;

            var origBytes = new byte[def.PatchBytes.Length];
            Marshal.Copy(targetAddr, origBytes, 0, origBytes.Length);
            if (!BotAI_ValidateOrig(origBytes, def.ExpectedOriginal))
            {
                Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError(
                    $"[BotAI] '{def.Name}': byte mismatch at 0x{targetAddr:X}. " +
                    $"Expected [{def.ExpectedOriginal}] got [{string.Join(" ", origBytes.Select(b => $"{b:X2}"))}].");
                return false;
            }

            if (!MemoryPatchHelper.WriteBytes(sigAddr, def.PatchOffset, def.PatchBytes))
            {
                Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] '{def.Name}': WriteBytes failed.");
                return false;
            }

            _appliedPatches.Add(new PatchState(def.Name, targetAddr, origBytes));
            Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation(
                $"[BotAI] '{def.Name}' patched at 0x{targetAddr:X} ({def.PatchBytes.Length} bytes).");
            return true;
        }
        catch (Exception ex)
        {
            Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] '{def.Name}': {ex.Message}");
            return false;
        }
    }

    private void BotAI_RestorePatch(PatchState p)
    {
        try { MemoryPatchHelper.WriteBytes(p.Address, 0, p.OriginalBytes); }
        catch (Exception ex) { Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] Restore '{p.Name}': {ex.Message}"); }
    }

    private static bool BotAI_ValidateOrig(byte[] actual, string expectedHex)
    {
        var tokens = expectedHex.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (actual.Length != tokens.Length) return false;
        for (int i = 0; i < tokens.Length; i++)
        {
            if (tokens[i] == "?") continue;
            if (actual[i] != Convert.ToByte(tokens[i], 16)) return false;
        }
        return true;
    }

    private static byte[] BotAI_ParseHex(string hex) =>
        hex.Split(' ', StringSplitOptions.RemoveEmptyEntries)
           .Where(t => t != "?")
           .Select(t => Convert.ToByte(t, 16))
           .ToArray();

    private void BotAI_UpdateBotBombState(SwiftlyS2.Shared.SchemaDefinitions.CCSPlayerPawn pawn, string playerName)
    {
        try
        {
            var bot = pawn.Bot;
            if (bot == null) return;
            nint handle = bot.Address;
            if (handle == nint.Zero) return;

            nint gsPtr = handle + _botOffsetGameState;
            if (Marshal.ReadByte(gsPtr + _botOffsetIsRoundOver) != 0) return;

            nint bombAddr = gsPtr + _botOffsetBombState;
            if (Marshal.ReadInt32(bombAddr) != 0)
                MemoryPatchHelper.WriteBytes(bombAddr, 0, [0x00, 0x00, 0x00, 0x00]);
        }
        catch (Exception ex)
        {
            Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] UpdateBotBombState({playerName}): {ex.Message}");
        }
    }
}
