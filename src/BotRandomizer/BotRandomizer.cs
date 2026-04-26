using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEvents;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Misc;

namespace BotImproverSW2;

public partial class BotImproverSW2
{
    private readonly Random _random = new();
    private readonly Dictionary<int, string> _botModels = [];
    private readonly Dictionary<int, int> _botKits = [];

    private static readonly string[] CtModels =
    [
        "agents/models/ctm_diver/ctm_diver_varianta.vmdl",
        "agents/models/ctm_diver/ctm_diver_variantb.vmdl",
        "agents/models/ctm_diver/ctm_diver_variantc.vmdl",
        "agents/models/ctm_fbi/ctm_fbi.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_varianta.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_variantb.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_variantc.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_variantd.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_variante.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_variantf.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_variantg.vmdl",
        "agents/models/ctm_fbi/ctm_fbi_varianth.vmdl",
        "agents/models/ctm_gendarmerie/ctm_gendarmerie_varianta.vmdl",
        "agents/models/ctm_gendarmerie/ctm_gendarmerie_variantb.vmdl",
        "agents/models/ctm_gendarmerie/ctm_gendarmerie_variantc.vmdl",
        "agents/models/ctm_gendarmerie/ctm_gendarmerie_variantd.vmdl",
        "agents/models/ctm_gendarmerie/ctm_gendarmerie_variante.vmdl",
        "agents/models/ctm_sas/ctm_sas.vmdl",
        "agents/models/ctm_sas/ctm_sas_variantf.vmdl",
        "agents/models/ctm_sas/ctm_sas_variantg.vmdl",
        "agents/models/ctm_st6/ctm_st6_variante.vmdl",
        "agents/models/ctm_st6/ctm_st6_variantg.vmdl",
        "agents/models/ctm_st6/ctm_st6_varianti.vmdl",
        "agents/models/ctm_st6/ctm_st6_variantj.vmdl",
        "agents/models/ctm_st6/ctm_st6_variantk.vmdl",
        "agents/models/ctm_st6/ctm_st6_variantl.vmdl",
        "agents/models/ctm_st6/ctm_st6_variantm.vmdl",
        "agents/models/ctm_st6/ctm_st6_variantn.vmdl",
        "agents/models/ctm_swat/ctm_swat_variante.vmdl",
        "agents/models/ctm_swat/ctm_swat_variantf.vmdl",
        "agents/models/ctm_swat/ctm_swat_variantg.vmdl",
        "agents/models/ctm_swat/ctm_swat_varianth.vmdl",
        "agents/models/ctm_swat/ctm_swat_varianti.vmdl",
        "agents/models/ctm_swat/ctm_swat_variantj.vmdl",
        "agents/models/ctm_swat/ctm_swat_variantk.vmdl",
    ];

    private static readonly string[] TModels =
    [
        "agents/models/tm_balkan/tm_balkan_variantf.vmdl",
        "agents/models/tm_balkan/tm_balkan_variantg.vmdl",
        "agents/models/tm_balkan/tm_balkan_varianth.vmdl",
        "agents/models/tm_balkan/tm_balkan_varianti.vmdl",
        "agents/models/tm_balkan/tm_balkan_variantj.vmdl",
        "agents/models/tm_balkan/tm_balkan_variantk.vmdl",
        "agents/models/tm_balkan/tm_balkan_variantl.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_varianta.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variantb.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variantb2.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variantc.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variantd.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variante.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variantf.vmdl",
        "agents/models/tm_jungle_raider/tm_jungle_raider_variantf2.vmdl",
        "agents/models/tm_leet/tm_leet_varianta.vmdl",
        "agents/models/tm_leet/tm_leet_variantb.vmdl",
        "agents/models/tm_leet/tm_leet_variantc.vmdl",
        "agents/models/tm_leet/tm_leet_variantd.vmdl",
        "agents/models/tm_leet/tm_leet_variante.vmdl",
        "agents/models/tm_leet/tm_leet_variantf.vmdl",
        "agents/models/tm_leet/tm_leet_variantg.vmdl",
        "agents/models/tm_leet/tm_leet_varianth.vmdl",
        "agents/models/tm_leet/tm_leet_varianti.vmdl",
        "agents/models/tm_leet/tm_leet_variantj.vmdl",
        "agents/models/tm_phoenix/tm_phoenix.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_varianta.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_variantb.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_variantc.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_variantd.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_variantf.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_variantg.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_varianth.vmdl",
        "agents/models/tm_phoenix/tm_phoenix_varianti.vmdl",
        "agents/models/tm_professional/tm_professional_varf.vmdl",
        "agents/models/tm_professional/tm_professional_varf1.vmdl",
        "agents/models/tm_professional/tm_professional_varf2.vmdl",
        "agents/models/tm_professional/tm_professional_varf3.vmdl",
        "agents/models/tm_professional/tm_professional_varf4.vmdl",
        "agents/models/tm_professional/tm_professional_varf5.vmdl",
        "agents/models/tm_professional/tm_professional_varg.vmdl",
        "agents/models/tm_professional/tm_professional_varh.vmdl",
        "agents/models/tm_professional/tm_professional_vari.vmdl",
        "agents/models/tm_professional/tm_professional_varj.vmdl",
    ];

