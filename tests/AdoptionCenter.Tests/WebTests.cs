using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AdoptionCenter.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AdoptionCenter.Tests;

public sealed class TestSite(string? existingFolder = null, string environment = "Development") : WebApplicationFactory<Program>
{
    public string DbFolder { get; } = existingFolder ?? Path.Combine(Path.GetTempPath(), "adoption-tests-" + Guid.NewGuid().ToString("N"));
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("Database:Directory", DbFolder);
        builder.UseSetting("Database:Provider", "Sqlite");
    }
    public HttpClient Session() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
    public string DemoPassword => File.ReadLines(Path.Combine(DbFolder, "demo-credentials.txt"))
        .Single(line => line.StartsWith("Password: "))[10..];
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && existingFolder is null && Directory.Exists(DbFolder))
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(DbFolder, "adoption.db"),
                ForeignKeys = true,
                DefaultTimeout = 15
            }.ToString());
            SqliteConnection.ClearPool(connection);
            Directory.Delete(DbFolder, true);
        }
    }
}

public partial class WebTests
{
    private static async Task<string> Token(HttpClient client)
    {
        var json = await client.GetFromJsonAsync<JsonElement>("/api/antiforgery");
        return json.GetProperty("token").GetString()!;
    }
    private static async Task<HttpResponseMessage> Json(HttpClient client, HttpMethod method, string path, object body)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", await Token(client));
        return await client.SendAsync(request);
    }
    private static async Task<HttpResponseMessage> Form(HttpClient client, string path, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await Token(client);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }
    private static async Task<HttpClient> Login(TestSite site, string email)
    {
        var client = site.Session();
        var result = await Json(client, HttpMethod.Post, "/api/auth/login", new
        {
            email,
            password = site.DemoPassword
        });
        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);
        return client;
    }
    private static object Application(int pet, string? version = null) => new
    {
        petId = pet,
        housingType = "Condominium",
        contactPhone = "60001234",
        hasPetExperience = true,
        otherPetsAtHome = false,
        remarks = "Our household can provide a quiet home and daily walks.",
        confirmed = true,
        version = version ?? Guid.Empty.ToString()
    };
    private static async Task<JsonElement> Pet(HttpClient client, string name) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/pets?name={name}&status=all"))[0];
    private static async Task<JsonElement> Submit(HttpClient client, int pet)
    {
        var result = await Json(client, HttpMethod.Post, "/api/applications", Application(pet));
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        return await result.Content.ReadFromJsonAsync<JsonElement>();
    }
    private static async Task Page(HttpClient client, string path, string expected)
    {
        var result = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Contains(expected, await result.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task VisitorCanBrowsePhotosAndCombineFilters()
    {
        using var site = new TestSite();
        using var client = site.Session();
        await Page(client, "/", "Meet Buddy");
        await Page(client, "/pets/cats", "Miso");
        await Page(client, "/pets/dogs", "Buddy");
        await Page(client, "/pets?name=NothingHere", "No pets match");
        await Page(client, "/adoption-guide", "Housing suitability");
        await Page(client, "/partners", "East Coast Foster Circle");
        var match = await client.GetFromJsonAsync<JsonElement>("/api/pets?name=MI&species=Cat&hdb=true");
        Assert.Equal(1, match.GetArrayLength());
        Assert.Equal("Miso", match[0].GetProperty("petName").GetString());
        Assert.Equal("image/webp", (await client.GetAsync(match[0].GetProperty("imageUrl").GetString())).Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/pets/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/pets/1/apply")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/applications/me")).StatusCode);
    }

    [Fact]
    public async Task RegistrationLoginAndLogoutProtectAccount()
    {
        using var site = new TestSite();
        using var client = site.Session();
        var registration = new
        {
            fullName = "Kim Lee",
            email = "kim@example.test",
            password = "Local!Kitten32",
            confirmPassword = "Local!Kitten32"
        };
        var withoutToken = await client.PostAsJsonAsync("/api/auth/register", registration);
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Json(client, HttpMethod.Post, "/api/auth/register", registration)).StatusCode);
        await Page(client, "/account/profile", "Kim Lee");
        Assert.DoesNotContain("/manage/users", await client.GetStringAsync("/account/profile"));
        Assert.Equal(HttpStatusCode.NoContent, (await Json(client, HttpMethod.Post, "/api/auth/logout", new
        {
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/applications/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Json(client, HttpMethod.Post, "/api/auth/register", registration)).StatusCode);
        var result = await Form(client, "/account/login", new()
        {
            ["Email"] = "kim@example.test",
            ["Password"] = "Local!Kitten32",
            ["ReturnUrl"] = "/pets/1/apply"
        });
        Assert.Equal("/pets/1/apply", result.Headers.Location?.OriginalString);
        await Page(client, "/pets/1/apply", "Kim Lee");
    }

    [Fact]
    public async Task ApprovalClosesCompetingApplicationsAndPreservesAdoptionRecord()
    {
        using var site = new TestSite();
        using var adopter = await Login(site, "adopter@adoption.test");
        using var staff = await Login(site, "staff@adoption.test");
        using var east = await Login(site, "east@adoption.test");
        using var second = site.Session();
        var reg = await Json(second, HttpMethod.Post, "/api/auth/register", new
        {
            fullName = "Jin",
            email = "jin@example.test",
            password = "Cedar!2027",
            confirmPassword = "Cedar!2027"
        });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        int pet = (await Pet(adopter, "Buddy")).GetProperty("petId").GetInt32();
        var first = await Submit(adopter, pet);
        var another = await Submit(second, pet);
        int id = first.GetProperty("applicationId").GetInt32();
        string version = first.GetProperty("version").GetString()!;
        var secondId = another.GetProperty("applicationId").GetInt32();
        var route = $"/api/applications/{id}";
        var decision = new
        {
            decision = "Approved",
            version
        };
        Assert.Equal(HttpStatusCode.Conflict, (await Json(adopter, HttpMethod.Post, "/api/applications", Application(pet))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Json(east, HttpMethod.Patch, route + "/status", decision)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Json(adopter, HttpMethod.Patch, route + "/status", decision)).StatusCode);
        await Page(staff, "/manage/applications", "Buddy");
        await Page(staff, "/manage/applications", "<base href=\"/\"");
        foreach (var asset in new[] { "/_framework/blazor.server.js", "/AdoptionCenter.styles.css",
                     "/_content/Microsoft.AspNetCore.Components.QuickGrid/QuickGrid.razor.js" })
            Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(asset)).StatusCode);
        Assert.DoesNotContain("Sam Lee", await east.GetStringAsync("/manage/applications"));
        Assert.Equal(HttpStatusCode.NoContent, (await Json(staff, HttpMethod.Patch, route + "/status", decision)).StatusCode);
        var approved = await adopter.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal("Approved", approved.GetProperty("applicationStatus").GetString());
        Assert.EndsWith("Z", approved.GetProperty("applicationDate").GetString());
        Assert.Equal("Declined", (await second.GetFromJsonAsync<JsonElement>($"/api/applications/{secondId}")).GetProperty("applicationStatus").GetString());
        Assert.Equal("Adopted", (await Pet(adopter, "Buddy")).GetProperty("adoptionStatus").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Json(staff, HttpMethod.Delete, route + "?version=" + approved.GetProperty("version").GetString(), new
        {
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Json(second, HttpMethod.Post, "/api/applications", Application(pet))).StatusCode);
    }

    [Fact]
    public async Task EditWithdrawAndResubmitCheckVersionAndOwner()
    {
        using var site = new TestSite();
        using var adopter = await Login(site, "adopter@adoption.test");
        int pet = (await Pet(adopter, "Miso")).GetProperty("petId").GetInt32();
        var first = await Submit(adopter, pet);
        var route = "/api/applications/" + first.GetProperty("applicationId").GetInt32();
        var old = first.GetProperty("version").GetString()!;
        Assert.Equal(HttpStatusCode.NoContent, (await Json(adopter, HttpMethod.Put, route, Application(pet, old))).StatusCode);
        // Saving unchanged details may preserve the version. Make a material edit before testing stale input.
        var edits = new
        {
            housingType = "HDB",
            contactPhone = "60000007",
            remarks = "A quiet, prepared home for a cat.",
            confirmed = true,
            version = (await adopter.GetFromJsonAsync<JsonElement>(route)).GetProperty("version").GetString()
        };
        Assert.Equal(HttpStatusCode.NoContent, (await Json(adopter, HttpMethod.Put, route, edits)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Json(adopter, HttpMethod.Post, route + "/withdraw", new
        {
            version = old
        })).StatusCode);
        var current = (await adopter.GetFromJsonAsync<JsonElement>(route)).GetProperty("version").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await Json(adopter, HttpMethod.Post, route + "/withdraw", new
        {
            version = current
        })).StatusCode);
        await Submit(adopter, pet);
        await Page(adopter, "/applications", "Withdrawn");
    }

    [Fact]
    public async Task PartnerFormsEnforceScopesValidationAndLinkedHistory()
    {
        using var site = new TestSite();
        using var north = await Login(site, "staff@adoption.test");
        using var east = await Login(site, "east@adoption.test");
        using var admin = await Login(site, "admin@adoption.test");
        var buddy = await Pet(admin, "Buddy");
        int org = buddy.GetProperty("orgId").GetInt32(), pet = buddy.GetProperty("petId").GetInt32();
        foreach (var (url, heading) in new[]{("/manage","Management portal"),("/manage/organizations","Organizations"),
            ("/manage/pets/new","Add a pet"),("/manage/events/new","Add event"),("/manage/applications/new","Record an application"),("/manage/users","Users and roles")})
            await Page(admin, url, heading);
        Assert.Equal(HttpStatusCode.NotFound, (await east.GetAsync($"/manage/pets/{pet}/edit")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await north.GetAsync("/manage/users")).StatusCode);
        var fields = new Dictionary<string, string>
        {
            ["OrgId"] = org.ToString(),
            ["EventName"] = "Foster morning",
            ["EventDescription"] = "Meet the foster team",
            ["Location"] = "Partner room",
            ["StartDateTime"] = "2027-01-01T09:00",
            ["EndDateTime"] = "2027-01-01T08:00",
            ["EventStatus"] = "Scheduled"
        };
        var invalid = await Form(north, "/manage/events/new", fields);
        Assert.Contains("must end after", await invalid.Content.ReadAsStringAsync());
        fields["EndDateTime"] = "2027-01-01T10:00";
        Assert.Equal(HttpStatusCode.NotFound, (await Form(east, "/manage/events/new", fields)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Form(north, "/manage/events/new", fields)).StatusCode);
        await Page(admin, $"/partners/{org}", "Foster morning");
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AdoptionDb>();
        var organization = await db.Organizations.AsNoTracking().SingleAsync(o => o.OrgId == org);
        Assert.Equal(HttpStatusCode.Conflict, (await Form(admin, $"/manage/organizations/{org}/delete", new()
        {
            ["version"] = organization.Version.ToString()
        })).StatusCode);
    }

    [Fact]
    public async Task ReviewCanBeUpdatedOncePerAdopterAndDeleted()
    {
        using var site = new TestSite();
        using var adopter = await Login(site, "adopter@adoption.test");
        int org = (await Pet(adopter, "Miso")).GetProperty("orgId").GetInt32();
        var path = $"/partners/{org}/review";
        var create = await Form(adopter, path, new()
        {
            ["Rating"] = "5",
            ["Comment"] = "A welcoming and helpful team."
        });
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        await Page(adopter, $"/partners/{org}", "A welcoming and helpful team.");
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AdoptionDb>();
        var r = await db.Reviews.AsNoTracking().SingleAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await Form(adopter, path, new()
        {
            ["Rating"] = "4",
            ["Comment"] = "An updated review.",
            ["Version"] = r.Version.ToString()
        })).StatusCode);
        r = await db.Reviews.AsNoTracking().SingleAsync();
        Assert.Equal(4, r.Rating);
        Assert.Equal(HttpStatusCode.Redirect, (await Form(adopter, $"/partners/{org}/reviews/{r.ReviewId}/delete", new()
        {
            ["Version"] = r.Version.ToString()
        })).StatusCode);
        Assert.False(await db.Reviews.AnyAsync());
    }
}
