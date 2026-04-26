using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.FileSystem;
using System.Text.Json;

namespace BotImproverSW2;

/// <summary>
/// 动态 Bot 难度切换模块。
/// 通过 AddSearchPath 将指定难度的 botprofile.db 注入 GAME 搜索路径。
///
/// 关键设计：必须使用 SEARCH_PATH_PRIORITY_VPK(=2) + PATH_ADD_TO_HEAD。
/// filesystem.h 注释证明 priority 决定搜索层级先后（2=最先，0=最后）；
/// overrides/botprofile.vpk 以 VPK 层(2)挂载，用低层级的 LOOSE_FILES(1)
/// 无论 HEAD/TAIL 都永远无法覆盖它。同层下 HEAD 位置保证我们的目录最先被查。
///
/// 时机：OnMapUnload 在新图 ILoopMode::LoopInit（含 ServerActivate）之前触发，
/// 是重新注入路径的正确时机。OnMapLoad 触发时 botprofile.db 早已加载完毕。
/// </summary>
public partial class BotImproverSW2
{
    private static readonly string[] _validDifficulties = ["easy", "medium", "hard"];
    private const string BotProfileFileName = "botprofile.db";
    private string _botDifficulty = "medium";
    private string? _activeDifficultyPath;

    internal void BotDifficulty_Load()
    {
        Core.Configuration.InitializeJsonWithModel<BotDifficultySettings>("bot_difficulty.json", "BotDifficulty");

        string? saved = Core.Configuration.Manager["BotDifficulty:Difficulty"];
        if (saved != null && _validDifficulties.Contains(saved.ToLowerInvariant()))
            _botDifficulty = saved.ToLowerInvariant();

        BotDifficulty_ApplyPath(_botDifficulty);
        Core.Event.OnMapUnload += BotDifficulty_OnMapUnload;

        Core.LoggerFactory.CreateLogger<BotImproverSW2>()
            .LogInformation("[BotDifficulty] 已加载，当前难度: {d}", _botDifficulty);
    }

    internal void BotDifficulty_Unload()
    {
        Core.Event.OnMapUnload -= BotDifficulty_OnMapUnload;
        BotDifficulty_RemovePath();
        Core.LoggerFactory.CreateLogger<BotImproverSW2>()
            .LogInformation("[BotDifficulty] 已卸载，搜索路径已清除。");
    }

    // ── 换图前重新注入（OnMapUnload 在新图 LoopInit 之前触发，时机正确）─────────

    private void BotDifficulty_OnMapUnload(IOnMapUnloadEvent e)
    {
        BotDifficulty_ApplyPath(_botDifficulty);
        Core.LoggerFactory.CreateLogger<BotImproverSW2>()
            .LogInformation("[BotDifficulty] 换图前重新注入搜索路径: {d}", _botDifficulty);
    }

    // ── 搜索路径管理 ──────────────────────────────────────────────────────────

    private void BotDifficulty_ApplyPath(string difficulty)
    {
        BotDifficulty_RemovePath();

        string dir = BotDifficulty_GetDifficultyDirectory(difficulty);
        if (!Directory.Exists(dir))
        {
            Core.LoggerFactory.CreateLogger<BotImproverSW2>()
                .LogWarning("[BotDifficulty] 难度目录不存在: {dir}", dir);
            return;
        }

        // SEARCH_PATH_PRIORITY_VPK(=2) 确保与 overrides/botprofile.vpk 同层，
        // PATH_ADD_TO_HEAD 确保在该层中最先被搜索，从而覆盖 VPK 中的同名文件。
        Core.GameFileSystem.AddSearchPath(
            dir, "GAME",
            SearchPathAdd_t.PATH_ADD_TO_HEAD,
            SearchPathPriority_t.SEARCH_PATH_PRIORITY_VPK);
        _activeDifficultyPath = dir;

        string dbPath = Path.Combine(dir, BotProfileFileName);
        Core.LoggerFactory.CreateLogger<BotImproverSW2>()
            .LogInformation("[BotDifficulty] 已注入搜索路径: {dir} | dbExists={exists} | dbSize={size}",
                dir,
                File.Exists(dbPath),
                File.Exists(dbPath) ? new FileInfo(dbPath).Length : 0);
    }

