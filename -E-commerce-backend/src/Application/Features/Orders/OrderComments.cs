using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Orders;

// Internal comments of the staff on an order (US-023): dated, with their author, NEVER sent to the customer
// (the customer's order endpoints do not read this table).

public sealed record OrderCommentDto(int Id, string AuthorName, bool IsMine, string Text, DateTimeOffset CreatedAt);

public sealed record GetOrderCommentsQuery(int Number) : IRequest<IReadOnlyList<OrderCommentDto>>;

public sealed class GetOrderCommentsQueryHandler : IRequestHandler<GetOrderCommentsQuery, IReadOnlyList<OrderCommentDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;

    public GetOrderCommentsQueryHandler(IApplicationDbContext context, IUser user)
    {
        _context = context;
        _user = user;
    }

    public async Task<IReadOnlyList<OrderCommentDto>> Handle(GetOrderCommentsQuery request, CancellationToken cancellationToken)
    {
        // Tenant filter on both tables: another shop's order is not found.
        var orderId = await _context.Orders.Where(o => o.Number == request.Number).Select(o => (int?)o.Id)
                          .FirstOrDefaultAsync(cancellationToken)
                      ?? throw MerchantOrderReader.NotFound();

        var comments = await _context.OrderComments.AsNoTracking()
            .Where(c => c.OrderId == orderId)
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return [.. comments.Select(c => new OrderCommentDto(c.Id, c.AuthorName, c.AuthorUserId == _user.Id, c.Text, c.CreatedAt))];
    }
}

public sealed record AddOrderCommentCommand(int Number, string Text) : IRequest<OrderCommentDto>;

public sealed class AddOrderCommentCommandValidator : AbstractValidator<AddOrderCommentCommand>
{
    public AddOrderCommentCommandValidator()
    {
        RuleFor(x => x.Text)
            .NotEmpty().WithMessage("Écrivez un commentaire.")
            .MaximumLength(OrderComment.TextMaxLength)
            .WithMessage($"Le commentaire est trop long ({OrderComment.TextMaxLength} caractères maximum).")
            .OverridePropertyName("text");
    }
}

public sealed class AddOrderCommentCommandHandler : IRequestHandler<AddOrderCommentCommand, OrderCommentDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly IUser _user;
    private readonly ITenantContext _tenant;
    private readonly AuditTrail _audit;
    private readonly TimeProvider _time;

    public AddOrderCommentCommandHandler(
        IApplicationDbContext context, IUserAccounts accounts, IUser user, ITenantContext tenant, AuditTrail audit, TimeProvider time)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
        _tenant = tenant;
        _audit = audit;
        _time = time;
    }

    public async Task<OrderCommentDto> Handle(AddOrderCommentCommand request, CancellationToken cancellationToken)
    {
        var userId = _user.Id ?? throw new UnauthorizedAccessException();

        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Number == request.Number, cancellationToken)
                    ?? throw MerchantOrderReader.NotFound();

        var author = await _accounts.GetAccountAsync(userId, cancellationToken);
        var comment = order.AddComment(userId, author?.FullName ?? string.Empty, request.Text, _time.GetUtcNow());

        // Saved with the comment (same SaveChanges): who wrote what, on which order.
        _audit.Add(new AuditEntry(
            AuditActions.OrderCommentAdded, userId, author?.Email ?? author?.Phone, IpAddress: null, _tenant.StoreId,
            EntityType: nameof(Order), EntityId: order.Number.ToString(CultureInfo.InvariantCulture),
            NewValues: AuditTrail.Details(new { reference = order.Reference, comment = comment.Text })));
        await _context.SaveChangesAsync(cancellationToken);

        return new OrderCommentDto(comment.Id, comment.AuthorName, IsMine: true, comment.Text, comment.CreatedAt);
    }
}
