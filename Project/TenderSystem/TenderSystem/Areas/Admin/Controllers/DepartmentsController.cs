using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TenderSystem.Areas.Admin.Models;
using TenderSystem.Data;
using TenderSystem.Data.Entities.Identity;
using TenderSystem.Infrastructure;
using TenderSystem.Services.Audit;

namespace TenderSystem.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class DepartmentsController : Controller
{
    // OWNER: Dev 3
    private readonly ApplicationDbContext _db;

    private readonly AuditService _audit;

    public DepartmentsController(ApplicationDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    // GET: the department list with search and status filter (the filter form uses GET too).
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string status = "All")
    {
        var page = await BuildPageAsync(search, status);
        return View(page);
    }

    // POST: adds a new department (Id = 0) or updates an existing one.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = "Form")] DepartmentFormViewModel form, string? search, string status = "All")
    {
        bool isNewDepartment = form.Id == 0;

        // Step 1: when editing, the department must exist.
        Department? department = null;
        if (!isNewDepartment)
        {
            department = await _db.Departments.FindAsync(form.Id);
            if (department is null) return NotFound();
        }

        // Step 2: clean and validate the form on the server.
        form.Name = form.Name?.Trim() ?? "";
        form.Code = form.Code?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(form.Name)) ModelState.AddModelError("Form.Name", "Name is required.");
        if (string.IsNullOrWhiteSpace(form.Code)) ModelState.AddModelError("Form.Code", "Code is required.");

        // The name and the code must be unique (the department being edited is ignored).
        if (ModelState.IsValid)
        {
            if (await _db.Departments.AnyAsync(d => d.Id != form.Id && d.Name == form.Name))
                ModelState.AddModelError("Form.Name", "This name is already in use.");
            if (await _db.Departments.AnyAsync(d => d.Id != form.Id && d.Code == form.Code))
                ModelState.AddModelError("Form.Code", "This code is already in use.");
        }

        if (!ModelState.IsValid)
        {
            var page = await BuildPageAsync(search, status);
            page.Form = form;
            page.OpenForm = true;
            return View("Index", page);
        }

        // Step 3: save (add or update).
        if (department is null)
        {
            department = new Department { Name = form.Name, Code = form.Code };
            _db.Departments.Add(department);
        }
        else
        {
            department.Name = form.Name;
            department.Code = form.Code;
        }

        try
        {
            await _db.SaveChangesAsync();
            if (isNewDepartment)
            {
                await _audit.LogAsync("Created", "Department", department.Id.ToString(), department.Name);
                TempData["DepartmentSuccess"] = "Department added.";
            }
            else
            {
                await _audit.LogAsync("Updated", "Department", department.Id.ToString(), department.Name);
                TempData["DepartmentSuccess"] = "Department updated.";
            }
            return RedirectToAction(nameof(Index), new { search, status });
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not save the department. Check that its name and code are unique.");
            var page = await BuildPageAsync(search, status);
            page.Form = form;
            page.OpenForm = true;
            return View("Index", page);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive, bool? expectedIsActive, string? search, string status = "All")
    {
        // Step 1: validate the request.
        if (id <= 0) return NotFound();
        if (!expectedIsActive.HasValue || expectedIsActive.Value == isActive) return BadRequest();
        try
        {
            // Step 2: change the status only if it is still what the page showed (expectedIsActive).
            // This single UPDATE is atomic, so two Admins cannot overwrite each other.
            var updated = await _db.Departments
                .Where(department => department.Id == id && department.IsActive == expectedIsActive.Value)
                .ExecuteUpdateAsync(setters => setters.SetProperty(department => department.IsActive, isActive));

            // Step 3: tell the Admin what happened.
            if (updated == 1)
            {
                string action = isActive ? "Activated" : "Deactivated";
                await _audit.LogAsync(action, "Department", id.ToString());
                TempData["DepartmentSuccess"] = isActive ? "Department reactivated." : "Department deactivated.";
            }
            else
            {
                bool departmentExists = await _db.Departments.AnyAsync(department => department.Id == id);
                if (!departmentExists) return NotFound();
                TempData["DepartmentError"] = "This department's status changed. Refresh the list and try again.";
            }
        }
        catch (DbUpdateException)
        {
            TempData["DepartmentError"] = "Could not update the department status.";
        }
        return RedirectToAction(nameof(Index), new { search, status });
    }

    private async Task<DepartmentsPageViewModel> BuildPageAsync(string? search, string status)
    {
        search = search?.Trim();
        if (status is not ("Active" or "Inactive")) status = "All";

        var counts = await _db.Departments.AsNoTracking()
            .GroupBy(d => 1)
            .Select(group => new
            {
                Total = group.Count(),
                Active = group.Count(d => d.IsActive),
                Members = group.Sum(d => d.AspNetUsers.Count)
            })
            .FirstOrDefaultAsync();

        var query = _db.Departments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(d => d.Name.Contains(search) || d.Code.Contains(search));
        if (status == "Active") query = query.Where(d => d.IsActive);
        if (status == "Inactive") query = query.Where(d => !d.IsActive);

        return new DepartmentsPageViewModel
        {
            TotalCount = counts?.Total ?? 0,
            ActiveCount = counts?.Active ?? 0,
            InactiveCount = (counts?.Total ?? 0) - (counts?.Active ?? 0),
            TotalMembers = counts?.Members ?? 0,
            Search = search,
            Status = status,
            Departments = await query.OrderByDescending(d => d.Id)
                .Select(d => new DepartmentRowViewModel
                {
                    Id = d.Id,
                    Name = d.Name,
                    Code = d.Code,
                    IsActive = d.IsActive,
                    MembersCount = d.AspNetUsers.Count
                }).ToListAsync()
        };
    }
}
