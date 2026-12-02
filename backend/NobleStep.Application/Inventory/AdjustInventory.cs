namespace NobleStep.Application.Inventory;

public sealed record AdjustmentRequest(int ProductId, int VariantId, int PhysicalCount, int ExpectedAvailable,
    string Reason, int UserId, string Key);
public sealed record AdjustmentResult(string Code, int? OldAvailable = null, int? NewAvailable = null, int? Reserved = null);
public interface IInventoryAdjustments
{
    Task<AdjustmentResult> ApplyAsync(AdjustmentRequest request, CancellationToken cancellationToken);
}

public sealed class AdjustInventory(IInventoryAdjustments repository)
{
    public Task<AdjustmentResult> ExecuteAsync(AdjustmentRequest request, CancellationToken ct = default)
    {
        if (request.ProductId <= 0 || request.VariantId <= 0 || request.UserId <= 0 ||
            request.PhysicalCount is < 0 or > 10000 || request.ExpectedAvailable < 0 ||
            string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 160 ||
            !Guid.TryParse(request.Key, out _))
            return Task.FromResult(new AdjustmentResult("invalid_input"));
        return repository.ApplyAsync(request with { Reason = request.Reason.Trim(), Key = Guid.Parse(request.Key).ToString("N") }, ct);
    }
}
