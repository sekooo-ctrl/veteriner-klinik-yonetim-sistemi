
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.Data
{
    public class ApplicationDbContext
        : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options
        ) : base(options)
        {
        }

        public DbSet<EvcilHayvan> EvcilHayvanlar { get; set; }
        public DbSet<Veteriner> Veterinerler { get; set; }
        public DbSet<Hizmet> Hizmetler { get; set; }
        public DbSet<AsiKaydi> AsiKayitlari { get; set; }
        public DbSet<Randevu> Randevular { get; set; }
        public DbSet<VeterinerMusaitlik> VeterinerMusaitlikleri { get; set; }
        public DbSet<KlinikCalismaSaati> KlinikCalismaSaatleri { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Veteriner - Hizmet çoka çok ara tablosu
            builder.Entity<Veteriner>()
                .HasMany(v => v.Hizmetler)
                .WithMany(h => h.Veterinerler)
                .UsingEntity(j => j.ToTable("VeterinerHizmetleri"));

            // Veteriner silinirse çalışma saatleri de silinsin
            builder.Entity<VeterinerMusaitlik>()
                .HasOne(m => m.Veteriner)
                .WithMany(v => v.Musaitlikler)
                .HasForeignKey(m => m.VeterinerId)
                .OnDelete(DeleteBehavior.Cascade);

            // Klinik saatlerinde her gün için tek kayıt olabilir
            builder.Entity<KlinikCalismaSaati>()
                .HasIndex(k => k.Gun)
                .IsUnique();
        }
    }
}