    private void BotDifficulty_RemovePath()
    {
        if (_activeDifficultyPath == null) return;
        Core.GameFileSystem.RemoveSearchPath(_activeDifficultyPath, "GAME");
        _activeDifficultyPath = null;
    }

    private string BotDifficulty_GetDifficultyDirectory(string difficulty)
        => Path.Combine(Core.PluginPath, "resources", "difficulty", difficulty);

    private string BotDifficulty_GetSearchPathSummary(int count)
        => Core.GameFileSystem.GetSearchPath("GAME", GetSearchPathTypes_t.GET_SEARCH_PATH_ALL, count)
            .Replace(";", " | ");

    // ── 配置持久化 ────────────────────────────────────────────────────────────

    private void BotDifficulty_SaveConfig(string difficulty)
    {
        try
        {
            string path = Core.Configuration.GetConfigPath("bot_difficulty.json");
            var model = new { BotDifficulty = new BotDifficultySettings { Difficulty = difficulty } };
            File.WriteAllText(path, JsonSerializer.Serialize(model, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Core.LoggerFactory.CreateLogger<BotImproverSW2>()
                .LogError("[BotDifficulty] 保存配置失败: {msg}", ex.Message);
        }
    }

    // ── 命令 ──────────────────────────────────────────────────────────────────

    [Command("bi_botdifficulty", registerRaw: true, helpText: "Query or set BotImprover bot difficulty [easy|medium|hard]")]
    public void CmdBotDifficulty(ICommandContext ctx)
    {
        if (ctx.Args.Length == 0)
        {
            ctx.Reply($"[BotDifficulty] Current difficulty: {_botDifficulty} | Options: easy / medium / hard");
            return;
        }

        string val = ctx.Args[0].ToLowerInvariant();
        if (!_validDifficulties.Contains(val))
        {
            ctx.Reply("[BotDifficulty] Invalid difficulty. Options: easy / medium / hard");
            return;
        }

        if (val == _botDifficulty)
        {
            ctx.Reply($"[BotDifficulty] Difficulty is already [{val}].");
            return;
        }

        _botDifficulty = val;
        BotDifficulty_ApplyPath(val);
        BotDifficulty_SaveConfig(val);
        ctx.Reply($"[BotDifficulty] Difficulty set to [{val}]. Takes effect on next map change.");
    }

    [Command("bi_botdifficulty_debug", registerRaw: true, helpText: "Show BotDifficulty status and search path summary")]
    public void CmdBotDifficultyDebug(ICommandContext ctx)
    {
        string difficultyDir = BotDifficulty_GetDifficultyDirectory(_botDifficulty);
        string dbPath = Path.Combine(difficultyDir, BotProfileFileName);
        bool dbExists = File.Exists(dbPath);
        long dbSize = dbExists ? new FileInfo(dbPath).Length : 0;
        string searchPathSummary = BotDifficulty_GetSearchPathSummary(6);

        ctx.Reply($"[BotDifficulty] Current difficulty: {_botDifficulty}");
        ctx.Reply($"[BotDifficulty] Active directory: {_activeDifficultyPath ?? "<null>"}");
        ctx.Reply($"[BotDifficulty] Target file: {dbPath} | exists={dbExists} | size={dbSize}");
        ctx.Reply($"[BotDifficulty] First 6 GAME search paths: {searchPathSummary}");
    }

    [Command("bi_botdifficulty_paths", registerRaw: true, helpText: "Print all GAME search paths to the server console")]
    public void CmdBotDifficultyPrintPaths(ICommandContext ctx)
    {
        Core.GameFileSystem.PrintSearchPaths();
        ctx.Reply("[BotDifficulty] Full search paths were printed to the server console log.");
    }
}

/// <summary>配置文件对应的模型。</summary>
public class BotDifficultySettings
{
    public string Difficulty { get; set; } = "medium";
}
