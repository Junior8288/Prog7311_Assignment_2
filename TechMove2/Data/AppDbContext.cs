using Microsoft.EntityFrameworkCore;
using TechMove2.Models;

namespace TechMove2.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Client> Clients => Set<Client>();
        public DbSet<Contract> Contracts => Set<Contract>();
        public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Contract>()
                .HasOne(c => c.Client)
                .WithMany(cl => cl.Contracts)
                .HasForeignKey(c => c.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ServiceRequest>()
                .HasOne(sr => sr.Contract)
                .WithMany(c => c.ServiceRequests)
                .HasForeignKey(sr => sr.ContractId)
                .OnDelete(DeleteBehavior.Cascade);

            // Seed data
            builder.Entity<Client>().HasData(
                new Client { Id = 1, Name = "Acme Corporation", ContactDetails = "john@acme.com | +1-555-0101", Region = "North America" },
                new Client { Id = 2, Name = "GlobalTech Ltd", ContactDetails = "info@globaltech.eu | +44-20-7946-0958", Region = "Europe" },
                new Client { Id = 3, Name = "SunTech Africa", ContactDetails = "support@suntech.co.za | +27-11-555-0199", Region = "Africa" }
            );
        }
    }
}
