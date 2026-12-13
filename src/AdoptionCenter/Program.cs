using System.Text.Json.Serialization;
using AdoptionCenter.Data;
using AdoptionCenter.Models;
using AdoptionCenter.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var dataDir = builder.Configuration["Database:Directory"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);

switch (builder.Configuration["Database:Provider"]?.ToLowerInvariant())
{
    case "sqlserver":
        builder.Services.AddDbContext<SqlServerAdoptionDb>(options =>
            options.UseSqlServer(builder.Configuration.GetConnectionString("SqlServer")));
        builder.Services.AddScoped<AdoptionDb>(sp => sp.GetRequiredService<SqlServerAdoptionDb>());
        break;
    case null or "sqlite":
        var sqlite = builder.Configuration.GetConnectionString("Sqlite") ?? new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDir, "adoption.db"),
            ForeignKeys = true,
            DefaultTimeout = 15
        }.ToString();
        builder.Services.AddDbContext<SqliteAdoptionDb>(options => options.UseSqlite(sqlite));
        builder.Services.AddScoped<AdoptionDb>(sp => sp.GetRequiredService<SqliteAdoptionDb>());
        break;
    default:
        throw new InvalidOperationException("Database:Provider must be Sqlite or SqlServer.");
}
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<AdoptionDb>().AddDefaultTokenProviders();
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/account/login";
    o.AccessDeniedPath = "/account/denied";
    o.Cookie.Name = "CheungCheung.Identity";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add<WorkflowErrorFilter>();
}).AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddServerSideBlazor();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AccessScope>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<AdoptionService>();

var app = builder.Build();
app.UseExceptionHandler("/error");
app.UseStatusCodePages(async ctx =>
{
    var http = ctx.HttpContext;
    if (http.Request.Path.StartsWithSegments("/api"))
        await Results.Problem(statusCode: http.Response.StatusCode).ExecuteAsync(http);
    else
    {
        http.Response.ContentType = "text/html; charset=utf-8";
        var status = http.Response.StatusCode;
        var label = status == 404 ? "Page not found" : status == 403 ? "Access denied" : "Request could not be completed";
        await http.Response.WriteAsync($"<!doctype html><html lang='en'><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'><link rel='stylesheet' href='/site.css'><title>{label}</title><main class='wrap intro'><h1>{label}</h1><p>HTTP {status}</p><a href='/'>Return to the adoption center</a></main></html>");
    }
});
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapBlazorHub();

using (var startup = app.Services.CreateScope())
{
    var db = startup.ServiceProvider.GetRequiredService<AdoptionDb>();
    await db.Database.MigrateAsync();
    await Seed.InitializeAsync(startup.ServiceProvider, app.Environment.IsDevelopment(), dataDir);
}
app.Run();

public partial class Program
{
}
