namespace BeyondTheWalls;

internal sealed class ModConfig
{
    public bool TestMode { get; set; }
}

// Only mission costs use this source. Keep the stock and its debit callback paired:
// provisioned items have no backpack slots and never reach the player's inventory.
internal sealed class TaskSupplies
{
    public IEnumerable<Stock> Items { get; }
    public Action<int,int> Remove { get; }

    public TaskSupplies(bool testMode, IEnumerable<Stock> bag, Action<int,int> remove, params Cargo[] costs)
    {
        if (testMode)
        {
            Items=costs.Select((c,i)=>new Stock(-1-i,c.ItemId,c.Quantity,0)).ToArray();
            Remove=(_,_)=>{};
        }
        else
        {
            Items=bag;
            Remove=remove;
        }
    }

    public int Count(string id) => Items.Where(i=>i.Id==id).Sum(i=>i.Count);
}
