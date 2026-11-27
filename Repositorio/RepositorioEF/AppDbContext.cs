using Microsoft.EntityFrameworkCore;
using Modelo.Entidades;

namespace Repositorio.RepositorioEF;

/// <summary>
/// ENTITY FRAMEWORK CORE - CODE FIRST.
/// No escribimos el CREATE TABLE: lo genera EF a partir de las clases del Modelo.
/// Cada DbSet es una tabla. Con "dotnet ef migrations add" EF compara este modelo
/// con la última migración y genera el código C# que crea o altera las tablas.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Coche> Coches => Set<Coche>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    // Fluent API: lo que no se puede (o no queremos) expresar con atributos.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Coche>(e =>
        {
            e.ToTable("Coches");
            e.Property(c => c.Precio).HasPrecision(12, 2);   // DECIMAL(12,2)
            e.HasIndex(c => c.Marca);                        // filtros por marca más rápidos
        });

        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("Usuarios");
            e.HasIndex(u => u.NombreUsuario).IsUnique();      // no puede haber dos "admin"
        });
    }
}
