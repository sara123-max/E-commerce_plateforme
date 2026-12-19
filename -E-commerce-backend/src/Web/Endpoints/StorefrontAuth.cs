using CleanArchitecture.Application.Features.Auth.Login;
using CleanArchitecture.Application.Features.CustomerAccount;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Customer accounts of a storefront (Phase 4, US-074/075, D26): sign-up with a code, login, session refresh,
/// logout, forgotten password (code by email or SMS). Public, rate-limited per IP address, and only on the shop's own address: the shop is the one of the
/// request host, never an id sent by the browser.
/// </summary>
public class StorefrontAuth : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/storefront/auth";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous().RequireRateLimiting(RateLimitingPolicies.Auth).RequireStorefrontHost();

        groupBuilder.MapPost(StorefrontRegister, "register");
        groupBuilder.MapPost(StorefrontVerify, "verify");
        groupBuilder.MapPost(StorefrontResendCode, "resend-code");
        groupBuilder.MapPost(StorefrontLogin, "login");
        groupBuilder.MapPost(StorefrontRefresh, "refresh");
        groupBuilder.MapPost(StorefrontLogout, "logout");
        groupBuilder.MapPost(StorefrontForgotPassword, "forgot-password");
        groupBuilder.MapPost(StorefrontResetPassword, "reset-password");
    }

    public sealed record CustomerLoginRequest(string Identifier, string Password);

    [EndpointSummary("Customer sign-up step 1")]
    [EndpointDescription("Full name, email OR phone, password. Sends a 6-digit code by email or SMS. No account is created yet.")]
    public static async Task<Ok<CustomerSignUpStartedDto>> StorefrontRegister(
        ISender sender, StartCustomerSignUpCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Customer sign-up step 2")]
    [EndpointDescription("Checks the code (10 minutes, 5 attempts), creates the customer account of this shop and signs the customer in (refresh token in an HttpOnly cookie).")]
    public static async Task<Ok<CustomerSessionDto>> StorefrontVerify(
        ISender sender, HttpContext httpContext, VerifyCustomerSignUpCommand command, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(command, cancellationToken);

        CustomerRefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Resend the customer sign-up code")]
    [EndpointDescription("Sends a new code (60 seconds between codes, 5 codes per sign-up). The previous code stops working.")]
    public static async Task<Ok<CustomerCodeResentDto>> StorefrontResendCode(
        ISender sender, ResendCustomerSignUpCodeCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Customer login")]
    [EndpointDescription("Email OR phone + password, among the customers of this shop only. Returns a 15-minute access token; the refresh token is set in an HttpOnly cookie.")]
    public static async Task<Ok<CustomerSessionDto>> StorefrontLogin(
        ISender sender, HttpContext httpContext, CustomerLoginRequest request, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(new CustomerLoginCommand(request.Identifier, request.Password), cancellationToken);

        CustomerRefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Refresh the customer session")]
    [EndpointDescription("Uses the customer refresh cookie of this shop (rotated on every call).")]
    public static async Task<Ok<CustomerSessionDto>> StorefrontRefresh(
        ISender sender, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var issued = await sender.Send(
            new RefreshCustomerSessionCommand(CustomerRefreshTokenCookie.Read(httpContext.Request)), cancellationToken);

        CustomerRefreshTokenCookie.Write(httpContext.Response, issued.RefreshToken);
        return TypedResults.Ok(issued.Session);
    }

    [EndpointSummary("Customer logout")]
    [EndpointDescription("Closes the session of the customer refresh cookie and deletes the cookie.")]
    public static async Task<NoContent> StorefrontLogout(ISender sender, HttpContext httpContext, CancellationToken cancellationToken)
    {
        await sender.Send(new LogoutCommand(CustomerRefreshTokenCookie.Read(httpContext.Request)), cancellationToken);

        CustomerRefreshTokenCookie.Delete(httpContext.Response);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Customer forgot password")]
    [EndpointDescription("Email or phone of a customer of this shop: a 6-digit code (10 minutes) is sent by email or SMS. Same answer whether the account exists or not.")]
    public static async Task<Ok<CustomerForgotPasswordResponse>> StorefrontForgotPassword(
        ISender sender, CustomerForgotPasswordCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Customer reset password")]
    [EndpointDescription("Email or phone + the 6-digit code (5 attempts) + new password. Closes every open session of the customer.")]
    public static async Task<NoContent> StorefrontResetPassword(
        ISender sender, CustomerResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return TypedResults.NoContent();
    }
}