    private static readonly int[] KitIds =
    [
         1,  2,  3,  4,  5,  6,  7,  8,  9, 10,
        11, 12, 13, 14, 15, 16, 17, 18, 19, 20,
        21, 22, 23, 24, 25, 26, 27, 28, 29, 30,
        31, 39, 40, 41, 42, 43, 44, 45, 46, 47,
        48, 49, 50, 51, 52, 53, 54, 55, 56, 57,
        58, 59, 60, 61, 62, 63, 64, 65, 66, 67,
        68, 69, 70, 71, 72, 73, 74, 75, 76, 78,
        79, 80, 81, 82, 83, 84, 85, 86, 87, 88,
        89, 90, 91, 92, 93, 94, 95, 96,
    ];

    private void BotRandomizer_Load()
    {
        Core.Event.OnMapLoad += OnMapLoad_BotRandomizer;
        Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation("[BotRandomizer] Loaded.");
    }

    private void BotRandomizer_Unload()
    {
        Core.Event.OnMapLoad -= OnMapLoad_BotRandomizer;
    }

    private void OnMapLoad_BotRandomizer(IOnMapLoadEvent @event)
    {
        _botModels.Clear();
        _botKits.Clear();
        // Note: SwiftlyS2 has no Server.PrecacheModel equivalent.
        // CS2 engine precaches common character models automatically.
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerSpawn_Randomizer(EventPlayerSpawn @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        var ctrl = player.Controller;
        byte team = ctrl.TeamNum;
        if (team != 2 && team != 3) return HookResult.Continue; // not CT or T

        int slot = player.Slot;

        if (!_botModels.TryGetValue(slot, out string? model))
        {
            string[] pool = team == 3 ? CtModels : TModels;
            model = pool[_random.Next(pool.Length)];
            _botModels[slot] = model;
        }

        if (!_botKits.TryGetValue(slot, out int kitId))
        {
            kitId = KitIds[_random.Next(KitIds.Length)];
            _botKits[slot] = kitId;
        }

        var pawn          = player.PlayerPawn;
        var assignedModel = model;
        var assignedKit   = kitId;

        Core.Scheduler.NextTick(() =>
        {
            if (pawn == null || !pawn.IsValid) return;
            pawn.SetModel(assignedModel);

            ctrl.MusicKitID = assignedKit;
            ctrl.MusicKitIDUpdated();
        });

        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerTeam_Randomizer(EventPlayerTeam @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        _botModels.Remove(player.Slot);
        return HookResult.Continue;
    }

    // MVP: In Pre hook, set the correct MusicKitID on the controller so that
    // CS2 broadcasts the event with the right music kit.
    // SwiftlyS2 has no FireEventToClient, so we modify the event's MusickItID field directly.
    [GameEventHandler(HookMode.Pre)]
    public HookResult OnRoundMvp_Randomizer(EventRoundMvp @event)
    {
        var player = @event.UserIdPlayer;
        if (player == null || !player.IsFakeClient) return HookResult.Continue;

        if (!_botKits.TryGetValue(player.Slot, out int kitId)) return HookResult.Continue;

        var ctrl = player.Controller;
        if (ctrl.MusicKitID != kitId)
        {
            ctrl.MusicKitID = kitId;
            ctrl.MusicKitIDUpdated();
        }

        @event.MusickItID = kitId;
        return HookResult.Continue;
    }
}
