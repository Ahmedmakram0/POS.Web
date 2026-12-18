namespace POS.Web.Services.Sales;

public static class DiscountViolationKinds
{
    public const string BelowMinimumPrice = "BelowMinimumPrice";
    public const string ExceedsMaxDiscount = "ExceedsMaxDiscount";
}

public record DiscountViolation(int ProductId, string ProductName, string Kind, string Message);

/// <summary>
/// Thrown when one or more sale lines exceed the cashier's discount authority and the sale
/// did not include a valid manager approval. Carries the structured violations for the POS UI.
/// </summary>
public class DiscountApprovalRequiredException(IReadOnlyList<DiscountViolation> violations)
    : Exception(string.Join(" ", violations.Select(v => v.Message)))
{
    public IReadOnlyList<DiscountViolation> Violations { get; } = violations;
}
