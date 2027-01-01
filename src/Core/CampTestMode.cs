using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private ModConfig config=new();
    private bool TestMode => config.TestMode && PlayingSolo;

    private void ConfigureTesting()
    {
        config=Helper.ReadConfig<ModConfig>();
        Helper.ConsoleCommands.Add("btw_test","btw_test [on|off] — 查询或切换单人内测免交材料模式。",TestCommand);
        if (config.TestMode) Monitor.Log(T("test.on"),LogLevel.Info);
    }

    private void TestCommand(string command,string[] args)
    {
        if (args.Length==0)
        {
            Monitor.Log(T(config.TestMode?"test.on":"test.off"),LogLevel.Info);
            return;
        }
        var option=args[0].ToLowerInvariant();
        if (args.Length!=1 || option is not ("on" or "off"))
        {
            Monitor.Log("btw_test [on|off]",LogLevel.Warn);
            return;
        }
        // A confirmation must use the same source the player saw in its prompt.
        if (Context.IsWorldReady && (!PlayingSolo || !Context.IsPlayerFree || pending!=null || Game1.eventUp))
        {
            Monitor.Log(T("test.busy"),LogLevel.Warn);
            return;
        }
        var updated=new ModConfig { TestMode=option=="on" };
        Helper.WriteConfig(updated);
        config=updated;
        guideDirty=true;
        string message=T(config.TestMode?"test.on":"test.off");
        Monitor.Log(message,LogLevel.Info);
        if (Context.IsWorldReady) Game1.showGlobalMessage(message);
    }

    private TaskSupplies Supplies(params Cargo[] costs) => new(TestMode,Inventory(),RemoveStock,costs);
    private string StockLabel(int count) => TestMode ? T("test.free") : $"{T("board.bag")} {count}";
    private string CargoLabel(Cargo cost) =>
        $"{ItemLabel(cost.ItemId)} ×{cost.Quantity}（{StockLabel(Supplies(cost).Count(cost.ItemId))}）";
}
