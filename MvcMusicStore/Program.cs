using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MvcMusicStore.Models;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Services
// ---------------------------------------------------------------------------

// MVC controllers + views (replaces FilterConfig.RegisterGlobalFilters)
builder.Services.AddControllersWithViews(options =>
{
    // HandleErrorAttribute is the default in ASP.NET Core MVC (model-state
    // validation + exception filters are built-in), so no explicit registration
    // is needed. Custom filters can be added here if required.
});

// EF Core DbContext registrations
builder.Services.AddDbContext<MusicStoreEntities>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("MusicStoreEntities")));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ASP.NET Core Identity (replaces SimpleMembership / WebMatrix.WebData)
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireDigit = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Cookie authentication configuration (replaces Forms auth from web.config)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/LogOff";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(2880);
    options.SlidingExpiration = true;
});

// Session support (if needed by ShoppingCart)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();

// HttpContext accessor for components that need HttpContext (e.g. ShoppingCart)
builder.Services.AddHttpContextAccessor();

// ---------------------------------------------------------------------------
// Authentication (replaces AuthConfig.RegisterAuth / DotNetOpenAuth)
// OAuth providers are commented out — uncomment and supply credentials to enable.
// ---------------------------------------------------------------------------
// builder.Services.AddAuthentication()
//     .AddMicrosoftAccount(options => { options.ClientId = ""; options.ClientSecret = ""; })
//     .AddTwitter(options => { options.ConsumerKey = ""; options.ConsumerSecret = ""; })
//     .AddFacebook(options => { options.AppId = ""; options.AppSecret = ""; })
//     .AddGoogle(options => { options.ClientId = ""; options.ClientSecret = ""; });

var app = builder.Build();

// ---------------------------------------------------------------------------
// Middleware pipeline
// ---------------------------------------------------------------------------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

// ---------------------------------------------------------------------------
// Endpoints (replaces RouteConfig.RegisterRoutes + WebApiConfig.Register)
// ---------------------------------------------------------------------------

// Web API conventional route (api/{controller}/{id?})
app.MapControllerRoute(
    name: "DefaultApi",
    pattern: "api/{controller}/{id?}");

// Default MVC route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// ---------------------------------------------------------------------------
// Seed admin user on first run (replaces AppConfig.Configure / CreateAdminUser)
// ---------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var configuration = services.GetRequiredService<IConfiguration>();

        var adminUsername = configuration["DefaultAdminUsername"] ?? "Administrator";
        var adminPassword = configuration["DefaultAdminPassword"] ?? "changeme";
        const string adminRole = "Administrator";

        if (!await roleManager.RoleExistsAsync(adminRole))
        {
            await roleManager.CreateAsync(new IdentityRole(adminRole));
        }

        var adminUser = await userManager.FindByNameAsync(adminUsername);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser { UserName = adminUsername };
            await userManager.CreateAsync(adminUser, adminPassword);
            await userManager.AddToRoleAsync(adminUser, adminRole);
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while seeding the admin user.");
    }
}

app.Run();
