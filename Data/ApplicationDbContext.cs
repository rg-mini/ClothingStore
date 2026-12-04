using ClothingStore.Models;
using ClothingStore.Models.Dashboard;
using ClothingStore.Models.Sales;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Data
{
    // Inherits from IdentityDbContext so Identity's tables (Users, Roles, Claims)
    // are created alongside your own tables in the same migration.
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options) { }

        public DbSet<Product> Products { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<ProductVariant> ProductVariants { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<Wishlist> Wishlists { get; set; }

        public DbSet<DashboardSettings> DashboardSettings { get; set; }
        public DbSet<Banner> Banners { get; set; }
        public DbSet<GenderSection> GenderSections { get; set; }
        public DbSet<CategoryShowcaseItem> CategoryShowcaseItems { get; set; }
        public DbSet<SaleCampaign> SaleCampaigns { get; set; }
        public DbSet<SaleCampaignProduct> SaleCampaignProducts { get; set; }
        public DbSet<SizeMaster> SizeMasters { get; set; }
        public DbSet<ColorMaster> ColorMasters { get; set; }
        public DbSet<ProductImage> ProductImages { get; set; }
        public DbSet<PatternMaster> PatternMasters { get; set; }
        public DbSet<FabricMaster> FabricMasters { get; set; }
        public DbSet<FitMaster> FitMasters { get; set; }
        public DbSet<StyleMaster> StyleMasters { get; set; }
        public DbSet<Payment> Payments { get; set; }
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder); // required — sets up Identity's own tables

            builder.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict); // don't let deleting a category nuke products

            builder.Entity<Order>()
                .HasMany(o => o.OrderItems)
                .WithOne(oi => oi.Order)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<Wishlist>()
                .HasIndex(w => new { w.UserId, w.ProductId })
                .IsUnique();

            builder.Entity<GenderSection>()
                .HasOne(g => g.Category)
                .WithMany()
                .HasForeignKey(g => g.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<CategoryShowcaseItem>()
                .HasOne(c => c.Category)
                .WithMany()
                .HasForeignKey(c => c.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<SaleCampaign>()
                .HasOne(c => c.Category)
                .WithMany()
                .HasForeignKey(c => c.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<SaleCampaignProduct>()
                .HasOne(sp => sp.SaleCampaign)
                .WithMany(c => c.SelectedProducts)
                .HasForeignKey(sp => sp.SaleCampaignId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<SaleCampaignProduct>()
                .HasOne(sp => sp.Product)
                .WithMany()
                .HasForeignKey(sp => sp.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<SaleCampaignProduct>()
                .HasIndex(sp => new { sp.SaleCampaignId, sp.ProductId })
                .IsUnique();

            builder.Entity<Category>()
                .HasOne(c => c.ParentCategory)
                .WithMany(c => c.Children)
                .HasForeignKey(c => c.ParentCategoryId)
                .OnDelete(DeleteBehavior.Restrict); // avoid multiple cascade paths

            builder.Entity<Product>()
                .Property(p => p.TargetAudience)
                .HasDefaultValue(TargetAudience.Unisex)
                .HasSentinel((TargetAudience)0);

            builder.Entity<Product>()
                .HasIndex(p => new { p.TargetAudience, p.CategoryId });
            builder.Entity<SizeMaster>()
                .HasIndex(s => s.Name)
                .IsUnique();

            builder.Entity<ColorMaster>()
                .HasIndex(c => c.Name)
                .IsUnique();

            builder.Entity<ProductVariant>()
                .HasOne(v => v.SizeMaster)
                .WithMany()
                .HasForeignKey(v => v.SizeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProductVariant>()
                .HasOne(v => v.ColorMaster)
                .WithMany()
                .HasForeignKey(v => v.ColorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProductVariant>()
                .HasIndex(v => v.Sku)
                .IsUnique()
                .HasFilter("[Sku] IS NOT NULL");

            builder.Entity<ProductVariant>()
                .HasIndex(v => new { v.ProductId, v.SizeId, v.ColorId })
                .IsUnique()
                .HasFilter(null);

            builder.Entity<CartItem>()
                .HasOne(c => c.Variant)
                .WithMany()
                .HasForeignKey(c => c.VariantId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProductImage>()
                .HasOne(i => i.Product)
                .WithMany(p => p.Images)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ProductImage>()
                .HasIndex(i => new { i.ProductId, i.DisplayOrder });

            builder.Entity<OrderItem>()
                .HasOne(oi => oi.Product)
                .WithMany()
                .HasForeignKey(oi => oi.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            //-----------------------------------
            // PatternMaster
            builder.Entity<PatternMaster>()
                .HasIndex(p => p.Name)
                .IsUnique();

            builder.Entity<Product>()
                .HasOne(p => p.Pattern)
                .WithMany()
                .HasForeignKey(p => p.PatternId)
                .OnDelete(DeleteBehavior.Restrict);


            // FabricMaster
            builder.Entity<FabricMaster>()
                .HasIndex(f => f.Name)
                .IsUnique();

            builder.Entity<Product>()
                .HasOne(p => p.Fabric)
                .WithMany()
                .HasForeignKey(p => p.FabricId)
                .OnDelete(DeleteBehavior.Restrict);


            // FitMaster
            builder.Entity<FitMaster>()
                .HasIndex(f => f.Name)
                .IsUnique();

            builder.Entity<Product>()
                .HasOne(p => p.Fit)
                .WithMany()
                .HasForeignKey(p => p.FitId)
                .OnDelete(DeleteBehavior.Restrict);


            // StyleMaster
            builder.Entity<StyleMaster>()
                .HasIndex(s => s.Name)
                .IsUnique();

            builder.Entity<Product>()
                .HasOne(p => p.Style)
                .WithMany()
                .HasForeignKey(p => p.StyleId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Order>().Property(o => o.PaymentMethod).HasDefaultValue(PaymentMethod.CashOnDelivery).HasSentinel((PaymentMethod)0);
            builder.Entity<Order>().Property(o => o.PaymentStatus).HasDefaultValue(PaymentStatus.Pending).HasSentinel((PaymentStatus)0);

            builder.Entity<Payment>().HasOne(p => p.Order).WithMany(o => o.Payments).HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Payment>().Property(p => p.Amount).HasColumnType("decimal(18,2)");
            builder.Entity<Payment>().HasIndex(p => p.RazorpayOrderId).IsUnique();
            builder.Entity<Payment>().HasIndex(p => p.RazorpayPaymentId).IsUnique().HasFilter("[RazorpayPaymentId] IS NOT NULL");
        }


    }
}