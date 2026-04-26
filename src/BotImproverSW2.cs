using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Plugins;

namespace BotImproverSW2;

[PluginMetadata(Id = "BotImproverSW2", Version = "1.0.0", MinimumAPIVersion = "1.2.0")]
public partial class BotImproverSW2(ISwiftlyCore core) : BasePlugin(core)
{
    public override void Load(bool hotReload)
    {
        BotAI_Load();
        BotAimImprover_Load();
        BotRandomizer_Load();
        BotState_Load();
        BotBuy_Load();
        ExecAfter_Load();
        BotDifficulty_Load();
        Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation("[BotImproverSW2] Loaded (hotReload={hotReload}).", hotReload);
    }

    public override void Unload()
    {
        BotAI_Unload();
        BotAimImprover_Unload();
        BotRandomizer_Unload();
        BotState_Unload();
        BotBuy_Unload();
        ExecAfter_Unload();
        BotDifficulty_Unload();
        Core.LoggerFactory.CreateLogger<BotImproverSW2>().LogInformation("[BotImproverSW2] Unloaded.");
    }
}
