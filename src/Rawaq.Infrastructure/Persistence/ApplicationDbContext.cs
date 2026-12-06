using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Bom;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Organization;
using Rawaq.Domain.People;
using Rawaq.Domain.Production;
using Rawaq.Infrastructure.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Rawaq.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context over PostgreSQL. It is also the ASP.NET Core Identity user store
/// (<see cref="Employee"/> is the user; we don't use Identity roles, our <see cref="Role"/> carries permissions).
/// Each business module maps its tables in its own schema through IEntityTypeConfiguration classes.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityUserContext<Employee, Guid>(options), IUnitOfWork, IApplicationDbContext
{
    public DbSet<Department> Departments => Set<Department>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();

    public DbSet<Domain.Organization.Program> Programs => Set<Domain.Organization.Program>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectModel> ProjectModels => Set<ProjectModel>();

    public DbSet<BomNode> BomNodes => Set<BomNode>();

    public DbSet<Workstation> Workstations => Set<Workstation>();

    public DbSet<RoutingOperation> Operations => Set<RoutingOperation>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<CatalogOption> CatalogOptions => Set<CatalogOption>();

    public DbSet<Material> Materials => Set<Material>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Requisition> Requisitions => Set<Requisition>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own mapping first, then ours (which renames its tables into the people schema).
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AssemblyReference).Assembly);
        MapIdentityTables(builder);
        ApplyEntityConventions(builder);
    }

    private static void MapIdentityTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("employee_claims", Schemas.People);
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("employee_logins", Schemas.People);
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("employee_tokens", Schemas.People);    }

    /// <summary>
    /// Rules every <see cref="Entity"/> gets without repeating them in each configuration:
    /// <c>Version</c> is PostgreSQL's <c>xmin</c> (optimistic concurrency), domain events are not columns.
    /// </summary>
    private static void ApplyEntityConventions(ModelBuilder modelBuilder)
    {
        var roots = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && t.ClrType.IsAssignableTo(typeof(Entity)))
            .Select(t => t.ClrType)
            .ToList();

        foreach (var type in roots)
        {
            var entity = modelBuilder.Entity(type);

            // Ids are UUIDv7 made by the domain, never by the database. Without this, EF treats a new child
            // added to a loaded collection (e.g. a serial unit) as an existing row and issues an UPDATE.
            entity.Property(nameof(Entity.Id)).ValueGeneratedNever();
            entity.Ignore(nameof(Entity.DomainEvents));
            entity.Property(nameof(Entity.Version)).IsRowVersion();
        }
    }
}
