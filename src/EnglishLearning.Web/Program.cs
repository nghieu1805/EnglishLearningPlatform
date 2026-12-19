using EnglishLearning.Application.Interfaces;
using EnglishLearning.Application.Services;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Infrastructure.Identity;
using EnglishLearning.Infrastructure.Repositories;
using EnglishLearning.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var demoMode = new DemoMode(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(demoMode);
if (demoMode.Enabled && (!builder.Environment.IsDevelopment()
    || args.Contains("--seed") || args.Contains("--reset-admin-password")
    || args.Contains("--provision-demo")))
    throw new InvalidOperationException("Demo Mode requires Development and cannot run administrative commands.");
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<DemoMemory>();
builder.Services.AddScoped<DemoRequest>();
builder.Services.AddScoped<DemoExperiment>();
if (demoMode.Enabled)
    builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());

// Cấu hình nơi lưu khóa Data Protection.
var dataProtectionKeysPath =
    builder.Configuration["DataProtection:KeysPath"];

if (!demoMode.Enabled && !string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    Directory.CreateDirectory(dataProtectionKeysPath);

    builder.Services
        .AddDataProtection()
        .PersistKeysToFileSystem(
            new DirectoryInfo(dataProtectionKeysPath))
        .SetApplicationName(demoMode.Enabled ? "EnglishLearningPlatform.Demo" : "EnglishLearningPlatform");
}

// Cấu hình kết nối MySQL.
var connection =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Thiếu DefaultConnection.");
builder.Services.AddScoped<ExperimentSurveyService>();
builder.Services.AddScoped<ExperimentResultService>();
builder.Services.AddDbContext<ApplicationDbContext>(
    options =>
    {
        if (demoMode.Enabled) options.AddInterceptors(new DemoWriteProtection(), new DemoSaveProtection(), new DemoReadOnlyConnection());
        options.UseMySql(
            connection,
            new MySqlServerVersion(
                new Version(8, 0, 0)));
    });

// Cấu hình tài khoản và phân quyền.
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(
        options =>
        {
            options.User.RequireUniqueEmail = true;

            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = false;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan =
                TimeSpan.FromMinutes(15);
        })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

if (demoMode.Enabled)
    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = DemoMemory.Scheme;
        options.DefaultChallengeScheme = DemoMemory.Scheme;
        options.DefaultForbidScheme = DemoMemory.Scheme;
    }).AddScheme<AuthenticationSchemeOptions, DemoAuthenticationHandler>(DemoMemory.Scheme, _ => { });

// Cấu hình cookie đăng nhập.
builder.Services.ConfigureApplicationCookie(
    options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Denied";

        options.Cookie.Name = demoMode.Enabled ? "ULEARN.Demo.Auth" : "EApp.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Cookie.SecurePolicy =
            builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

// Đăng ký repository.
builder.Services.AddScoped<LearningRepository>();
builder.Services.AddScoped<ILearningRepository>(services => demoMode.Enabled
    ? new DemoLearningRepository(services.GetRequiredService<LearningRepository>(), services.GetRequiredService<DemoRequest>())
    : services.GetRequiredService<LearningRepository>());

// Đăng ký các service.
// Các service này dùng chung ApplicationDbContext trong mỗi request.
builder.Services.AddScoped<QuizService>();
builder.Services.AddScoped<ExperimentService>();
builder.Services.AddScoped<ExperimentTaskService>();
builder.Services.AddScoped<VocabularyImportService>();
builder.Services.AddScoped<QuizQuestionImportService>();

// Cấu hình API từ điển.
builder.Services.AddHttpClient<DictionaryApiService>(
    client =>
    {
        client.BaseAddress =
            new Uri("https://api.dictionaryapi.dev/");

        client.Timeout = TimeSpan.FromSeconds(30);

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "EApp-EnglishLearning/1.0");
    });

// Cấu hình MVC.
builder.Services.AddControllersWithViews(
    options =>
    {
        options.Filters.Add(
            new AutoValidateAntiforgeryTokenAttribute());

        options.ModelMetadataDetailsProviders.Add(
            new EnglishLearning.Web.ViewModels
                .EmptyStringMetadataProvider());
    });

var app = builder.Build();
if (demoMode.Enabled)
{
    app.Use(async (context, next) =>
    {
        if (!demoMode.Allows(context)) { context.Response.StatusCode = 404; return; }
        await next();
    });
}
else if (args.Contains("--provision-demo"))
    throw new InvalidOperationException("Demo database provisioning has been removed. Use Start-ULEARN-Demo.bat.");
Console.WriteLine("===== RESEARCH DIAGNOSTICS =====");
Console.WriteLine($"Environment: {app.Environment.EnvironmentName}");
Console.WriteLine($"Seed argument: {args.Contains("--seed")}");
Console.WriteLine($"Database: {new MySqlConnector.MySqlConnectionStringBuilder(connection).Database}");
Console.WriteLine($"MySQL User: {new MySqlConnector.MySqlConnectionStringBuilder(connection).UserID}");
Console.WriteLine("================================");
// Tự động áp dụng migration khi cấu hình được bật.
if (!demoMode.Enabled && builder.Configuration.GetValue<bool>(
        "Database:MigrateOnStartup"))
{
    using var migrationScope = app.Services.CreateScope();

    var database = migrationScope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    await database.Database.MigrateAsync();
}

