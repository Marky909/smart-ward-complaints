using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FluentUI.AspNetCore.Components;
using Npgsql;
using SmartWard.Components;
using SmartWard.Data;
using SmartWard.Models;
using SmartWard.Services;

var builder = WebApplication.CreateBuilder(args);

static string NormalizePostgresConnectionString(string raw)
{
    var trimmed = raw.Trim();
    NpgsqlConnectionStringBuilder csb;

    if (trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) ||
        trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
    {
        var uri = new Uri(trimmed);
        var userInfo = uri.UserInfo.Split(':', 2);
        csb = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "postgres",
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "",
            SslMode = SslMode.Require
        };
        if (string.IsNullOrWhiteSpace(csb.Database))
            csb.Database = "postgres";
    }
    else
    {
        csb = new NpgsqlConnectionStringBuilder(trimmed);
    }

    // Keep pool tight for Supabase Free tier (Session mode max pool_size = 15 across all instances)
    // and prune idle connections quickly so slots are freed for other requests/containers.
    csb.Pooling = true;
    csb.MinPoolSize = 0;
    if (csb.MaxPoolSize > 4 || csb.MaxPoolSize <= 0)
        csb.MaxPoolSize = 3;
    csb.ConnectionIdleLifetime = 5;
    csb.ConnectionPruningInterval = 3;
    csb.Timeout = 25;

    // Supabase Transaction Pooler (port 6543) compatibility
    if (csb.Port == 6543)
    {
        csb.NoResetOnClose = true;
        csb.Enlist = false;
        csb.MaxAutoPrepare = 0;
    }

    return csb.ConnectionString;
}

var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var isDbConfigured = !string.IsNullOrWhiteSpace(rawConnectionString);
var connectionString = isDbConfigured
    ? NormalizePostgresConnectionString(rawConnectionString!)
    : "Host=localhost;Database=smartward_unconfigured;Username=postgres;Password=unconfigured";
if (!isDbConfigured)
{
    Console.WriteLine("WARNING: ConnectionStrings:DefaultConnection is not configured yet. Set it via `dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"...\"`.");
}

builder.Services.AddSingleton(new DatabaseStatus(isDbConfigured));
builder.Services.AddMemoryCache();

// Persist DataProtection keys in Supabase PostgreSQL so login cookies survive Vercel cold starts/restarts.
builder.Services.AddDataProtection()
    .SetApplicationName("SmartWard");
if (isDbConfigured)
{
    builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
        new ConfigurePostgresDataProtectionOptions(
            connectionString,
            sp.GetRequiredService<ILogger<PostgresXmlRepository>>()));
}

builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.EnableRetryOnFailure(3);
    }));

builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

builder.Services.Configure<SupabaseOptions>(builder.Configuration.GetSection(SupabaseOptions.SectionName));
builder.Services.AddHttpClient<IMediaStorageService, SupabaseMediaStorageService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(3);
});

builder.Services.AddScoped<ComplaintService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<AppStateNotifier>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DetailedErrors = builder.Environment.IsDevelopment();
    });

builder.Services.AddFluentUIComponents();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
});

var app = builder.Build();

app.Lifetime.ApplicationStopping.Register(NpgsqlConnection.ClearAllPools);
app.UseForwardedHeaders();

