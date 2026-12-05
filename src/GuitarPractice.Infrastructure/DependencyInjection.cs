using GuitarPractice.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace GuitarPractice.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPracticeInfrastructure(this IServiceCollection services)
    {
        // Factory, not scoped context: desktop apps have no request scope; ViewModels create short-lived contexts.
        // PendingModelChangesWarning off: with it on, Migrate() first diffs the model against the snapshot (EF's
        // design-time model), which was most of a migration's time: 77 -> 17 ms on desktop, many seconds on a phone
        // (2026-12-05). Missing migrations are still caught: DatabaseInitializer's Debug-only check and MigrationTests (CI).
        services.AddDbContextFactory<PracticeDbContext>(o => o.UseSqlite(AppPaths.ConnectionString)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)));
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<LibraryStore>();
        services.AddSingleton<PracticeLogStore>();
        services.AddSingleton<WeekStore>();
        services.AddSingleton<SettingsStore>();
        services.AddSingleton<ProgressStore>();
        services.AddSingleton(sp => new MidiLibraryStore(sp.GetRequiredService<SettingsStore>()));
        services.AddSingleton<ProgressTracking>();
        services.AddSingleton<TakeLinkStore>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
