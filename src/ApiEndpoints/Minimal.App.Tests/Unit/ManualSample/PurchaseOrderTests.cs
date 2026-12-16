using Minimal.Domains.Features.ManualSample.Entities;

namespace Minimal.App.Tests.Unit.ManualSample;

public class PurchaseOrderTests
{
    #region Methods

    [Fact]
    public void Ctor_ShouldSetPropertiesAndInitialStatus()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 250.00m, "alice");

        order.CustomerName.ShouldBe("Acme Pte Ltd");
        order.Amount.ShouldBe(250.00m);
        order.Status.ShouldBe(PurchaseOrderStatus.Placed);
        order.CreatedBy.ShouldBe("alice");
        order.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Ctor_ShouldAssignVersion7Id()
    {
        var first = new PurchaseOrder("Acme Pte Ltd", 250.00m, "alice");
        var second = new PurchaseOrder("Acme Pte Ltd", 250.00m, "alice");

        first.Id.ShouldNotBe(Guid.Empty);
        first.Id.Version.ShouldBe(7);
        second.Id.Version.ShouldBe(7);
        second.Id.ShouldNotBe(first.Id);
    }

    [Fact]
    public void Ctor_ShouldRaisePurchaseOrderCreatedEvent_WithMatchingPayload()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 250.00m, "alice");

        var (events, _) = order.GetEvents();
        var raised = events.OfType<PurchaseOrderCreatedEvent>().Single();

        raised.Id.ShouldBe(order.Id);
        raised.CustomerName.ShouldBe("Acme Pte Ltd");
        raised.Amount.ShouldBe(250.00m);
    }

    [Fact]
    public void RehydrationCtor_UsedByStaticSeeding_ShouldNotRaiseCreatedEvent()
    {
        var id = Guid.NewGuid();

        var order = new PurchaseOrder(id, "Acme Pte Ltd", 1250.00m, "System");

        order.Id.ShouldBe(id);
        order.CreatedBy.ShouldBe("System");
        var (events, eventTypes) = order.GetEvents();
        events.ShouldBeEmpty();
        eventTypes.ShouldBeEmpty();
    }

    [Fact]
    public void Ctor_ShouldLeaveOwnedByEmpty_ForDataOwnerHookToStampFromTheCaller()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 250.00m, "alice");

        order.OwnedBy.ShouldBe(string.Empty);
    }

    [Fact]
    public void RehydrationCtor_UsedByStaticSeeding_ShouldOwnTheOrderAsTheSeedingUser()
    {
        var order = new PurchaseOrder(Guid.NewGuid(), "Acme Pte Ltd", 1250.00m, "System");

        order.OwnedBy.ShouldBe("System");
    }

    [Fact]
    public void ChangeAmount_ShouldUpdateAmount_AndStampUpdatedBy()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 100m, "alice");

        var result = order.ChangeAmount(999.99m, "bob");

        result.IsSuccess.ShouldBeTrue();
        order.Amount.ShouldBe(999.99m);
        order.UpdatedBy.ShouldBe("bob");
    }

    [Fact]
    public void Cancel_ShouldSetStatusCancelled_AndStampUpdatedBy()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 100m, "alice");

        var result = order.Cancel("bob");

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(PurchaseOrderStatus.Cancelled);
        order.UpdatedBy.ShouldBe("bob");
    }

    [Fact]
    public void ChangeAmount_ShouldFail_WhenOrderIsCancelled()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 100m, "alice");
        order.Cancel("bob");

        var result = order.ChangeAmount(999.99m, "carol");

        result.IsFailed.ShouldBeTrue();
        result.Errors.Single().Message.ShouldBe($"The purchase order {order.Id} is already cancelled.");
        order.Amount.ShouldBe(100m);
        order.Status.ShouldBe(PurchaseOrderStatus.Cancelled);
        order.UpdatedBy.ShouldBe("bob");
    }

    [Fact]
    public void Cancel_ShouldFail_WhenAlreadyCancelled()
    {
        var order = new PurchaseOrder("Acme Pte Ltd", 100m, "alice");
        order.Cancel("bob");

        var result = order.Cancel("carol");

        result.IsFailed.ShouldBeTrue();
        result.Errors.Single().Message.ShouldBe($"The purchase order {order.Id} is already cancelled.");
        order.Amount.ShouldBe(100m);
        order.Status.ShouldBe(PurchaseOrderStatus.Cancelled);
        order.UpdatedBy.ShouldBe("bob");
    }

    #endregion
}
