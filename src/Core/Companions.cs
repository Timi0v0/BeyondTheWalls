namespace BeyondTheWalls;

// Companions have fixed places beside the tents. Only booked guests use the appointment calendar.
public sealed class CompanionPack
{
    public string? Host { get; set; }
    public Guest[] Members { get; set; } = Array.Empty<Guest>();
    public Gathering[] Scenes { get; set; } = Array.Empty<Gathering>();
    public static readonly int[] Positions = { 13,23,9,27,7,29 };

    public void Validate(string packId, Guest[] existing, Gathering[] scenes, Supply[] jobs, Func<string,bool> translated)
    {
        if (Members is not { Length: > 0 } || Scenes == null)
            throw new InvalidDataException("Missing companion list.");
        Guest.Validate(existing.Concat(Members));
        string prefix = packId.ToLowerInvariant()+".";
        foreach (var g in Members)
        {
            if (!g.Id.StartsWith(prefix,StringComparison.Ordinal) || g.Id.Length == prefix.Length
                || g.Actor != null || g.Sprite.Contains("..") || g.Sprite.Contains('\\') || g.Sprite.StartsWith('/'))
                throw new InvalidDataException("Invalid companion: "+g.Id);
            foreach (string part in new[]{"name","intro","again","rain","trusted"})
                if (!translated($"guest.{g.Id}.{part}"))
                    throw new InvalidDataException($"Missing companion text: {g.Id}.{part}");
            if (g.UnlockScene != null && !Scenes.Any(s => s.Id == g.UnlockScene && s.Guests.Contains(g.Id)))
                throw new InvalidDataException("Missing arrival event: "+g.Id);
            if (g.Expressions == null || g.Expressions.Any(e => e.Value is < 1 or > 63 || !translated(e.Key)))
                throw new InvalidDataException("Invalid companion expression: "+g.Id);
        }
        // A later pack can invite partners from an already loaded companion pack.
        Gathering.Validate(Scenes,existing.Concat(Members).ToArray(),jobs,translated);
        if (Scenes.Any(s=>s.RequiresTable!=null && !scenes.Any(old=>old.HasTable && old.Id==s.RequiresTable)))
            throw new InvalidDataException("Missing prerequisite table in an earlier pack.");
        if (Scenes.Any(s => !s.Id.StartsWith(prefix,StringComparison.Ordinal)
            || scenes.Any(old => old.Id.Equals(s.Id,StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException("Conflicting companion event ID.");
    }

    public static string Greeting(Progress state, string id, bool rain)
    {
        string person = "guest."+id;
        return !state.HasMet(person) ? "intro" : rain ? "rain" : state.Trust(person)>0 ? "trusted" : "again";
    }
}
