using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Infrastructure.Persistence.Development;

internal sealed class StarterCatalog
{
    private sealed record CatalogEntry(int FixtureId, int InitialCatalogId, DateOnly InitialCreatedOn,
        string Name, string Provider, string Owner,
        string Keyword, string Shortcode);

    private static readonly CatalogEntry[] Entries =
    [
        new(1, 1, new(2026, 9, 2), "CloudPlay Games", "PixelForge Studio", "Cedar Mobile", "PLAY", "1234"),
        new(2, 2, new(2026, 9, 5), "Reels Video", "Frameline Media", "Gulf Connect", "REELS", "2345"),
        new(3, 3, new(2026, 9, 8), "Kids Learn", "BrightSteps", "Nova Telecom", "LEARN", "3456"),
        new(4, 4, new(2026, 9, 12), "FitDaily", "Pulse Labs", "Cedar Mobile", "FIT", "4567")
    ];

    private readonly Dictionary<string, (int SourceId, int DatabaseId)> services = new();
    private readonly Dictionary<string, int> operators = new();

    public StarterCatalog(MobiBoxDbContext db)
    {
        var carriers = db.Operators.AsNoTracking().ToList();
        var originalCarriers = new[] { (1, "Cedar Mobile"), (2, "Gulf Connect"), (3, "Nova Telecom") };
        foreach (var (originalId, name) in originalCarriers)
        {
            var carrier = carriers.SingleOrDefault(row => row.Name == name)
                ?? carriers.SingleOrDefault(row => row.Id == originalId
                    && !originalCarriers.Any(original => original.Item2 == row.Name))
                ?? throw new InvalidDataException($"Cannot resolve starter billing operator '{name}'.");
            operators.Add(name, carrier.Id);
        }

        // The initial migration assigned the catalog IDs and creation timestamps. Both survive normal edits.
        // A matching owner, command, name and provider also identifies a service in a re-keyed catalog.
        var catalog = db.Services.IgnoreQueryFilters().AsNoTracking().ToList();
        foreach (var entry in Entries)
        {
            bool SameCommand(Service service) => service.OperatorId == operators[entry.Owner]
                && service.Keyword == entry.Keyword && service.Shortcode == entry.Shortcode;
            var matches = catalog.Where(service =>
                (SameCommand(service) && service.Name == entry.Name && service.Provider == entry.Provider)
                || (service.Id == entry.InitialCatalogId
                    && service.CreatedAt == entry.InitialCreatedOn.ToDateTime(TimeOnly.MinValue)))
                .ToList();

            if (matches.Count != 1)
                throw new InvalidDataException($"Expected one catalog match for starter service '{entry.Name}', found {matches.Count}. Check its ID, owner, command and provider.");

            var match = matches[0];
            if (match.DeletedAt.HasValue || !SameCommand(match) || match.Name != entry.Name || match.Provider != entry.Provider)
                Console.WriteLine($"Using edited or archived catalog service {match.Id} for historical '{entry.Name}'.");
            services.Add(entry.Name, (entry.FixtureId, match.Id));
        }
    }

    public int BillingOperatorId(string name) => operators.TryGetValue(name, out var id)
        ? id : throw new InvalidDataException($"Unknown fixture billing operator '{name}'.");

    public int ServiceId(StarterEnrollment row)
    {
        if (!services.TryGetValue(row.ServiceName, out var match)
            || (row.ServiceId.HasValue && row.ServiceId != match.SourceId))
            throw new InvalidDataException($"Unknown fixture service '{row.ServiceName}' on enrollment {row.Id}.");
        return match.DatabaseId;
    }
}
