using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using GymManagementBLL.Services.Classes;
using GymManagementBLL.Services.AttachmentService;
using GymManagementBLL.ViewModels.MemberViewModel;
using GymManagementBLL.ViewModels.PlanViewModels;
using GymManagementBLL.ViewModels.SessionViewModels;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Data.DataSeed;
using GymManagementDAL.Repositories.Classes;
using GymManagementDAL.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using AutoMapper;

public class ReviewProxy<T> : DispatchProxy where T:class
{
    public Func<MethodInfo,object?[]?,object?> Handler = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Handler(m!,args);
}
public class ReviewUnit : IUnitOfWork
{
    public Dictionary<Type,object> Repos = new();
    public int Saves=1;
    public ISessionRepository SessionRepository { get; set; } = null!;
    public IMembershipRepository MembershipRepository { get; set; } = null!;
    public IBookingRepository BookingRepository { get; set; } = null!;
    public IGenericRepository<TEntity> GetRepository<TEntity>() where TEntity:BaseEntity => (IGenericRepository<TEntity>)Repos[typeof(TEntity)];
    public Task<int> SaveChangesAsync(CancellationToken ct=default)=>Task.FromResult(Saves);
}
public class RejectSeedUser : IUserValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
        => Task.FromResult(IdentityResult.Failed(new IdentityError { Description="Rejected in test" }));
}
public class RejectRoleAssignmentManager : UserManager<ApplicationUser>
{
    public RejectRoleAssignmentManager(IUserStore<ApplicationUser> store, IOptions<IdentityOptions> options, IPasswordHasher<ApplicationUser> hasher,
        IEnumerable<IUserValidator<ApplicationUser>> validators,IEnumerable<IPasswordValidator<ApplicationUser>> passwords,
        ILookupNormalizer normalizer,IdentityErrorDescriber errors,IServiceProvider services,ILogger<UserManager<ApplicationUser>> logger)
        : base(store,options,hasher,validators,passwords,normalizer,errors,services,logger) { }
    public override Task<IdentityResult> AddToRoleAsync(ApplicationUser user,string role)
        => Task.FromResult(IdentityResult.Failed(new IdentityError { Description="Role assignment rejected in test" }));
}
[Route("review-csrf")]
public class ReviewCsrfController : Controller
{
    [HttpGet]
    public IActionResult Token([FromServices] IAntiforgery antiforgery) => Content(antiforgery.GetAndStoreTokens(HttpContext).RequestToken!);
    [HttpPost]
    public IActionResult Submit() => NoContent();
}
public static class ReviewTests
{
    public static byte[] ValidJpeg = Array.Empty<byte>();
    static readonly List<string> Passed=new();
    static readonly List<string> Failed=new();
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
    static T Stub<T>(Func<MethodInfo,object?[]?,object?> f) where T:class {var p=DispatchProxy.Create<T,ReviewProxy<T>>();((ReviewProxy<T>)(object)p).Handler=f;return p;}
    static IMapper Mapper(object? destination=null)=>Stub<IMapper>((m,a)=>m.Name=="Map"?(a!.Length>1?a[1]:destination):throw new Exception("Unexpected mapper call"));
    static IGenericRepository<T> Repo<T>(T? entity=null) where T:BaseEntity => Stub<IGenericRepository<T>>((m,a)=>m.Name switch
    {
        "GetByIdAsync"=>Task.FromResult(entity),
        "FirstOrDefaultAsync"=>Task.FromResult(entity is not null && ((Expression<Func<T,bool>>)a![0]!).Compile()(entity)?entity:null),
        "AnyAsync"=>Task.FromResult(false),
        "Update"=>null,
        "Delete"=>null,
        _=>throw new Exception("Unexpected repository call "+m.Name)
    });
    static IUnitOfWork Unit(Dictionary<Type,object> repos,int saves=1,ISessionRepository? sessions=null)=>new ReviewUnit
    {
        Repos=repos,Saves=saves,SessionRepository=sessions!,
        MembershipRepository=Stub<IMembershipRepository>((m,a)=>m.Name=="AnyAsync"?Task.FromResult(false):throw new Exception(m.Name))
    };
    static UnitOfWork ActualUnit(GymDbContext db) => new(db,new MembershipRepository(db),new SessionRepository(db),new BookingRepository(db));
    static MemberEntity MemberFixture(int number) => new()
    {
        Name=$"Member {number}",Email=$"member{number}@example.com",Phone=$"010{number:D8}",Photo="fixture.jpg",
        Address=new Address{BuildingNumber=1,Street="Review",City="Cairo"},DateOfBirth=new DateOnly(2000,1,1),
        HealthRecord=new HealthRecordEntity{Height=175,Weight=70,BloodType="O+"}
    };
    static GymDbContext Db()=>new(new DbContextOptionsBuilder<GymDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static ServiceProvider IdentityServices(bool rejectRoleAssignment=false)
    {
        var s=new ServiceCollection();s.AddLogging();s.AddDbContext<GymDbContext>(o=>o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        s.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<GymDbContext>();
        if(rejectRoleAssignment)s.AddScoped<UserManager<ApplicationUser>,RejectRoleAssignmentManager>();
        return s.BuildServiceProvider();
    }
    static async Task Check(string name,Func<Task> test){Console.WriteLine("RUN: "+name);try{await test();Passed.Add(name);}catch(Exception ex){Failed.Add(name+": "+ex.ToString());}}
    public static async Task<string> Run()
    {
        await Check("Sessions list uses one batch count for multiple rows",async()=>{
            int batch=0,perRow=0;var source=new[]{new SessionEntity{Id=1},new SessionEntity{Id=2},new SessionEntity{Id=3}};
            var models=new[]{new SessionViewModel{Id=1,Capacity=10},new SessionViewModel{Id=2,Capacity=4},new SessionViewModel{Id=3,Capacity=7}};
            var sessionRepo=Stub<ISessionRepository>((m,a)=>m.Name switch {
                "GetAllSessionsWithTrainerAndCategoryAsync"=>Task.FromResult<IEnumerable<SessionEntity>>(source),
                "GetBookedSlotCountsAsync"=>Batch(),
                "GetCountOfBookedSlotsAsync"=>PerRow(),
                _=>throw new Exception(m.Name)});
            Task<Dictionary<int,int>> Batch(){batch++;return Task.FromResult(new Dictionary<int,int>{{1,2},{3,1}});}
            Task<int> PerRow(){perRow++;throw new Exception("N+1 count executed");}
            var service=new SessionService(Unit(new(),sessions:sessionRepo),Mapper(models));
            var result=(await service.GetAllSessionsAsync())!.ToArray();
            Assert(batch==1&&perRow==0,"Booking counts were not batched");Assert(result.Select(x=>x.AvailableSlots).SequenceEqual(new[]{8,4,6}),"Incorrect available seats");
        });
        await Check("Batch booking counts include only requested sessions",async()=>{
            using var db=Db();db.Bookings.AddRange(new BookingEntity{SessionId=1,MemberId=1},new BookingEntity{SessionId=1,MemberId=2},new BookingEntity{SessionId=2,MemberId=3});await db.SaveChangesAsync();
            var counts=await new SessionRepository(db).GetBookedSlotCountsAsync(new[]{1,1,3});Assert(counts.Count==1&&counts[1]==2&&counts.GetValueOrDefault(3)==0,"Wrong grouped counts");
        });
        await Check("Health edit updates only the requested member record",async()=>{
            var record=new HealthRecordEntity{Id=7,MemberId=42,Height=160,Weight=60,BloodType="A+"};
            var service=new MemberService(Unit(new(){{typeof(HealthRecordEntity),Repo(record)}}),Mapper(),null!);
            var ok=await service.UpdateMemberHealthRecordAsync(42,new(){Height=175,Weight=72,BloodType="O+",Note="Updated"});
            Assert(ok.Success&&record.Height==175&&record.Weight==72&&record.BloodType=="O+"&&record.Note=="Updated"&&record.MemberId==42,"Record not updated correctly");
            Assert(!(await service.UpdateMemberHealthRecordAsync(99,new(){Height=175,Weight=72,BloodType="O+"})).Success,"Wrong member record edited");
            Assert(!(await service.UpdateMemberHealthRecordAsync(42,new(){Height=0,Weight=72,BloodType="O+"})).Success,"Invalid height accepted");
        });
        await Check("Health, trainer delete and plan update reject failed saves",async()=>{
            var health=new MemberService(Unit(new(){{typeof(HealthRecordEntity),Repo(new HealthRecordEntity{MemberId=42})}},0),Mapper(),null!);
            Assert(!(await health.UpdateMemberHealthRecordAsync(42,new(){Height=175,Weight=72,BloodType="O+"})).Success,"Health save failure reported success");
            foreach(var saves in new[]{0,1}){
                var trainer=new TrainerService(Unit(new(){{typeof(TrainerEntity),Repo(new TrainerEntity{Id=1})},{typeof(SessionEntity),Repo<SessionEntity>()}},saves),Mapper());
                Assert((await trainer.RemoveTrainerAsync(1)).Success==(saves>0),"Wrong trainer save result");
                var plan=new PlanService(Unit(new(){{typeof(PlanEntity),Repo(new PlanEntity{Id=1})}},saves),Mapper());
                Assert((await plan.UpdatePlanAsync(1,new(){PlanType=PlanType.Premium})).Success==(saves>0),"Wrong plan save result");
            }
        });
        await Check("Identity seeding repairs partial state and is repeatable",async()=>{
            using var services=IdentityServices();using var scope=services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            Assert((await roles.CreateAsync(new("Admin"))).Succeeded,"Role setup failed");Assert((await users.CreateAsync(new(){UserName="Existing",Email="existing@example.com",FirstName="Existing",LastName="User"})).Succeeded,"User setup failed");
            await IdentityDataSeeding.SeedAsync(roles,users,NullLogger.Instance);var main=await users.FindByNameAsync("AliaaTarek");var admin=await users.FindByNameAsync("OmarMohamed");
            Assert(main is not null&&admin is not null&&await users.IsInRoleAsync(main,"SuperAdmin")&&await users.IsInRoleAsync(admin,"Admin"),"Incorrect seeded roles");
            var hash=main!.PasswordHash;await users.RemoveFromRoleAsync(admin!,"Admin");await IdentityDataSeeding.SeedAsync(roles,users,NullLogger.Instance);await IdentityDataSeeding.SeedAsync(roles,users,NullLogger.Instance);
            Assert(await users.Users.CountAsync()==3&&await roles.Roles.CountAsync()==2,"Seed created duplicate users/roles");Assert(await users.IsInRoleAsync(admin!,"Admin")&&main.PasswordHash==hash,"Role not repaired or password overwritten");
        });
        await Check("Identity creation errors stop seeding",async()=>{
            using var services=IdentityServices();using var scope=services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();users.UserValidators.Add(new RejectSeedUser());
            bool rejected=false;try{await IdentityDataSeeding.SeedAsync(roles,users,NullLogger.Instance);}catch(InvalidOperationException){rejected=true;}
            Assert(rejected&&await users.Users.CountAsync()==0,"Failed user creation was ignored");
        });
        await Check("Identity role assignment errors are not ignored",async()=>{
            using var services=IdentityServices(true);using var scope=services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();bool rejected=false;
            try{await IdentityDataSeeding.SeedAsync(roles,users,NullLogger.Instance);}catch(InvalidOperationException){rejected=true;}
            Assert(rejected&&await users.Users.CountAsync()==1,"Role failure was ignored or seeding continued");
        });
        await Check("Image validation decodes images and rejects renamed/corrupt files",()=>{
            var validate=typeof(AttachmentService).GetMethod("IsValidImage",BindingFlags.NonPublic|BindingFlags.Static)!;
            bool Valid(byte[] b,string e)=>(bool)validate.Invoke(null,new object[]{b,e})!;
            var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            Assert(Valid(png,".png"),"Valid PNG rejected");Assert(Valid(ValidJpeg,".jpg"),"Valid JPEG rejected");
            Assert(!Valid(System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>"),".jpg"),"Renamed text accepted");
            Assert(!Valid(png,".jpg")&&!Valid(ValidJpeg,".png"),"Extension/content mismatch accepted");Assert(!Valid(png[..30],".png"),"Truncated PNG accepted");
            var fake=new byte[40];new byte[]{137,80,78,71,13,10,26,10}.CopyTo(fake,0);new byte[]{0,0,0,0,73,69,78,68,174,66,96,130}.CopyTo(fake,28);Assert(!Valid(fake,".png"),"Fake image header accepted");return Task.CompletedTask;
        });
        await Check("Upload rejects oversized input before touching the filesystem",async()=>{
            var env=Stub<IWebHostEnvironment>((m,a)=>throw new Exception("Filesystem accessed before validation"));var service=new AttachmentService(env,NullLogger<AttachmentService>.Instance);
            using var input=new MemoryStream(new byte[5*1024*1024+1]);Assert(await service.UploadAsync(input,"image.jpg","MembersPictures") is null,"Oversized upload accepted");
        });
        await Check("PlanType validates all supported values and rejects unknown values",()=>{
            foreach(var type in Enum.GetValues<PlanType>()){var vm=new UpdatePlanViewModel{PlanType=type,PlanName="Basic",Description="Valid description",DurationDays=30,Price=300};Assert(Validator.TryValidateObject(vm,new(vm),new List<ValidationResult>(),true),"Known PlanType rejected");}
            var invalid=new UpdatePlanViewModel{PlanType=(PlanType)99,Description="Valid description",DurationDays=30,Price=300};Assert(!Validator.TryValidateObject(invalid,new(invalid),new List<ValidationResult>(),true),"Unknown PlanType accepted");return Task.CompletedTask;
        });
        await Check("PlanType SQL migration is reversible and model matches snapshot",()=>{
            using var db=new GymDbContext(new DbContextOptionsBuilder<GymDbContext>().UseSqlServer("Server=(local);Database=ReviewTest;Trusted_Connection=True;TrustServerCertificate=True").Options);
            var migrator=db.GetService<IMigrator>();var migrations=db.Database.GetMigrations().ToArray();var target=migrations.Last();Assert(target.EndsWith("_AddPlanType"),"Migration not discovered");
            var up=migrator.GenerateScript("20260509140500_InitialCreate",target);var down=migrator.GenerateScript(target,"20260509140500_InitialCreate");
            Assert(up.Contains("[PlanType]")&&up.Contains("UPDATE [Plans]")&&up.Contains("PlanTypeCheck"),"Missing column/backfill/constraint");Assert(down.Contains("DROP COLUMN [PlanType]")&&!down.Contains("DROP TABLE [Plans]"),"Rollback removes existing plan data");Assert(!db.Database.HasPendingModelChanges(),"Snapshot differs from current EF model");return Task.CompletedTask;
        });
        await Check("Subscriptions create, reject duplicates and cancel without losing members",async()=>{
            using var db=Db();var member=MemberFixture(1);var plan=new PlanEntity{Name="Basic Plan",Description="Review plan",DurationDays=30,Price=300,IsActive=true,PlanType=PlanType.Basic};
            db.Members.Add(member);db.Plans.Add(plan);await db.SaveChangesAsync();
            var service=new MembershipService(ActualUnit(db),Mapper());var model=new GymManagementBLL.ViewModels.MembershipViewModels.CreateMemberShipViewModel{MemberId=member.Id,PlanId=plan.Id};
            Assert((await service.CreateMembershipAsync(model)).Success,"Subscription creation failed");var saved=await db.Memberships.SingleAsync();
            Assert(saved.MemberId==member.Id&&saved.PlanId==plan.Id&&Math.Abs((saved.EndDate-DateTime.Now.AddDays(30)).TotalMinutes)<1,"Subscription dates/relations incorrect");
            Assert(!(await service.CreateMembershipAsync(model)).Success&&await db.Memberships.CountAsync()==1,"Duplicate active subscription accepted");
            Assert((await service.DeleteActiveMembershipAsync(member.Id)).Success&&await db.Memberships.CountAsync()==0&&await db.Members.CountAsync()==1,"Cancellation removed member or left subscription");
            plan.IsActive=false;await db.SaveChangesAsync();Assert(!(await service.CreateMembershipAsync(model)).Success,"Inactive plan accepted");
        });
        await Check("Bookings enforce memberships, capacity, duplicate prevention and cancellation",async()=>{
            using var db=Db();var members=new[]{MemberFixture(1),MemberFixture(2),MemberFixture(3)};var plan=new PlanEntity{Name="Basic Plan",Description="Review plan",DurationDays=30,Price=300,IsActive=true,PlanType=PlanType.Basic};
            var session=new SessionEntity{Description="Review session",Capacity=1,StartDate=DateTime.Now.AddDays(1),EndDate=DateTime.Now.AddDays(1).AddHours(1),
                Trainer=new TrainerEntity{Name="Coach",Email="coach@example.com",Phone="01100000001",Address=new Address{Street="Review",City="Cairo"}},Category=new CategoryEntity{CategoryName="GeneralFitness"}};
            db.Members.AddRange(members);db.Plans.Add(plan);db.Sessions.Add(session);await db.SaveChangesAsync();
            db.Memberships.AddRange(members.Take(2).Select(m=>new MembershipEntity{MemberId=m.Id,PlanId=plan.Id,EndDate=DateTime.Now.AddDays(30)}));await db.SaveChangesAsync();
            var service=new BookingService(ActualUnit(db),Mapper());var first=new GymManagementBLL.ViewModels.BookingViewModels.CreateBookingViewModel{MemberId=members[0].Id,SessionId=session.Id};
            Assert((await service.CreateNewBookingAsync(first)).Success,"Booking creation failed");Assert(!(await service.CreateNewBookingAsync(first)).Success,"Duplicate booking accepted");
            Assert(!(await service.CreateNewBookingAsync(new(){MemberId=members[2].Id,SessionId=session.Id})).Success,"Booking without active subscription accepted");
            Assert(!(await service.CreateNewBookingAsync(new(){MemberId=members[1].Id,SessionId=session.Id})).Success,"Full session accepted another booking");
            Assert((await service.CancelBookingAsync(first.MemberId,first.SessionId)).Success&&await db.Bookings.CountAsync()==0,"Future cancellation failed");
            Assert((await service.CreateNewBookingAsync(first)).Success,"Rebooking after cancellation failed");session.StartDate=DateTime.Now.AddHours(-1);session.EndDate=DateTime.Now.AddHours(1);await db.SaveChangesAsync();
            Assert((await service.MarkAttendedAsync(first.MemberId,first.SessionId)).Success&&(await db.Bookings.SingleAsync()).IsAttended,"Attendance was not saved");
            Assert(!(await service.CancelBookingAsync(first.MemberId,first.SessionId)).Success,"Cancellation after start accepted");
            Assert(!(await service.CreateNewBookingAsync(new(){MemberId=members[1].Id,SessionId=session.Id})).Success,"Booking after start accepted");
        });
        await Check("Booking session list preserves the batch-count optimization",async()=>{
            int batches=0;var source=new[]{new SessionEntity{Id=1},new SessionEntity{Id=2}};var models=new[]{new SessionViewModel{Id=1,Capacity=10},new SessionViewModel{Id=2,Capacity=4}};
            var sessions=Stub<ISessionRepository>((m,a)=>m.Name switch {
                "GetAllSessionsWithTrainerAndCategoryAsync"=>Task.FromResult<IEnumerable<SessionEntity>>(source),
                "GetBookedSlotCountsAsync"=>Batch(),
                "GetCountOfBookedSlotsAsync"=>throw new Exception("N+1 query reintroduced"),
                _=>throw new Exception(m.Name)});
            Task<Dictionary<int,int>> Batch(){batches++;return Task.FromResult(new Dictionary<int,int>{{1,2}});}
            var result=(await new BookingService(Unit(new(),sessions:sessions),Mapper(models)).GetAllSessionsAsync()).ToArray();
            Assert(batches==1&&result.Select(s=>s.AvailableSlots).SequenceEqual(new[]{8,4}),"Booking list count query/results incorrect");
        });
        await Check("POST requires a valid anti-forgery token over HTTP",async()=>{
            var builder=WebApplication.CreateBuilder(new WebApplicationOptions{ApplicationName=typeof(ReviewCsrfController).Assembly.GetName().Name,EnvironmentName="Development"});builder.Logging.ClearProviders();builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();builder.Services.AddControllersWithViews(o=>o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute())).AddApplicationPart(typeof(ReviewCsrfController).Assembly);
            await using var app=builder.Build();app.MapControllers();await app.StartAsync();
            try{var url=app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();using var client=new HttpClient(new HttpClientHandler{CookieContainer=new CookieContainer()}){BaseAddress=new Uri(url)};
                var token=await client.GetStringAsync("/review-csrf");var missing=await client.PostAsync("/review-csrf",new StringContent(""));Assert(missing.StatusCode==HttpStatusCode.BadRequest,"Missing token accepted");
                var request=new HttpRequestMessage(HttpMethod.Post,"/review-csrf"){Content=new StringContent("")};request.Headers.Add("RequestVerificationToken",token);var ok=await client.SendAsync(request);Assert(ok.StatusCode==HttpStatusCode.NoContent,"Valid token rejected");
                var invalid=new HttpRequestMessage(HttpMethod.Post,"/review-csrf"){Content=new StringContent("")};invalid.Headers.Add("RequestVerificationToken","invalid");Assert((await client.SendAsync(invalid)).StatusCode==HttpStatusCode.BadRequest,"Invalid token accepted");
            }finally{await app.StopAsync();}
        });
        return System.Text.Json.JsonSerializer.Serialize(new{Passed,Failed});
    }
}
