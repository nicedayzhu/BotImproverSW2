using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    private readonly Dictionary<string, BotAIPatchDefinition> _patchDefinitions = new(StringComparer.Ordinal);

    private int _botOffsetGameState;
    private int _botOffsetIsRoundOver;
    private int _botOffsetBombState;

    // Signature name == patch name (key in botai_patches.jsonc, must match signatures.jsonc).
    private sealed record BotAIPatchDefinition(
        string Name,
        int PatchOffset,
        byte[] PatchBytes,
        string ExpectedOriginal
    );

    private sealed class PatchEntry
    {
        public string? Windows { get; init; }
        public string? Linux { get; init; }
        public int? WindowsOffset { get; init; }
        public int? LinuxOffset { get; init; }
        public int? Offset { get; init; }
        public string? ExpectedOriginal { get; init; }
        public string? LinuxExpectedOriginal { get; init; }
    }

    private bool BotAI_LoadPatchDefinitions()
    {
        try
        {
            _patchDefinitions.Clear();

            var patchesPath = Path.Combine(Core.PluginPath, "resources", "gamedata", "botai_patches.jsonc");
            var entries = BotAI_LoadJsonc<Dictionary<string, PatchEntry>>(patchesPath);

            foreach (var (name, entry) in entries)
            {
                string? patchHex = _isLinux ? entry.Linux : entry.Windows;
                if (string.IsNullOrWhiteSpace(patchHex))
                {
                    Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation($"[BotAI] '{name}': no patch data for this platform, skipping.");
                    continue;
                }

                string? expectedOriginal = _isLinux ? entry.LinuxExpectedOriginal : entry.ExpectedOriginal;
                if (string.IsNullOrWhiteSpace(expectedOriginal))
                {
                    Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogWarning($"[BotAI] '{name}': no expected-original bytes for this platform, skipping.");
                    continue;
                }

                int patchOffset = _isLinux
                    ? entry.LinuxOffset ?? entry.Offset ?? 0
                    : entry.WindowsOffset ?? entry.Offset ?? 0;

                _patchDefinitions[name] = new BotAIPatchDefinition(
                    name,
                    patchOffset,
                    BotAI_ParseHex(patchHex),
                    expectedOriginal
                );
            }

            _botOffsetGameState = BotAI_GetRequiredOffset("BotAI::GameState");
            _botOffsetIsRoundOver = BotAI_GetRequiredOffset("BotAI::IsRoundOver");
            _botOffsetBombState = BotAI_GetRequiredOffset("BotAI::BombState");

            return _patchDefinitions.Count > 0;
        }
        catch (Exception ex)
        {
            Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogError($"[BotAI] Failed to load patch definitions: {ex.Message}");
            _patchDefinitions.Clear();
            return false;
        }
    }

    private int BotAI_GetRequiredOffset(string offsetName)
    {
        if (!Core.GameData.TryGetOffset(offsetName, out var value))
            throw new InvalidOperationException($"Offset '{offsetName}' not found.");
        return (int)value;
    }

    private static T BotAI_LoadJsonc<T>(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidOperationException($"Failed to parse '{path}'.");
    }
}
