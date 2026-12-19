using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Auth.Registration;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using CleanArchitecture.Web.IntegrationTests.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Base for HTTP tests of the auth API against PostgreSQL (tables emptied before each test).</summary>
public abstract class AuthApiTestBase : PostgresTestBase
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected PostgresApiFactory Factory { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        Factory = new PostgresApiFactory(ConnectionString);
        // Cookies are handled by hand so tests can inspect and replay the refresh-token cookie.
        Client = Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        Client.Dispose();
        Factory.Dispose();
    }

    [SetUp]
    public void ResetFakes()
    {
        Factory.Messages.Clear();
        Factory.Clock.Now = DateTimeOffset.UtcNow;
    }

    protected Task<HttpResponseMessage> PostAsync(string path, object body) =>
        Client.PostAsJsonAsync(path, body, Json);

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    /// <summary>The French messages returned for one form field (ValidationProblemDetails).</summary>
    protected static async Task<string[]> FieldErrorsAsync(HttpResponseMessage response, string field)
    {
        var problem = await ReadAsync<HttpValidationProblemDetails>(response);
        return problem.Errors.TryGetValue(field, out var messages) ? messages : [];
    }

    protected static async Task<string?> ProblemDetailAsync(HttpResponseMessage response) =>
        (await ReadAsync<ProblemDetails>(response)).Detail;

    protected const string RefreshCookieName = "tunishop_refresh";
    protected const string DefaultPassword = "Motdepasse1";

    /// <summary>The raw Set-Cookie header of the refresh token (null when absent).</summary>
    protected static string? RefreshSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(RefreshCookieName + "=", StringComparison.Ordinal))
            : null;

    /// <summary>The refresh-token value set by a response.</summary>
    protected static string RefreshTokenFrom(HttpResponseMessage response)
    {
        var header = RefreshSetCookie(response) ?? throw new InvalidOperationException("No refresh-token cookie was set.");
        return header.Split(';')[0][(RefreshCookieName.Length + 1)..];
    }

    protected async Task<HttpResponseMessage> PostWithRefreshCookieAsync(string path, string? refreshToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshCookieName}={refreshToken}");
        }

        return await Client.SendAsync(request);
    }

    protected async Task<HttpResponseMessage> GetWithTokenAsync(string path, string? accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await Client.SendAsync(request);
    }

    /// <summary>Steps 1 and 2 of sign-up: returns the registration id and the step-3 ticket.</summary>
    protected async Task<(Guid RegistrationId, string Ticket)> VerifiedRegistrationAsync(
        string? email = null, string? phone = null, string password = DefaultPassword)
    {
        var start = await PostAsync("/api/v1/auth/register", new { email, phone, password, confirmPassword = password });
        start.StatusCode.ShouldBe(HttpStatusCode.OK, await start.Content.ReadAsStringAsync());
        var started = await ReadAsync<RegistrationStartedDto>(start);

        var destination = Factory.Messages.Messages.Last().To;
        var verify = await PostAsync("/api/v1/auth/verify",
            new { registrationId = started.RegistrationId, code = Factory.Messages.LastCodeFor(destination) });
        verify.StatusCode.ShouldBe(HttpStatusCode.OK, await verify.Content.ReadAsStringAsync());

        return (started.RegistrationId, (await ReadAsync<RegistrationVerifiedDto>(verify)).RegistrationTicket);
    }

    protected Task<HttpResponseMessage> CompleteAsync(Guid registrationId, string ticket, string subdomain, string storeName = "Ma Boutique") =>
        PostAsync("/api/v1/auth/complete-registration", new
        {
            registrationId,
            registrationTicket = ticket,
            fullName = "Amina Ben Ali",
            storeName,
            subdomain,
        });

    /// <summary>A complete merchant sign-up (steps 1–3). Returns the session and the refresh token.</summary>
    protected async Task<(AuthSessionDto Session, string RefreshToken)> RegisterMerchantAsync(
        string subdomain, string? email = null, string? phone = null, string password = DefaultPassword)
    {
        var (registrationId, ticket) = await VerifiedRegistrationAsync(email, phone, password);
        var response = await CompleteAsync(registrationId, ticket, subdomain);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        return (await ReadAsync<AuthSessionDto>(response), RefreshTokenFrom(response));
    }

    protected Task<HttpResponseMessage> LoginAsync(string identifier, string password = DefaultPassword) =>
        PostAsync("/api/v1/auth/login", new { identifier, password });

    /// <summary>A staff account with a password and an ACTIVE membership in <paramref name="storeId"/>.</summary>
    protected static async Task<string> CreateStaffMemberAsync(int storeId, string email, StoreRole role, string password = DefaultPassword)
    {
        var userId = Guid.NewGuid().ToString();

        await using (var platform = CreateContext(storeId: null))
        {
            var user = NewUser(userId, email, email, UserKind.Staff);
            user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user, password);
            platform.Users.Add(user);
            await platform.SaveChangesAsync();
        }

        await using var shop = CreateContext(storeId);
        var member = StoreMember.Invite(userId, role, DateTimeOffset.UtcNow);
        member.AcceptInvitation(DateTimeOffset.UtcNow);
        shop.StoreMembers.Add(member);
        await shop.SaveChangesAsync();

        return userId;
    }

    /// <summary>A platform Super Admin account (Identity role SuperAdmin, no shop).</summary>
    protected static async Task CreatePlatformAdminAsync(string email, string password = DefaultPassword)
    {
        await using var db = CreateContext(storeId: null);

        var admin = NewUser(Guid.NewGuid().ToString(), email, email, UserKind.PlatformAdmin);
        admin.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(admin, password);
        var role = new IdentityRole(Roles.SuperAdmin) { NormalizedName = Roles.SuperAdmin.ToUpperInvariant() };

        db.Users.Add(admin);
        db.Roles.Add(role);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = admin.Id, RoleId = role.Id });
        await db.SaveChangesAsync();
    }

    protected async Task<AuthSessionDto> LoginSessionAsync(string identifier, string password = DefaultPassword)
    {
        var response = await LoginAsync(identifier, password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<AuthSessionDto>(response);
    }
}
