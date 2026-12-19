using CleanArchitecture.Application.Common.Behaviours;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

// Small request/validator/handler used only to exercise the MediatR pipeline in these tests.
public sealed record CreateSampleCommand(string Name) : IRequest<string>;

public sealed class CreateSampleCommandValidator : AbstractValidator<CreateSampleCommand>
{
    public CreateSampleCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
    }
}

public sealed class CreateSampleCommandHandler : IRequestHandler<CreateSampleCommand, string>
{
    public Task<string> Handle(CreateSampleCommand request, CancellationToken cancellationToken)
        => Task.FromResult($"created:{request.Name}");
}

public class ValidationBehaviourTests
{
    private static IMediator BuildMediator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddValidatorsFromAssemblyContaining<ValidationBehaviourTests>();
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<ValidationBehaviourTests>();
            cfg.AddOpenBehavior(typeof(ValidationBehaviour<,>));
        });

        return services.BuildServiceProvider().GetRequiredService<IMediator>();
    }

    [Test]
    public async Task Invalid_request_is_rejected_before_reaching_the_handler()
    {
        var mediator = BuildMediator();

        var exception = await Should.ThrowAsync<ValidationException>(
            () => mediator.Send(new CreateSampleCommand("")));

        exception.Errors.ShouldContainKey(nameof(CreateSampleCommand.Name));
    }

    [Test]
    public async Task Valid_request_reaches_the_handler()
    {
        var mediator = BuildMediator();

        var result = await mediator.Send(new CreateSampleCommand("Fashion Store"));

        result.ShouldBe("created:Fashion Store");
    }
}
