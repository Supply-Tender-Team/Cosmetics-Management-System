namespace TenderSystem.Areas.Admin.Models;

public class DepartmentsPageViewModel
{
    public int TotalCount { get; set; }
    public int ActiveCount { get; set; }
    public int InactiveCount { get; set; }
    public int TotalMembers { get; set; }
    public string? Search { get; set; }
    public string Status { get; set; } = "All";
    public List<DepartmentRowViewModel> Departments { get; set; } = [];
    public DepartmentFormViewModel Form { get; set; } = new();
    public bool OpenForm { get; set; }
}

public class DepartmentRowViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public bool IsActive { get; set; }
    public int MembersCount { get; set; }
}
