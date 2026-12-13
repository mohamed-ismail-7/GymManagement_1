using GymManagementBLL;
using GymManagementBLL.Services.AttachmentService;
using GymManagementBLL.Services.Classes;
using GymManagementBLL.Services.Interfaces;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Data.DataSeed;
using GymManagementDAL.Entities;
using GymManagementDAL.Repositories.Classes;
using GymManagementDAL.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace GymManagementPL
{
	public class Program
	{
		public static async Task Main(string[] args)
		{
			var builder = WebApplication.CreateBuilder(args);

			// Add services to the container.
			builder.Services.AddControllersWithViews(options =>
                options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

			// Assignment 2
			builder.Services.AddDbContext<GymDbContext>(options =>
			{
				options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
			});

            #region Repositories + UoW

            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
			builder.Services.AddScoped<IMembershipRepository, MembershipRepository>();
			builder.Services.AddScoped<ISessionRepository, SessionRepository>();
			builder.Services.AddScoped<IBookingRepository, BookingRepository>();

            #endregion
            // End of Assignment 2

            #region Domain services


			builder.Services.AddScoped<IPlanService, PlanService>();

            // Assignment 3
            builder.Services.AddScoped<IMemberService, MemberService>();
			builder.Services.AddScoped<ITrainerService, TrainerService>();
			builder.Services.AddScoped<IAttachmentService, AttachmentService>();
            // End of Assignment 3

            // Assignment 4
			builder.Services.AddScoped<ISessionService, SessionService>();
            // End of Assignment 4

            // Assignment 5
			builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
            // End of Assignment 5

            // Assignment 6
			builder.Services.AddScoped<IMembershipService, MembershipService>();
            // End of Assignment 6

            // Assignment 7
			builder.Services.AddScoped<IBookingService, BookingService>();
            // End of Assignment 7


			#endregion

			builder.Services.AddAutoMapper(M => M.AddProfile(new MappingProfile()));

			builder.Services.AddIdentity<ApplicationUser, IdentityRole>(Config =>
			{
				//Config.Password.RequiredLength = 6;
				//Config.Password.RequireLowercase = true;
				//Config.Password.RequireUppercase = true;
				Config.User.RequireUniqueEmail = true;
                Config.Lockout.MaxFailedAccessAttempts = 5;
                Config.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(2);

            }).AddEntityFrameworkStores<GymDbContext>();

			builder.Services.ConfigureApplicationCookie(options =>
			{
				// redirect unauthenticated users (401)
				options.LoginPath = "/Account/Login";
				// redirect forbidden users (403)
				options.AccessDeniedPath = "/Account/AccessDenied";
			});// Default Paths


			var app = builder.Build();

			await app.MigrateAndSeedAsync();

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
			{
				app.UseExceptionHandler("/Home/Error");
				app.UseHsts();
			}

			app.UseHttpsRedirection();

            app.MapStaticAssets();

            app.UseRouting();
			app.UseAuthentication();
			app.UseAuthorization();
			app.MapStaticAssets();
			app.MapControllerRoute(
				name: "default",
				pattern: "{controller=Account}/{action=Login}/{id?}");
		 await	app.RunAsync();
		}
	}
}
