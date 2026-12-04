using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ClothingStore.Services.Payments;
namespace ClothingStore
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews();

            builder.Services.Configure<ClothingStore.Models.Pagination.PaginationOptions>(
                builder.Configuration.GetSection(ClothingStore.Models.Pagination.PaginationOptions.SectionName));
            builder.Services.AddScoped<ClothingStore.Services.Pagination.IPaginationService, ClothingStore.Services.Pagination.PaginationService>();

            builder.Services.AddScoped<ClothingStore.Services.IPricingService, ClothingStore.Services.PricingService>();

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
            builder.Services.Configure<ClothingStore.Models.EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
            builder.Services.AddScoped<ClothingStore.Services.IRazorViewRenderer, ClothingStore.Services.RazorViewRenderer>();
            builder.Services.AddScoped<ISimilarProductService, SimilarProductService>();
            builder.Services.AddScoped<ClothingStore.Services.IEmailSender, ClothingStore.Services.EmailSender>();
            builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
            })
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/AccessDenied";
            });
            //-------------------------------- Payment -------------------------
            builder.Services.Configure<RazorpaySettings>(builder.Configuration.GetSection("Razorpay"));
            builder.Services.AddHttpClient<IRazorpayGateway, RazorpayGateway>(c =>
            {
                c.BaseAddress = new Uri("https://api.razorpay.com/v1/");
                c.Timeout = TimeSpan.FromSeconds(15);
            });
            builder.Services.AddScoped<OrderPaymentService>();
            builder.Services.AddHostedService<PendingPaymentCleanupService>();
            //-------------------------------- Payment -------------------------
            var app = builder.Build();

            // Seed roles + admin user on startup
            using (var scope = app.Services.CreateScope())
            {
                await DbSeeder.SeedRolesAndAdminAsync(scope.ServiceProvider);
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthentication(); // must come before UseAuthorization
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapControllerRoute(
                name: "areas",
                pattern: "{area:exists}/{controller=Products}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }
}