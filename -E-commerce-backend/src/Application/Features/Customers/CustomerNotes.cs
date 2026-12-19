using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Customers;

// Internal notes of the staff about a customer (spec 4.8, D33): dated, with their author, NEVER sent to the customer
// (the customer's own endpoints do not read this table). Reading: customers.read; writing: customers.manage.

public sealed record CustomerNoteDto(int Id, string AuthorName, bool IsMine, string Text, DateTimeOffset CreatedAt);

/// <summary>The customer's notes, newest first.</summary>
public sealed record GetCustomerNotesQuery(int Id) : IRequest<IReadOnlyList<CustomerNoteDto>>;

public sealed class GetCustomerNotesQueryHandler : IRequestHandler<GetCustomerNotesQuery, IReadOnlyList<CustomerNoteDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;

    public GetCustomerNotesQueryHandler(IApplicationDbContext context, IUser user)
    {
        _context = context;
        _user = user;
    }

    public async Task<IReadOnlyList<CustomerNoteDto>> Handle(GetCustomerNotesQuery request, CancellationToken cancellationToken)
    {
        // Tenant filter on both tables: another shop's customer is not found.
        if (!await _context.Customers.AnyAsync(c => c.Id == request.Id, cancellationToken))
        {
            throw MerchantCustomerReader.NotFound();
        }

        var notes = await _context.CustomerNotes.AsNoTracking()
            .Where(n => n.CustomerId == request.Id)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .ToListAsync(cancellationToken);

        return [.. notes.Select(n => new CustomerNoteDto(n.Id, n.AuthorName, n.AuthorUserId == _user.Id, n.Text, n.CreatedAt))];
    }
}

public sealed record AddCustomerNoteCommand(int Id, string Text) : IRequest<CustomerNoteDto>;

public sealed class AddCustomerNoteCommandValidator : AbstractValidator<AddCustomerNoteCommand>
{
    public AddCustomerNoteCommandValidator()
    {
        RuleFor(x => x.Text)
            .NotEmpty().WithMessage("Écrivez une note.")
            .MaximumLength(CustomerNote.TextMaxLength)
            .WithMessage($"La note est trop longue ({CustomerNote.TextMaxLength} caractères maximum).")
            .OverridePropertyName("text");
    }
}

public sealed class AddCustomerNoteCommandHandler : IRequestHandler<AddCustomerNoteCommand, CustomerNoteDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly IUser _user;
    private readonly TimeProvider _time;

    public AddCustomerNoteCommandHandler(IApplicationDbContext context, IUserAccounts accounts, IUser user, TimeProvider time)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
        _time = time;
    }

    public async Task<CustomerNoteDto> Handle(AddCustomerNoteCommand request, CancellationToken cancellationToken)
    {
        var userId = _user.Id ?? throw new UnauthorizedAccessException();

        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                       ?? throw MerchantCustomerReader.NotFound();

        var author = await _accounts.GetAccountAsync(userId, cancellationToken);
        var note = customer.AddNote(userId, author?.FullName ?? string.Empty, request.Text, _time.GetUtcNow());
        await _context.SaveChangesAsync(cancellationToken);

        return new CustomerNoteDto(note.Id, note.AuthorName, IsMine: true, note.Text, note.CreatedAt);
    }
}
