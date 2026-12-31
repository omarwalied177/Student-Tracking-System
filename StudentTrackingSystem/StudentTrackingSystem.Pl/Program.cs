using StudentTrackingSystem.BLL.Interfaces;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Data;
using Microsoft.EntityFrameworkCore;
using StudentTrackingSystem.BLL.Repositories;
using StudentTrackingSystem.DAL.Models;
using Microsoft.AspNetCore.Identity;
using StudentTrackingSystem.Pl.Services;
using Serilog;
using Serilog.Events;

namespace StudentTrackingSystem
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Configure Serilog
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File("logs/app-.txt", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            try
            {
                Log.Information("Starting web application");
                var builder = WebApplication.CreateBuilder(args);

                // Add Serilog to the application
                builder.Host.UseSerilog();

                // Add services to the container.
                // Every POST carries an antiforgery token. The MVC form tag helper writes it into the
                // forms already; this filter makes a missing or stale token a 400 instead of a silent pass.
                builder.Services.AddControllersWithViews(options =>
                    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

                // Behind a container host the TLS connection ends at the proxy, so trust its forwarded headers
                // before the HTTPS redirect looks at the request.
                builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
                {
                    options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                                             | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
                    options.KnownIPNetworks.Clear();
                    options.KnownProxies.Clear();
                });
                builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
                builder.Services.AddScoped<IStudentRepository, StudentRepository>();

                builder.Services.AddScoped<ITeatcherRepository, TeatcherRepository>();
                builder.Services.AddScoped<ISubjectRepository, SubjectRepository>();
                builder.Services.AddScoped<IParentRepository, ParentRepository>();
                builder.Services.AddScoped<IGradeRepository, GradeRepository>();
                builder.Services.AddScoped<IEmailService, EmailService>();

                // Reads the school out of the database for the public pages and the three dashboards.
                builder.Services.AddScoped<StudentTrackingSystem.Pl.Services.PortalData>();

                // The school's rules and the audit trail they write to.
                builder.Services.AddScoped<StudentTrackingSystem.BLL.Domain.AuditService>();
                builder.Services.AddScoped<StudentTrackingSystem.BLL.Domain.SchoolRules>();
                builder.Services.AddSingleton<StudentTrackingSystem.Pl.Services.FileStorageService>();
                builder.Services.AddScoped<EmailService>();

                // Add Generic Repository for Attendance
                builder.Services.AddScoped<IGenaricRepository<Attendance>, GenaricRepository<Attendance>>();

                // Two database providers:
                //   Sqlite   - the demo profile. No server, no connection string, the file app.db is created on first run.
                //   SqlServer - a real deployment. Set ConnectionStrings:DefaultConnection with user-secrets or the
                //               ConnectionStrings__DefaultConnection environment variable (see appsettings.example.json).
                var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
                var provider = builder.Configuration["Database:Provider"];
                if (string.IsNullOrWhiteSpace(provider))
                    provider = string.IsNullOrWhiteSpace(connectionString) ? "Sqlite" : "SqlServer";

                var useSqlite = string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase);
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    if (!useSqlite)
                    {
                        throw new InvalidOperationException(
                            "ConnectionStrings:DefaultConnection is not configured. Set it with " +
                            "`dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<connection string>\"` " +
                            "or the ConnectionStrings__DefaultConnection environment variable. See appsettings.example.json.");
                    }

                    connectionString = "Data Source=app.db";
                }

                builder.Services.AddDbContext<AppDbContext>(options =>
                {
                    if (useSqlite)
                        options.UseSqlite(connectionString);
                    else
                        options.UseSqlServer(connectionString);
                });

                builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
                {
                    // Password settings
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = true;
                    options.Password.RequiredLength = 8;

                    // Lockout settings
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(30);
                    options.Lockout.MaxFailedAccessAttempts = 5;

                    // User settings
                    options.User.RequireUniqueEmail = true;
                })
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

                builder.Services.AddHsts(options =>
                {
                    options.MaxAge = TimeSpan.FromDays(365);
                    options.IncludeSubDomains = false;
                    options.Preload = false;
                });

                builder.Services.ConfigureApplicationCookie(options =>
                {
                    options.LoginPath = "/Account/SignIn";
                    options.LogoutPath = "/Account/SignOut";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.ExpireTimeSpan = TimeSpan.FromDays(1);
                    options.SlidingExpiration = true;
                    // The sign-in cookie is httpOnly, never sent cross-site, and only over TLS in
                    // production. Development stays on SameAsRequest so a plain-http local run works.
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                        ? CookieSecurePolicy.SameAsRequest
                        : CookieSecurePolicy.Always;

                    // The __Host- prefix makes the browser refuse a cookie set over http or with a Domain
                    // attribute, which is the shape a cookie-injection attack needs.
                    if (!builder.Environment.IsDevelopment())
                        options.Cookie.Name = "__Host-StudentTracking.Auth";
                });

                builder.Services.AddAntiforgery(options =>
                {
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Strict;
                    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                        ? CookieSecurePolicy.SameAsRequest
                        : CookieSecurePolicy.Always;
                });

                // Ten sign-in attempts a minute per address on top of the Identity lockout, so one
                // address cannot sit there guessing passwords.
                builder.Services.AddRateLimiter(options =>
                {
                    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                    options.AddPolicy("signin", context =>
                        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                            {
                                PermitLimit = 10,
                                Window = TimeSpan.FromMinutes(1),
                                QueueLimit = 0
                            }));

                    // Every write, not only sign-in: sixty a minute per address, reads left alone.
                    options.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    {
                        var method = context.Request.Method;
                        var isWrite = HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
                            || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

                        if (!isWrite)
                            return System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("read");

                        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                            {
                                PermitLimit = 60,
                                Window = TimeSpan.FromMinutes(1),
                                QueueLimit = 0
                            });
                    });
                });

                //builder.Services.AddAutoMapper(typeof(StudentMapper));

                var app = builder.Build();

                using (var scope = app.Services.CreateScope())
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    if (useSqlite)
                        dbContext.Database.EnsureCreated();   // the SQL Server migrations do not apply to SQLite
                    else
                        dbContext.Database.Migrate();

                    dbContext.DataSeed();

                    // Synthetic demo data, so a fresh clone has a school to look at. Turn it off with SeedDemo:Enabled=false.
                    if (!string.Equals(builder.Configuration["SeedDemo:Enabled"], "false", StringComparison.OrdinalIgnoreCase))
                    {
                        var demoPassword = builder.Configuration["SeedDemo:Password"];
                        DemoDataSeeder.Seed(dbContext, string.IsNullOrWhiteSpace(demoPassword) ? "Demo@12345" : demoPassword);
                    }
                }

                // Configure the HTTP request pipeline.
                if (!app.Environment.IsDevelopment())
                {
                    app.UseExceptionHandler("/Home/Error");
                    app.UseHsts();
                }

                app.UseForwardedHeaders();
                app.UseHttpsRedirection();
                // Security headers. The CSP allows the CDN styles and fonts the views already use, and nothing else;
                // inline styles stay allowed because several pages carry a small <style> block.
                app.Use(async (context, next) =>
                {
                    var headers = context.Response.Headers;
                    headers["X-Content-Type-Options"] = "nosniff";
                    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                    headers["X-Frame-Options"] = "SAMEORIGIN";
                    headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
                    headers["Content-Security-Policy"] =
                        "default-src 'self'; " +
                        "img-src 'self' data:; " +
                        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://fonts.googleapis.com; " +
                        "font-src 'self' data: https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://fonts.gstatic.com; " +
                        "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
                        "connect-src 'self'; " +
                        "frame-ancestors 'self'; " +
                        "base-uri 'self'; " +
                        "form-action 'self'";
                    await next();
                });

                app.UseStaticFiles();

                app.UseRouting();
                app.UseRateLimiter();
                app.UseAuthentication();
                app.UseAuthorization();

                app.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");

                app.Run();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Application terminated unexpectedly");
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }
    }
}
