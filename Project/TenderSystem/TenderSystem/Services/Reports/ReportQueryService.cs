using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TenderSystem.Areas.Shared.Models.Reports;
using TenderSystem.Data;

namespace TenderSystem.Services.Reports;

// Partial files are sections of this same service, not separate service instances.
public partial class ReportQueryService
{
    public const int ExportLimit = 5000;
    private readonly ApplicationDbContext _db;
    public ReportQueryService(ApplicationDbContext db) { _db = db; }

    public async Task<ReportPageViewModel?> ReadAsync(ClaimsPrincipal user, ReportFilterViewModel filter, bool export, CancellationToken ct)
    {
        // Step 1: identify the viewer and choose only from report types allowed for their roles.
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(userId)) return null;
        var model = new ReportPageViewModel { Filter = filter, Options = GetOptions(user),
            GeneratedBy = user.FindFirst("FullName")?.Value ?? user.Identity.Name ?? "Signed-in user" };
        model.Selected = string.IsNullOrEmpty(filter.Type) ? model.Options.FirstOrDefault() : model.Options.FirstOrDefault(o => o.Key == filter.Type);
        if (model.Selected == null) return model.Options.Count == 0 && string.IsNullOrEmpty(filter.Type) ? model : null;
        filter.Type = model.Selected.Key;
        var isAdminReport = filter.Type.StartsWith("admin-", StringComparison.Ordinal);
        // Step 2: discard unsupported filters, remove duplicates and validate dates/sort/selection values.
        NormalizeAdditionalFilters(model.Selected, filter);
        if (!model.Selected.HasDate) { filter.From = null; filter.To = null; }
        if (!model.Selected.HasDate && filter.Sort is "newest" or "oldest") filter.Sort = "reference";
        if (!new[] { "newest", "oldest", "reference", "status", "value" }.Contains(filter.Sort)
            || (filter.Sort == "value" && !model.Selected.HasAmount)) filter.Sort = "newest";
        if (!Validator.TryValidateObject(filter, new ValidationContext(filter), new List<ValidationResult>(), true)
            || filter.From > filter.To || filter.To?.Year >= 9999
            || filter.DepartmentIds.Any(id => id <= 0) || filter.SupplierIds.Any(id => id <= 0)
            || filter.TenderNumbers.Any(value => string.IsNullOrWhiteSpace(value) || value.Length > 40)
            || filter.Statuses.Any(value => string.IsNullOrWhiteSpace(value) || value.Length > 40))
        { model.Error = "Choose valid report options and a date range with From before or equal to To."; return model; }
        filter.Search = filter.Search?.Trim(); filter.TenderNumber = filter.TenderNumber?.Trim();
        // Step 3: build the report-specific SQL query, including its role/owner scope, before applying filters.
        var query = CreateQuery(model.Selected.Key, userId, filter);
        // Step 4: load related choices and apply the selected report filters.
        if (isAdminReport)
        {
            await LoadAdditionalFilterChoicesAsync(model, query, ct);
            query = ApplySimpleAdminFilters(query, model);
        }
        else
        {
            await LoadTreeChoicesAsync(model, query, ct);
            query = ApplyTreeFilters(query, model);
        }
        // Step 5: count all matching rows and calculate summaries before taking a single display page.
        SetAppliedFilters(model);
        model.TotalCount = await query.CountAsync(ct);
        await LoadBreakdownAsync(model, query, ct);
        await LoadRequirementInsightsAsync(model, query, ct);
        if (export && model.TotalCount > ExportLimit) { model.Error = "More than 5,000 records match. Narrow your filters before exporting."; return model; }
        // Keep each currency total separate; totals cover the full filtered result, not the current page.
        if (model.Selected.HasAmount)
            model.Totals = (await query.Where(r => r.Amount.HasValue).GroupBy(r => r.Currency)
                .Select(g => new { Currency = g.Key, Amount = g.Sum(r => r.Amount!.Value) }).ToListAsync(ct)).ToDictionary(r => r.Currency, r => r.Amount);
        // Step 6: clamp the page number and select a stable sort order.
        filter.Page = Math.Min(filter.Page, model.PageCount);
        var sorted = filter.Sort switch
        {
            "oldest" => query.OrderBy(r => r.OccurredAt),
            "reference" => query.OrderBy(r => r.Reference),
            "status" => query.OrderBy(r => r.Status),
            "value" when model.Selected.HasAmount => query.OrderByDescending(r => r.Amount),
            _ => query.OrderByDescending(r => r.OccurredAt)
        };
        // Screen: Skip/Take 25 rows. Export: start at zero and load all matches up to the 5,000-row limit.
        model.Rows = await sorted.ThenBy(r => r.Reference).ThenBy(r => r.RecordId)
            .Skip(export ? 0 : (filter.Page - 1) * model.PageSize).Take(export ? ExportLimit + 1 : model.PageSize).ToListAsync(ct);
        if (model.Rows.Count > ExportLimit) { model.Rows.Clear(); model.Error = "More than 5,000 records match. Narrow your filters before exporting."; return model; }
        // Step 7: format report-specific row labels and enrich only the authorized result rows with details.
        if (filter.Type == "users") await FillUserRolesAsync(model.Rows, ct);
        foreach (var row in model.Rows)
        {
            if (filter.Type is "tenders" or "admin-tenders" or "admin-no-offers") row.Detail = "Deadline: " + row.SecondaryDate?.ToString("dd MMM yyyy") + "; " + row.Count + " invitations / " + row.SecondCount + " submitted offers";
            if (filter.Type == "admin-supplier-activity") row.Detail = row.Count + " invited / " + row.SecondCount + " participated / " + row.ReadyCount + " awarded tenders";
            if (filter.Type is "admin-offers" or "admin-excluded-offers") row.Detail = row.TenderNumber + " / " + row.TenderStatus + " / " + row.Compliance;
            if (filter.Type == "my-invitations") row.Detail = "Expires: " + row.SecondaryDate?.ToString("dd MMM yyyy") + "; " + (row.ThirdDate.HasValue ? "Responded: " + row.ThirdDate.Value.ToString("dd MMM yyyy") : "No response yet");
            if (filter.Type == "manager-decisions") row.Detail = row.SecondaryDate.HasValue && row.OccurredAt >= row.SecondaryDate
                ? Math.Floor((row.OccurredAt!.Value - row.SecondaryDate.Value).TotalDays) + " day(s) after submission" : "Duration not available";
        }
        if (isAdminReport)
        {
            await FillAdminBusinessDetailsAsync(filter.Type, userId, model.Rows, ct);
            await FillRequirementDetailsAsync(filter.Type, model.Rows, ct);
        }
        else {
            await FillRecordDetailsAsync(filter.Type, userId, model.Rows, ct);
            if (filter.Type.StartsWith("committee-", StringComparison.Ordinal)) await FillRequirementDetailsAsync(filter.Type, model.Rows, ct);
        }
        // Step 8: return one ViewModel for the table, summaries, pagination and export writers.
        return model;
    }

    private async Task FillUserRolesAsync(List<ReportRecordViewModel> rows, CancellationToken ct)
    {
        var ids = rows.Select(r => r.RecordId).ToList();
        var roles = await _db.UserRoles.AsNoTracking().Where(r => ids.Contains(r.UserId))
            .Join(_db.Roles.AsNoTracking(), r => r.RoleId, role => role.Id, (r, role) => new { r.UserId, role.Name }).ToListAsync(ct);
        foreach (var row in rows) row.Detail = string.Join(", ", roles.Where(r => r.UserId == row.RecordId).Select(r => r.Name)) + "; Last sign-in: " + (row.SecondaryDate?.ToString("dd MMM yyyy HH:mm") ?? "Never recorded");
    }
}
