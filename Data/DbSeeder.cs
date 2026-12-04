using ClothingStore.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAndAdminAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var config = services.GetRequiredService<IConfiguration>();
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

            string[] roles = { "Admin", "Customer" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }

            // Credentials come from configuration (user secrets in development, environment variables in production).
            string adminEmail = config["SeedAdmin:Email"] ?? "admin@clothingstore.com";
            string? adminPassword = config["SeedAdmin:Password"];      // used only when the admin does not exist yet
            string? newPassword = config["SeedAdmin:NewPassword"];     // one-time reset for an existing admin

            var admin = await userManager.FindByEmailAsync(adminEmail);

            if (admin is null)
            {
                if (string.IsNullOrWhiteSpace(adminPassword))
                {
                    logger.LogWarning("No admin account exists and SeedAdmin:Password is not set, so none was created.");
                }
                else
                {
                    admin = new ApplicationUser
                    {
                        UserName = adminEmail,
                        Email = adminEmail,
                        FullName = "Site Admin",
                        EmailConfirmed = true
                    };

                    var created = await userManager.CreateAsync(admin, adminPassword);
                    if (created.Succeeded)
                        await userManager.AddToRoleAsync(admin, "Admin");
                    else
                        logger.LogError("Could not create the admin account: {Errors}",
                            string.Join("; ", created.Errors.Select(e => e.Description)));
                }
            }
            else if (!string.IsNullOrWhiteSpace(newPassword))
            {
                // One-time reset. Remove the SeedAdmin:NewPassword secret afterwards,
                // otherwise the password is reset again on every startup.
                var token = await userManager.GeneratePasswordResetTokenAsync(admin);
                var reset = await userManager.ResetPasswordAsync(admin, token, newPassword);

                if (reset.Succeeded)
                    logger.LogWarning("Admin password was reset from SeedAdmin:NewPassword. Remove that secret now.");
                else
                    logger.LogError("Could not reset the admin password: {Errors}",
                        string.Join("; ", reset.Errors.Select(e => e.Description)));
            }

            // Ensure exactly one DashboardSettings row exists
            var dbContext = services.GetRequiredService<ApplicationDbContext>();
            if (!await dbContext.DashboardSettings.AnyAsync())
            {
                dbContext.DashboardSettings.Add(new Models.Dashboard.DashboardSettings());
                await dbContext.SaveChangesAsync();
            }
        }
    }
}