using CleanArchitecture.Application.Common.Behaviours;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Auth.Registration;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>Passwords and codes must never reach the logs (Phase 2 security requirement).</summary>
public class SensitiveLoggingTests
{
    private const string Secret = "SuperSecret123";

    private static readonly StartRegistrationCommand Request = new("amina@mail.tn", null, Secret, Secret);

    [Test]
    public async Task The_request_logger_does_not_write_the_request_content()
    {
        var logger = new CapturingLogger<StartRegistrationCommand>();

        await new LoggingBehaviour<StartRegistrationCommand>(logger, new AnonymousUser())
            .Process(Request, CancellationToken.None);

        logger.Messages.ShouldNotBeEmpty();
        logger.Messages.ShouldAllBe(m => !m.Contains(Secret) && !m.Contains("amina@mail.tn"));
    }

    [Test]
    public async Task The_request_logger_writes_the_account_id_but_never_its_contact()
    {
        var logger = new CapturingLogger<StartRegistrationCommand>();

        await new LoggingBehaviour<StartRegistrationCommand>(logger, new SignedInUser())
            .Process(Request, CancellationToken.None);

        logger.Messages.ShouldHaveSingleItem().ShouldContain(SignedInUser.AccountId);
        logger.Messages.ShouldAllBe(m => !m.Contains('@'));
    }

    [Test]
    public async Task The_error_logger_does_not_write_the_request_content()
    {
        var logger = new CapturingLogger<StartRegistrationCommand>();
        var behaviour = new UnhandledExceptionBehaviour<StartRegistrationCommand, RegistrationStartedDto>(logger);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            behaviour.Handle(Request, _ => throw new InvalidOperationException("boom"), CancellationToken.None));

        logger.Messages.ShouldNotBeEmpty();
        logger.Messages.ShouldAllBe(m => !m.Contains(Secret));
    }

    [Test]
    public async Task Expected_answers_like_a_wrong_password_are_not_logged_as_errors()
    {
        var logger = new CapturingLogger<StartRegistrationCommand>();
        var behaviour = new UnhandledExceptionBehaviour<StartRegistrationCommand, RegistrationStartedDto>(logger);

        await Should.ThrowAsync<AuthenticationFailedException>(() =>
            behaviour.Handle(Request, _ => throw new AuthenticationFailedException("Identifiant ou mot de passe incorrect."), CancellationToken.None));
        await Should.ThrowAsync<AccessDeniedException>(() =>
            behaviour.Handle(Request, _ => throw new AccessDeniedException("Accès refusé."), CancellationToken.None));

        logger.Messages.ShouldBeEmpty();
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception) + " " + string.Join(" ", (state as IEnumerable<KeyValuePair<string, object?>>)?.Select(kv => kv.Value?.ToString()) ?? []));
    }

    private sealed class AnonymousUser : IUser
    {
        public string? Id => null;
        public List<string>? Roles => null;
    }

    private sealed class SignedInUser : IUser
    {
        public const string AccountId = "57c5a2d3-e778-4dcf-9ad5-df576827e078";

        public string? Id => AccountId;
        public List<string>? Roles => null;
    }
}
