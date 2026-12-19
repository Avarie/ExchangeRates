using ExchangeRates.Models;
using Microsoft.EntityFrameworkCore;

namespace ExchangeRates.Repository
{
    public class CurrencyDbContext : DbContext
    {
        public CurrencyDbContext(DbContextOptions<CurrencyDbContext> options) : base(options)
        {
        }

        public DbSet<CurrencyItem> Items { get; set; }
        public DbSet<PreparedDataItem> PreparedData { get; set; }
        public DbSet<VisitorDataItem> VisitorStatistics { get; set; }
        public DbSet<FingerPrintData> FingerPrintData { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<CurrencyItem>(entity =>
            {
                // nvarchar(max) columns can't be part of an index
                entity.Property(x => x.Type).HasMaxLength(8);
                entity.Property(x => x.Name).HasMaxLength(64);

                // every chart query is "WHERE Type IN (...) AND Date >= @from" and reads Name, Buy, Sell:
                // the covering index answers it without touching the table
                entity.HasIndex(x => new { x.Type, x.Date })
                    .IncludeProperties(x => new { x.Name, x.Buy, x.Sell });
            });

            modelBuilder.Entity<VisitorDataItem>()
                .HasMany(p => p.FingerPrints)
                .WithOne(x => x.VisitorDataItem);

            modelBuilder.Entity<FingerPrintData>()
                .HasOne(x => x.VisitorDataItem)
                .WithMany(x => x.FingerPrints);

            base.OnModelCreating(modelBuilder);
        }
    }
}
