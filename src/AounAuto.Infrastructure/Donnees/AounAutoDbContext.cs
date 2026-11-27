using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Donnees;

public class AounAutoDbContext(DbContextOptions<AounAutoDbContext> options) : DbContext(options)
{
    public DbSet<Service> Services => Set<Service>();
    public DbSet<OptionService> Options => Set<OptionService>();
    public DbSet<ReglagesGarage> Reglages => Set<ReglagesGarage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AounAutoDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // Dinars tunisiens : 3 décimales partout.
        configurationBuilder.Properties<decimal>().HavePrecision(10, 3);
}
