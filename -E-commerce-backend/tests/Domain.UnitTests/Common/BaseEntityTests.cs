using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.UnitTests.Common;

public class BaseEntityTests
{
    private sealed class TestEntity : BaseEntity
    {
    }

    private sealed class TestEvent : BaseEvent
    {
    }

    [Test]
    public void Domain_events_can_be_added_and_removed()
    {
        var entity = new TestEntity();
        var domainEvent = new TestEvent();

        entity.AddDomainEvent(domainEvent);
        entity.DomainEvents.ShouldContain(domainEvent);

        entity.RemoveDomainEvent(domainEvent);
        entity.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void ClearDomainEvents_removes_all_events()
    {
        var entity = new TestEntity();
        entity.AddDomainEvent(new TestEvent());
        entity.AddDomainEvent(new TestEvent());

        entity.ClearDomainEvents();

        entity.DomainEvents.ShouldBeEmpty();
    }
}
