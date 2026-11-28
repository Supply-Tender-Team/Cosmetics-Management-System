using TenderSystem.Data.Entities.Identity;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TenderSystem.Infrastructure;

namespace TenderSystem.Areas.Sourcing.Models;

public class TenderSetup
{
    public const string FinancialAssessment = "Financial assessment (lowest eligible price suggested)";
    public const string FinancialGuidance = "The committee may give the lowest eligible price full financial points and award fewer points to higher-priced offers. The committee decides which method to use and enters the scores.";

    // The four committee positions (labels and seat codes live in CommitteePositions). The first one is the Department Manager
    // of the request's department; the other three are put in place by the Admin (Admin > Evaluation committee).
    public static readonly (string Title, string Code)[] Seats =
        CommitteePositions.All.Select(position => (position.Title, position.Code)).ToArray();

    public int RequestId { get; set; }
    [BindNever]
    public bool RequiresTopCommittee { get; set; } = true;
    [Required, StringLength(200)]
    public string Title { get; set; } = "";
    [Required]
    public string Description { get; set; } = "";
    [Required]
    public string Terms { get; set; } = "";
    [Required]
    public DateTime? Deadline { get; set; }
    public DateTime? RequestTargetDate { get; set; }
    public DateTime? RequestSubmittedAt { get; set; }
    [BindNever]
    public decimal TechnicalWeight { get; set; }
    [BindNever]
    public decimal FinancialWeight { get; set; }
    public bool HasValidAllocation => TechnicalWeight >= 0 && FinancialWeight > 0 && TechnicalWeight + FinancialWeight == 100;
    public string RequestReason { get; set; } = "";
    public string EvaluationFocus { get; set; } = "";
    public string DepartmentName { get; set; } = "";
    public string RequestNumber { get; set; } = "";
    public string? SupplierCategory { get; set; }
    public int[] SupplierIds { get; set; } = [];
    public List<SelectListItem> Suppliers { get; set; } = [];
    public List<string> SupplierCategories { get; set; } = [];
    public List<TenderQuestion> Questions { get; set; } = [];
    public IReadOnlyList<TenderSystem.Data.Entities.Requests.PurchaseRequisitionItem> RequestItems { get; set; } = [];
    public string? DepartmentReviewerId { get; set; }
    public List<SelectListItem> Requests { get; set; } = [];
    public List<SelectListItem> DepartmentReviewers { get; set; } = [];
    public ApplicationUser?[] FixedReviewers { get; set; } = [];
    public bool CommitteeReady => DepartmentReviewers.Count > 0
        && FixedReviewers.Length == Seats.Length - 1
        && FixedReviewers.All(member => member is not null);
}

public class TenderQuestion
{
    [Required, StringLength(150)]
    public string Name { get; set; } = "";
    [Range(typeof(decimal), "0.01", "100")]
    public decimal Weight { get; set; }
}

public record TenderOfferScore(string Supplier, decimal Price, string Currency, decimal?[] Technical, decimal? Average, decimal? Financial, decimal? Total);