// Đặt lại mật khẩu Admin từ cấu hình.
if (args.Contains("--reset-admin-password"))
{
    using var resetScope = app.Services.CreateScope();

    var userManager = resetScope.ServiceProvider
        .GetRequiredService<UserManager<ApplicationUser>>();

    var adminEmail =
        builder.Configuration["Seed:AdminEmail"];

    var adminPassword =
        builder.Configuration["Seed:AdminPassword"];

    if (string.IsNullOrWhiteSpace(adminEmail) ||
        string.IsNullOrWhiteSpace(adminPassword))
    {
        throw new InvalidOperationException(
            "Thiếu Seed:AdminEmail hoặc Seed:AdminPassword.");
    }

    var admin = await userManager.FindByEmailAsync(adminEmail);

    if (admin is null)
    {
        throw new InvalidOperationException(
            $"Không tìm thấy tài khoản {adminEmail}.");
    }

    var resetToken =
        await userManager.GeneratePasswordResetTokenAsync(admin);

    var resetResult = await userManager.ResetPasswordAsync(
        admin,
        resetToken,
        adminPassword);

    if (!resetResult.Succeeded)
    {
        var errors = string.Join(
            "; ",
            resetResult.Errors.Select(
                error => error.Description));

        throw new InvalidOperationException(
            $"Không thể đặt lại mật khẩu: {errors}");
    }

    await userManager.SetLockoutEndDateAsync(
        admin,
        null);

    await userManager.ResetAccessFailedCountAsync(admin);

    Console.WriteLine(
        $"Đã đặt lại mật khẩu cho {adminEmail}.");

    return;
}

// Tạo roles, Admin và nội dung demo.
if (args.Contains("--seed"))
{
    using var seedScope = app.Services.CreateScope();
    Console.WriteLine("BAT DAU SEED");

    Console.WriteLine(
        "AdminEmail configured: " +
        !string.IsNullOrWhiteSpace(
            builder.Configuration["Seed:AdminEmail"]));

    Console.WriteLine(
        "AdminPassword configured: " +
        !string.IsNullOrWhiteSpace(
            builder.Configuration["Seed:AdminPassword"]));

    Console.WriteLine(
        "DemoContent: " +
        builder.Configuration.GetValue<bool>("Seed:DemoContent"));

    await DbSeeder.SeedAsync(
        seedScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>(),

        seedScope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole>>(),

        seedScope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>(),

        builder.Configuration["Seed:AdminEmail"],

        builder.Configuration["Seed:AdminPassword"],

        builder.Configuration.GetValue<bool>(
            "Seed:DemoContent"));
    Console.WriteLine("SEED HOAN TAT");
    return;
}

// Cấu hình xử lý lỗi theo môi trường.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

// HTTP security headers.
app.Use(
    async (context, next) =>
    {
        context.Response.Headers["X-Content-Type-Options"] =
            "nosniff";

        context.Response.Headers["X-Frame-Options"] =
            "DENY";

        context.Response.Headers["Referrer-Policy"] =
            "strict-origin-when-cross-origin";

        context.Response.Headers["Permissions-Policy"] =
            "camera=(), microphone=(), geolocation=()";

        await next();
    });

// Hiển thị trang lỗi HTTP thân thiện.
app.UseStatusCodePagesWithReExecute(
    "/Home/HttpStatus",
    "?code={0}");

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

if (demoMode.Enabled)
{
    app.Use(async (context, next) =>
    {
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (action?.ControllerName == "Account"
            && !(action.ActionName is "QuickDemoLogin" or "Logout" or "Denied"
                || (HttpMethods.IsGet(context.Request.Method) && action.ActionName == "Login")))
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsync("Account changes are disabled in Demo Mode. Use Start-ULEARN.bat for normal login and registration.");
            return;
        }
        // Serialize a student's submissions, decisions and metrics, including duplicate requests.
        var student = context.RequestServices.GetRequiredService<DemoRequest>().Student;
        if (student is null) { await next(); return; }
        context.Response.Headers.CacheControl = "no-store";
        await student.Gate.WaitAsync(context.RequestAborted);
        try { await next(); }
        finally { student.Gate.Release(); }
    });
}

app.UseAuthorization();

// Health Check cho website và database.
app.MapGet(
        "/health",
        async Task<IResult> (
            ApplicationDbContext database) =>
        {
            try
            {
                var canConnect =
                    await database.Database.CanConnectAsync();

                if (!canConnect)
                {
                    return Results.StatusCode(
                        StatusCodes.Status503ServiceUnavailable);
                }

                return Results.Ok(
                    new
                    {
                        status = "Healthy"
                    });
            }
            catch
            {
                return Results.StatusCode(
                    StatusCodes.Status503ServiceUnavailable);
            }
        })
    .AllowAnonymous();

// Route mặc định.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Cho phép Integration Test truy cập Program.
public partial class Program
{
}
