using DotNetEnv;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TenderSystem.Data.Entities.Collaboration;
using TenderSystem.Data.Entities.Identity;
using TenderSystem.Infrastructure;

namespace TenderSystem.Data.Seed;

/// <summary>
/// Tidies the OLD demo accounts of the earlier seeders (DEMO, LAB, the test accounts), so the user list looks real next to the showcase story:
///   1. real names and job titles instead of "LAB Sourcing Reviewer" (the e-mail, the password, the role and the department are never changed,
///      so nothing that depends on those accounts breaks);
///   2. real company and contact names instead of "LAB Packaging 1" / "Demo Supplier 2";
///   3. the old Evaluation Committee and Top Committee demo accounts are switched off (never deleted), so the only active committee accounts are the
///      people of the story. This one is skipped while SEED_DEMO_DATA=true, because the LAB seed stops the application when one of its accounts is inactive;
///   4. a fixed committee position of the Admin page that still belongs to an old demo account is given to the person of the story.
/// It never touches an account that is not one of the old demo accounts, and it does nothing when everything is already tidy.
/// </summary>
public static partial class DemoDataSeeder
{
    // email, real name, job title: the people behind the old demo accounts
    private static readonly (string Email, string Name, string Title)[] OldDemoPeople =
    [
        ("requester@lumiere.local", "Lina Haddad", "Packaging Planner"),
        ("officer@lumiere.local", "Omar Khalil", "Sourcing Officer"),
        ("manager@lumiere.local", "Samer Odeh", "Sourcing Manager"),
        ("evaluator@lumiere.local", "Layla Nasser", "Quality Evaluator"),
        ("demo-department-manager@lumiere.local", "Tariq Barakat", "Department Manager"),
        ("demo-sourcing-representative@lumiere.local", "Maha Qasem", "Sourcing Department Representative"),
        ("financial@demo.local", "Dina Abu-Khalil", "Department Financial Officer"),
        ("top@lumiere.local", "Hassan Al-Qudah", "Committee Member"),
        ("lab.department@demo.local", "Rashed Alami", "Department Manager"),
        ("lab.officer@demo.local", "Reem Tamimi", "Sourcing Officer"),
        ("lab.technical@demo.local", "Yazan Abu-Odeh", "Sourcing Department Representative"),
        ("lab.financial@demo.local", "Hala Masri", "Financial Manager"),
        ("lab.manager@demo.local", "Faris Daoud", "Sourcing Manager"),
        ("lab.sourcing@demo.local", "Lama Zureiqat", "Department Financial Officer"),
        ("lab.top1@demo.local", "Nadia Farouk", "Committee Member"),
        ("lab.top2@demo.local", "Walid Jaber", "Committee Member"),
        ("lab.top3@demo.local", "Sahar Mubarak", "Committee Member"),
    ];

    // email of the old supplier account, company, contact person, city
    private static readonly (string Email, string Company, string Contact, string City)[] OldDemoSuppliers =
    [
        ("supplier2@demo.local", "Orient Glass Packaging", "Hani Obeidat", "Amman"),
        ("supplier3@demo.local", "Nile Cartons Co.", "Suha Zoubi", "Zarqa"),
        ("lab.supplier1@demo.local", "Jerash Closures Factory", "Tamer Khasawneh", "Jerash"),
        ("lab.supplier2@demo.local", "Amman Tube Works", "Dalia Shami", "Amman"),
        ("lab.supplier3@demo.local", "Madaba Label Printing", "Bassam Ghunaimat", "Madaba"),
        ("lab.supplier4@demo.local", "Karak Plastics Industries", "Maysoon Hijazi", "Karak"),
    ];

    private static bool IsOldDemoEmail(string? email) => email != null
        && (email.EndsWith("@lumiere.local", StringComparison.OrdinalIgnoreCase) || email.EndsWith("@demo.local", StringComparison.OrdinalIgnoreCase)
            || email.EndsWith("@bottlepro.local", StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns how many things were changed (0 = already tidy). The tests call this directly.</summary>
    /// <param name="retireOldCommittees">switch off the old Evaluation Committee and Top Committee demo accounts</param>
    public static async Task<int> TidyDemoAccountsAsync(ApplicationDbContext db, UserManager<ApplicationUser> users, ShowcaseCast cast, bool retireOldCommittees)
    {
        var inStory = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var person in cast.Requesters.Concat([cast.Officer, cast.Manager]).Concat(cast.Committee).Concat(cast.Top ?? [])) inStory.Add(person.Email);
        foreach (var email in cast.SupplierEmails) inStory.Add(email);
        var changes = 0;

        // 1. real names and job titles
        foreach (var (email, name, title) in OldDemoPeople)
        {
            var user = inStory.Contains(email) ? null : await users.FindByEmailAsync(email);
            if (user == null || (user.FullName == name && user.JobTitle == title)) continue;
            user.FullName = name;
            user.JobTitle = title;
            await users.UpdateAsync(user);
            changes++;
        }

        // 2. real companies and contacts
        foreach (var (email, company, contact, city) in OldDemoSuppliers)
        {
            var user = inStory.Contains(email) ? null : await users.FindByEmailAsync(email);
            var profile = user == null ? null : await db.SupplierProfiles.FirstOrDefaultAsync(p => p.UserId == user.Id);
            if (user == null || profile == null || (profile.CompanyName == company && profile.ContactPerson == contact)) continue;
            user.FullName = contact;
            await users.UpdateAsync(user);
            profile.CompanyName = company;
            profile.ContactPerson = contact;
            profile.City = city;
            profile.Address = "Industrial area, " + city;
            changes++;
        }
        await db.SaveChangesAsync();

        // 3. the old committee accounts are switched off (an account with another role as well is left alone)
        if (retireOldCommittees)
            foreach (var role in new[] { Roles.EvaluationCommittee, Roles.TopCommittee })
                foreach (var user in await users.GetUsersInRoleAsync(role))
                    if (user.IsActive && IsOldDemoEmail(user.Email) && !inStory.Contains(user.Email!) && (await users.GetRolesAsync(user)).Count == 1)
                    {
                        user.IsActive = false;
                        await users.UpdateAsync(user);
                        changes++;
                    }

        // 4. the fixed positions of the Admin page: an old demo account is replaced by the person of the story
        (string Code, ShowcasePerson Person)[] positions =
        [
            (Statuses.CommitteeRole.SourcingManager, cast.Committee[1]), (Statuses.CommitteeRole.Technical, cast.Committee[2]), (Statuses.CommitteeRole.Financial, cast.Committee[3]),
        ];
        foreach (var (code, person) in positions)
        {
            var row = await db.StandingCommitteeMembers.Include(s => s.User).FirstOrDefaultAsync(s => s.PositionCode == code);
            var wanted = await users.FindByEmailAsync(person.Email);
            if (row == null || wanted == null || row.UserId == wanted.Id || !IsOldDemoEmail(row.User.Email)) continue;
            if (await db.StandingCommitteeMembers.AnyAsync(s => s.UserId == wanted.Id)) continue;
            row.User = wanted;
            row.UpdatedAt = DateTime.UtcNow;
            changes++;
        }

        if (changes > 0)
            db.AuditLogs.Add(new AuditLog { Action = "DemoShowcaseTidied", EntityName = "Showcase", EntityId = "lumiere-story", CreatedAt = DateTime.UtcNow,
                NewValues = $"{changes} old demo account(s) or committee position(s) updated: real names, companies, old committees switched off." });
        await db.SaveChangesAsync();
        return changes;
    }
}