// Seed roles, categories, Nepal helplines, and optional initial admin when DB is configured & reachable.
if (isDbConfigured)
{
    try
    {
        await DbSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Database seeding failed. Ensure migrations/schema are applied and ConnectionStrings:DefaultConnection is valid.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Authentication form endpoints (reliable HTTP cookie issuance outside SignalR circuits)
// Reading IFormCollection directly prevents HTTP 400 when optional fields (like unchecked checkboxes) are omitted.
app.MapPost("/auth/login", async (
    HttpContext httpContext,
    IAntiforgery antiforgery,
    DatabaseStatus dbStatus,
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ILogger<Program> logger) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Redirect($"/login?error={Uri.EscapeDataString("Your form expired. Please try signing in again.")}");
    }

    var form = await httpContext.Request.ReadFormAsync();
    var trimmedEmail = form["email"].ToString().Trim();
    var password = form["password"].ToString();
    var rememberMe = string.Equals(form["rememberMe"].ToString(), "true", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(form["rememberMe"].ToString(), "on", StringComparison.OrdinalIgnoreCase);
    var returnUrl = form["returnUrl"].ToString();

    if (string.IsNullOrWhiteSpace(trimmedEmail) || string.IsNullOrWhiteSpace(password))
        return Results.Redirect($"/login?error={Uri.EscapeDataString("Please enter both email and password.")}");

    if (!dbStatus.IsConfigured)
        return Results.Redirect($"/login?error={Uri.EscapeDataString("Supabase database is not connected yet. Configure ConnectionStrings:DefaultConnection first.")}");

    try
    {
        var user = await userManager.FindByEmailAsync(trimmedEmail);
        if (user is null || !user.IsActive)
            return Results.Redirect($"/login?error={Uri.EscapeDataString("Invalid email or password, or account is inactive.")}");

        var result = await signInManager.PasswordSignInAsync(user, password, rememberMe, lockoutOnFailure: false);
        if (!result.Succeeded)
            return Results.Redirect($"/login?error={Uri.EscapeDataString("Invalid email or password.")}");

        if (!string.IsNullOrWhiteSpace(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//"))
            return Results.Redirect(returnUrl);

        var roles = await userManager.GetRolesAsync(user);
        if (roles.Contains(AppRoles.Admin) || roles.Contains(AppRoles.Officer))
            return Results.Redirect("/staff/complaints");

        return Results.Redirect("/complaints");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Login failed due to database error.");
        return Results.Redirect($"/login?error={Uri.EscapeDataString("Unable to reach the database right now. Please try again.")}");
    }
});

app.MapPost("/auth/register", async (
    HttpContext httpContext,
    IAntiforgery antiforgery,
    DatabaseStatus dbStatus,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<Program> logger) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Redirect($"/register?error={Uri.EscapeDataString("Your form expired. Please try registering again.")}");
    }

    var form = await httpContext.Request.ReadFormAsync();
    var name = form["fullName"].ToString().Trim();
    var mail = form["email"].ToString().Trim();
    var phone = form["phoneNumber"].ToString().Trim();
    var ward = form["addressWard"].ToString().Trim();
    var password = form["password"].ToString();
    var confirmPassword = form["confirmPassword"].ToString();

    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(mail) || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(ward))
        return Results.Redirect($"/register?error={Uri.EscapeDataString("All required fields must be filled in.")}");

    if (string.IsNullOrWhiteSpace(password))
        return Results.Redirect($"/register?error={Uri.EscapeDataString("Please enter a password.")}");

    if (password != confirmPassword)
        return Results.Redirect($"/register?error={Uri.EscapeDataString("Passwords do not match.")}");

    if (!dbStatus.IsConfigured)
        return Results.Redirect($"/register?error={Uri.EscapeDataString("Supabase database is not connected yet. Configure ConnectionStrings:DefaultConnection first.")}");

    try
    {
        var existing = await userManager.FindByEmailAsync(mail);
        if (existing is not null)
            return Results.Redirect($"/register?error={Uri.EscapeDataString("An account with this email already exists.")}");

        var user = new ApplicationUser
        {
            UserName = mail,
            Email = mail,
            EmailConfirmed = true,
            FullName = name,
            PhoneNumber = phone,
            AddressWard = ward,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            var err = string.Join(" ", createResult.Errors.Select(e => e.Description));
            return Results.Redirect($"/register?error={Uri.EscapeDataString(err)}");
        }

        await userManager.AddToRoleAsync(user, AppRoles.Citizen);
        await signInManager.SignInAsync(user, isPersistent: true);
        return Results.Redirect("/complaints");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Registration failed due to database error.");
        return Results.Redirect($"/register?error={Uri.EscapeDataString("Unable to reach the database right now. Please try again.")}");
    }
});

app.MapPost("/auth/logout", async (
    HttpContext httpContext,
    IAntiforgery antiforgery,
    SignInManager<ApplicationUser> signInManager) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Redirect("/");
    }

    await signInManager.SignOutAsync();
    return Results.Redirect("/");
});

// Safety net: if a browser ever sends a raw HTTP POST /complaints/new (e.g. cached tab before SignalR attaches),
// redirect cleanly back to GET /complaints/new before Razor routing runs (avoids HTTP 400 & AmbiguousMatchException).
app.Use(async (ctx, next) =>
{
    if (HttpMethods.IsPost(ctx.Request.Method) &&
        string.Equals(ctx.Request.Path.Value, "/complaints/new", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect("/complaints/new", permanent: false);
        return;
    }
    await next();
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
