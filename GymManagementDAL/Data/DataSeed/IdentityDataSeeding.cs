using GymManagementDAL.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace GymManagementDAL.Data.DataSeed
{
    public static class IdentityDataSeeding
    {
        public static async Task SeedAsync(RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager, ILogger logger, CancellationToken ct = default)
        {
            foreach (var role in new[] { "SuperAdmin", "Admin" })
            {
                ct.ThrowIfCancellationRequested();
                if (!await roleManager.RoleExistsAsync(role))
                    EnsureSuccess(await roleManager.CreateAsync(new IdentityRole(role)), $"create role {role}");
            }

            await EnsureUserAsync(new ApplicationUser()
					{
						FirstName = "Aliaa",
						LastName = "Tarek",
						UserName = "AliaaTarek",
						Email = "mohamedismail2172005@gmail.com",
                        PasswordHash = "AQAAAAIAAYagAAAAEC36SNFPmC3ZqjqJzkqmBQew48SuGvl2vg6Jk51CGb4qqTj+Alp9QSDdZDYgmeXGYg==",
						PhoneNumber = "01123652635"
					}, "SuperAdmin", null);
            await EnsureUserAsync(new ApplicationUser()
					{
						FirstName = "Omar",
						LastName = "Mohamed",
						UserName = "OmarMohamed",
						Email = "OmarMohamed@gmail.com",
						PhoneNumber = "01232589652"
					}, "Admin", "P@ssw0rd");

            async Task EnsureUserAsync(ApplicationUser seed, string role, string? password)
            {
                ct.ThrowIfCancellationRequested();
                var user = await userManager.FindByNameAsync(seed.UserName!);
                if (user is null)
                {
                    var created = password is null
                        ? await userManager.CreateAsync(seed)
                        : await userManager.CreateAsync(seed, password);
                    EnsureSuccess(created, $"create user {seed.UserName}");
                    user = seed;
                }
                if (!await userManager.IsInRoleAsync(user, role))
                    EnsureSuccess(await userManager.AddToRoleAsync(user, role), $"assign role {role} to {user.UserName}");
            }

            void EnsureSuccess(IdentityResult result, string operation)
            {
                if (result.Succeeded) return;
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                logger.LogError("Identity seed failed to {Operation}: {Errors}", operation, errors);
                throw new InvalidOperationException($"Identity seed failed to {operation}: {errors}");
            }
        }
    }
}
