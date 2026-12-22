using DKNet.EfCore.Specifications.Extensions;
using DKNet.EfCore.Specifications.Repositories;
using Minimal.AppServices.ManualSample.V1.Specs;

namespace Minimal.AppServices.ManualSample.V1.Actions;

/// <summary>
/// Command that cancels an existing purchase order.
/// </summary>
public sealed record CancelPurchaseOrderRequest : Fluents.Requests.IWitResponse<PurchaseOrderDto>
{
    #region Properties

    /// <summary>
    /// Gets or sets the identity of the acting user. Overwritten by <c>AddContextualRequestPopulation</c> from
    /// the caller's <see cref="ClaimTypes.Name" /> claim before validation and before the handler runs — a
    /// payload value is never trusted (R1). Exempt from the input-safety guard: the value is the login name, not
    /// caller text.
    /// </summary>
    [FromClaim(ClaimTypes.Name)]
    [InputSafetyExempt]
    public string? ByUser { get; set; }

    public required Guid Id { get; init; }

    #endregion
}

internal sealed class CancelPurchaseOrderCommandHandler(IRepositorySpec repository, IMapper mapper)
    : Fluents.Requests.IHandler<CancelPurchaseOrderRequest, PurchaseOrderDto>
{
    #region Methods

    public async Task<IResult<PurchaseOrderDto>> OnHandle(
        CancelPurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.ByUser))
        {
            return Result.Fail<PurchaseOrderDto>("The caller is not authenticated.");
        }

        var order = await repository.FirstOrDefaultAsync(new SpecGetPurchaseOrder(request.Id), cancellationToken);

        if (order is null)
        {
            return Result.Fail<PurchaseOrderDto>(new NotFoundError($"The purchase order {request.Id} was not found."));
        }

        var changed = order.Cancel(request.ByUser);

        if (changed.IsFailed)
        {
            return Result.Fail<PurchaseOrderDto>(changed.Errors.Select(e =>
                new Error(e.Message).WithMetadata("Code", PreconditionCodes.PurchaseOrderAlreadyCancelled)));
        }

        return Result.Ok(mapper.Map<PurchaseOrderDto>(order));
    }

    #endregion
}
