using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Auth.Login;
using CleanArchitecture.Application.Features.Auth.PasswordReset;
using CleanArchitecture.Application.Features.Auth.Registration;
using CleanArchitecture.Application.Features.Members;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Authentication and merchant sign-up (Phase 2). Public endpoints, rate-limited per IP address.
/// Business errors come back as ProblemDetails (400) with French messages per field.
/// </summary>
public class Auth : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/auth";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous().RequireRateLimiting(RateLimitingPolicies.Auth);

        groupBuilder.MapPost(Register, "register");
        groupBuilder.MapPost(Verify, "verify");
        groupBuilder.MapPost(ResendCode, "resend-code");
        groupBuilder.MapPost(CompleteRegistration, "complete-registration");
        groupBuilder.MapPost(Login, "login");
        groupBuilder.MapPost(Refresh, "refresh");
        groupBuilder.MapPost(Logout, "logout");
        groupBuilder.MapPost(ForgotPassword, "forgot-password");
        groupBuilder.MapPost(ResetPassword, "reset-password");
        groupBuilder.MapPost(ResetPasswordWithCode, "reset-password-with-code");

        // Staff invitations (US-012, D52): public pages reached from the link, same per-IP rate limit.
        groupBuilder.MapPost(LookupInvitation, "invitations/lookup");
        groupBuilder.MapPost(AcceptInvitation, "invitations/accept");

        // Switch shop (D52): needs the access token AND the refresh-token cookie (sent only to /api/v1/auth).
        groupBuilder.MapPost(SwitchStore, "switch-store");
    }

    /// <summary>The token travels in the body (never in the URL), so it does not appear in access logs.</summary>
    public sealed record InvitationTokenRequest(string Token);

    /// <summary>Full name only for a new account; an existing account gives its password.</summary>
    public sealed record AcceptInvitationRequest(string Token, string? FullName, string Password);

    public sealed record SwitchStoreRequest(int StoreId);

    [EndpointSummary("Staff invitation details")]
    [EndpointDescription("From the token of an invitation link: shop name, role, masked contact, expiry, and whether an account already uses the contact. 400 when the link is unknown, used, revoked or expired.")]
    public static async Task<Ok<InvitationPreviewDto>> LookupInvitation(
        ISender sender, InvitationTokenRequest request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new LookupInvitationQuery(request.Token), cancellationToken));

    [EndpointSummary("Accept a staff invitation")]
    [EndpointDescription("Joins the shop of the invitation with the role chosen by the inviter. Existing account: its password. New account: full name + password. Opens a session for that shop (refresh token in an HttpOnly cookie).")]
    public static async Task<Ok<AuthSessionDto>> AcceptInvitation(
        ISender sender, HttpContext httpContext, AcceptInvitationRequest request, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(
            new AcceptInvitationCommand(request.Token, request.FullName, request.Password, ClientIp(httpContext)), cancellationToken);

        RefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Switch shop")]
    [EndpointDescription("Opens another shop of the signed-in staff account (active membership required). The refresh token is rotated into a token bound to that shop.")]
    public static async Task<Ok<AuthSessionDto>> SwitchStore(
        ISender sender, HttpContext httpContext, SwitchStoreRequest request, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(
            new SwitchStoreCommand(request.StoreId, RefreshTokenCookie.Read(httpContext.Request), ClientIp(httpContext)),
            cancellationToken);

        RefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    /// <summary>Body of sign-up step 3 (the client IP is taken from the connection, never from the body).</summary>
    public sealed record CompleteRegistrationRequest(
        Guid RegistrationId, string RegistrationTicket, string FullName, string StoreName, string Subdomain);

    public sealed record LoginRequest(string Identifier, string Password);

    [EndpointSummary("Sign-up step 1")]
    [EndpointDescription("Email OR phone + password. Sends a 6-digit code by email or SMS. No account is created yet.")]
    public static async Task<Ok<RegistrationStartedDto>> Register(
        ISender sender, StartRegistrationCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Sign-up step 2")]
    [EndpointDescription("Checks the 6-digit code (10 minutes, 5 attempts) and returns the single-use ticket for step 3.")]
    public static async Task<Ok<RegistrationVerifiedDto>> Verify(
        ISender sender, VerifyRegistrationCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Resend the sign-up code")]
    [EndpointDescription("Sends a new code (60 seconds between codes, 5 codes per sign-up). The previous code stops working.")]
    public static async Task<Ok<CodeResentDto>> ResendCode(
        ISender sender, ResendRegistrationCodeCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Sign-up step 3")]
    [EndpointDescription("Full name, shop name and subdomain. Creates the account, the shop, the Owner membership and the 14-day trial in one transaction, then opens a session (refresh token in an HttpOnly cookie).")]
    public static async Task<Ok<AuthSessionDto>> CompleteRegistration(
        ISender sender, HttpContext httpContext, CompleteRegistrationRequest request, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(
            new CompleteRegistrationCommand(
                request.RegistrationId, request.RegistrationTicket, request.FullName, request.StoreName, request.Subdomain,
                ClientIp(httpContext)),
            cancellationToken);

        RefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Log in")]
    [EndpointDescription("Email OR phone + password. Returns a 15-minute access token; the refresh token is set in an HttpOnly cookie.")]
    public static async Task<Ok<AuthSessionDto>> Login(
        ISender sender, HttpContext httpContext, LoginRequest request, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(new LoginCommand(request.Identifier, request.Password, ClientIp(httpContext)), cancellationToken);

        RefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Refresh the session")]
    [EndpointDescription("Uses the refresh-token cookie (rotated on every call). Reusing an old token closes every session of the account.")]
    public static async Task<Ok<AuthSessionDto>> Refresh(
        ISender sender, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(
            new RefreshSessionCommand(RefreshTokenCookie.Read(httpContext.Request), ClientIp(httpContext)), cancellationToken);

        RefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Log out")]
    [EndpointDescription("Closes the session of the refresh-token cookie and deletes the cookie.")]
    public static async Task<NoContent> Logout(ISender sender, HttpContext httpContext, CancellationToken cancellationToken)
    {
        await sender.Send(new LogoutCommand(RefreshTokenCookie.Read(httpContext.Request)), cancellationToken);

        RefreshTokenCookie.Delete(httpContext.Response);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Forgot password")]
    [EndpointDescription("Email → reset link (1 hour); phone → 6-digit SMS code (10 minutes). Same answer whether the account exists or not.")]
    public static async Task<Ok<ForgotPasswordResponse>> ForgotPassword(
        ISender sender, ForgotPasswordCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Reset password (email link)")]
    [EndpointDescription("uid + token from the email link, new password. Closes every open session of the account.")]
    public static async Task<NoContent> ResetPassword(
        ISender sender, ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Reset password (SMS code)")]
    [EndpointDescription("Phone-only accounts: phone + 6-digit code (5 attempts) + new password. Closes every open session.")]
    public static async Task<NoContent> ResetPasswordWithCode(
        ISender sender, ResetPasswordWithCodeCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return TypedResults.NoContent();
    }

    private static string? ClientIp(HttpContext httpContext) => httpContext.Connection.RemoteIpAddress?.ToString();
}
