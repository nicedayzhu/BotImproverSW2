using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEvents;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Misc;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    // Persistent (every event) commands
    private string? _execAfterMapStart;
    private string? _execAfterMapEnd;
    private string? _execAfterRoundStart;

    // One-shot (next event only) commands
    private string? _execAfterMapStartOnce;
    private string? _execAfterMapEndOnce;
    private string? _execAfterRoundStartOnce;

    internal void ExecAfter_Load()
    {
        Core.Event.OnMapLoad   += ExecAfter_OnMapLoad;
        Core.Event.OnMapUnload += ExecAfter_OnMapUnload;
    }

    internal void ExecAfter_Unload()
    {
        Core.Event.OnMapLoad   -= ExecAfter_OnMapLoad;
        Core.Event.OnMapUnload -= ExecAfter_OnMapUnload;
        _execAfterMapStart = _execAfterMapEnd = _execAfterRoundStart = null;
        _execAfterMapStartOnce = _execAfterMapEndOnce = _execAfterRoundStartOnce = null;
    }

    // ── Map events ──────────────────────────────────────────────────────────

    private void ExecAfter_OnMapLoad(IOnMapLoadEvent e)
    {
        Core.Scheduler.NextTick(() =>
        {
            if (!string.IsNullOrEmpty(_execAfterMapStart))
                Core.Engine.ExecuteCommand(_execAfterMapStart);

            if (!string.IsNullOrEmpty(_execAfterMapStartOnce))
            {
                Core.Engine.ExecuteCommand(_execAfterMapStartOnce);
                _execAfterMapStartOnce = null;
            }
        });
    }

    private void ExecAfter_OnMapUnload(IOnMapUnloadEvent e)
    {
        if (!string.IsNullOrEmpty(_execAfterMapEnd))
            Core.Engine.ExecuteCommand(_execAfterMapEnd);

        if (!string.IsNullOrEmpty(_execAfterMapEndOnce))
        {
            Core.Engine.ExecuteCommand(_execAfterMapEndOnce);
            _execAfterMapEndOnce = null;
        }
    }

    // ── Round start event ────────────────────────────────────────────────────

    [GameEventHandler(HookMode.Post)]
    public HookResult ExecAfter_OnRoundStart(EventRoundStart e)
    {
        Core.Scheduler.NextTick(() =>
        {
            if (!string.IsNullOrEmpty(_execAfterRoundStart))
                Core.Engine.ExecuteCommand(_execAfterRoundStart);

            if (!string.IsNullOrEmpty(_execAfterRoundStartOnce))
            {
                Core.Engine.ExecuteCommand(_execAfterRoundStartOnce);
                _execAfterRoundStartOnce = null;
            }
        });
        return HookResult.Continue;
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    [Command("exec_after", registerRaw: true, helpText: "List exec_after commands")]
    public void CmdExecAfter(ICommandContext ctx)
    {
        ctx.Reply("exec_after_map_start \"<cmd>\"       - run after every map start");
        ctx.Reply("exec_after_map_start_once \"<cmd>\"  - run once on next map start");
        ctx.Reply("exec_after_map_end \"<cmd>\"         - run after every map end");
        ctx.Reply("exec_after_map_end_once \"<cmd>\"    - run once on next map end");
        ctx.Reply("exec_after_round_start \"<cmd>\"     - run after every round start");
        ctx.Reply("exec_after_round_start_once \"<cmd>\"- run once on next round start");
        ctx.Reply("exec_after_delay <sec> \"<cmd>\"     - run after a delay");
    }

    [Command("exec_after_map_start", registerRaw: true, helpText: "Executes a command after every map start")]
    public void CmdExecAfterMapStart(ICommandContext ctx)
    {
        string cmd = ExecAfter_GetArgs(ctx);
        if (!string.IsNullOrWhiteSpace(cmd))
            _execAfterMapStart = cmd;
    }

    [Command("exec_after_map_start_once", registerRaw: true, helpText: "Executes a command after the next map start")]
    public void CmdExecAfterMapStartOnce(ICommandContext ctx)
    {
        string cmd = ExecAfter_GetArgs(ctx);
        if (!string.IsNullOrWhiteSpace(cmd))
            _execAfterMapStartOnce = cmd;
    }

    [Command("exec_after_map_end", registerRaw: true, helpText: "Executes a command every time the map ends")]
    public void CmdExecAfterMapEnd(ICommandContext ctx)
    {
        string cmd = ExecAfter_GetArgs(ctx);
        if (!string.IsNullOrWhiteSpace(cmd))
            _execAfterMapEnd = cmd;
    }

    [Command("exec_after_map_end_once", registerRaw: true, helpText: "Executes a command when the map ends")]
    public void CmdExecAfterMapEndOnce(ICommandContext ctx)
    {
        string cmd = ExecAfter_GetArgs(ctx);
        if (!string.IsNullOrWhiteSpace(cmd))
            _execAfterMapEndOnce = cmd;
    }

    [Command("exec_after_round_start", registerRaw: true, helpText: "Executes a command after every round start")]
    public void CmdExecAfterRoundStart(ICommandContext ctx)
    {
        string cmd = ExecAfter_GetArgs(ctx);
        if (!string.IsNullOrWhiteSpace(cmd))
            _execAfterRoundStart = cmd;
    }

    [Command("exec_after_round_start_once", registerRaw: true, helpText: "Executes a command after the next round start")]
    public void CmdExecAfterRoundStartOnce(ICommandContext ctx)
    {
        string cmd = ExecAfter_GetArgs(ctx);
        if (!string.IsNullOrWhiteSpace(cmd))
            _execAfterRoundStartOnce = cmd;
    }

    [Command("exec_after_delay", registerRaw: true, helpText: "Execute a command after a delay")]
    public void CmdExecAfterDelay(ICommandContext ctx)
    {
        if (ctx.Args.Length < 2) return;
        if (!float.TryParse(ctx.Args[0], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float delay) || delay < 0)
            return;

        string commandToExecute = ExecAfter_StripQuotes(string.Join(" ", ctx.Args.Skip(1)));
        if (string.IsNullOrWhiteSpace(commandToExecute)) return;

        Core.Scheduler.DelayBySeconds(delay, () => Core.Engine.ExecuteCommand(commandToExecute));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string ExecAfter_GetArgs(ICommandContext ctx)
        => ExecAfter_StripQuotes(string.Join(" ", ctx.Args).Trim());

    private static string ExecAfter_StripQuotes(string input)
    {
        if (input.Length >= 2 && input.StartsWith('"') && input.EndsWith('"'))
            return input[1..^1];
        return input;
    }
}
