using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>The order life cycle approved in D29: only these moves exist.</summary>
public class OrderWorkflowTests
{
    [TestCase(OrderStatus.Pending, new[] { OrderStatus.Confirmed, OrderStatus.Cancelled })]
    [TestCase(OrderStatus.Confirmed, new[] { OrderStatus.Preparing, OrderStatus.Cancelled })]
    [TestCase(OrderStatus.Preparing, new[] { OrderStatus.Shipped, OrderStatus.Cancelled })]
    [TestCase(OrderStatus.Shipped, new[] { OrderStatus.Delivered, OrderStatus.Returned })]
    [TestCase(OrderStatus.Delivered, new[] { OrderStatus.Returned })]
    [TestCase(OrderStatus.Cancelled, new OrderStatus[0])]
    [TestCase(OrderStatus.Returned, new OrderStatus[0])]
    public void Each_status_has_exactly_its_approved_next_steps(OrderStatus from, OrderStatus[] expected)
    {
        OrderWorkflow.NextStatuses(from).ShouldBe(expected);

        foreach (var to in Enum.GetValues<OrderStatus>())
        {
            OrderWorkflow.CanMove(from, to).ShouldBe(expected.Contains(to), $"{from} → {to}");
        }
    }

    [Test]
    public void Every_status_has_a_french_label()
    {
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            OrderWorkflow.Label(status).ShouldNotBe(status.ToString());
        }
    }
}
