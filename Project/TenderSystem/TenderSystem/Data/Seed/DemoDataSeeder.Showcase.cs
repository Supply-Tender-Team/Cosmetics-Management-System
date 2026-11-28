using System.Text;
using DotNetEnv;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TenderSystem.Areas.Evaluation.Services;
using TenderSystem.Data.Entities.Bids;
using TenderSystem.Data.Entities.Collaboration;
using TenderSystem.Data.Entities.Evaluation;
using TenderSystem.Data.Entities.Identity;
using TenderSystem.Data.Entities.Requests;
using TenderSystem.Data.Entities.Tenders;
using TenderSystem.Infrastructure;

namespace TenderSystem.Data.Seed;

/// <summary>
/// THE SHOWCASE STORY (for presenting the system): a cosmetics company, Lumiere, buying bottles, tubes, jars and cartons.
/// Every stage of the process has one request or tender that is waiting for exactly ONE step, so each part can be shown live:
///   a draft request to submit, a request to review, a returned request to fix, an approved request to turn into a tender,
///   a draft tender to publish, invitations to accept, an offer to submit, offers to check, offers to send to the committee,
///   an evaluation that lacks one member, a vote that lacks one vote, a report to send to the Manager, a report for the Manager to approve,
///   a Top Committee that lacks one vote, a finished award, and a supplier registration for the Admin to approve.
/// WHO the people are: the project team (DefaultShowcaseCast, in DemoDataSeeder.ShowcaseTeam.cs). A file App_Data/showcase-accounts.csv
/// (git ignores App_Data) replaces them without touching the code; FictionalShowcaseCast is a made-up team used by the tests. How to use it: SEED_SHOWCASE=true in .env (Development only). It adds data once
/// (marker: one audit row) and never changes anything afterwards. The story is described in Data/Seed/SHOWCASE-STORY.md.
/// </summary>
public static partial class DemoDataSeeder
{
    // The standard financial question of every tender made on the Create Tender screen (the committee page shows the "lowest price" hint for it).
    private const string FinancialAssessmentName = "Financial assessment (lowest eligible price suggested)";
    private const string ShowcaseAuditAction = "DemoShowcaseSeeded";

    /// <param name="Department">the NAME of a department (for example "IT" or "Packaging")</param>
    public sealed record ShowcasePerson(string Email, string Name, string Department, string JobTitle);

    /// <param name="Requesters">one or two requesters; the first one is the requester of every tender</param>
    /// <param name="Committee">exactly four, in this order: Department Manager (must work in the department of the first requester),
    /// Department Financial Officer, Sourcing Department Representative, Financial Manager. The last one is the member who is still missing a step.</param>
    /// <param name="Top">exactly four Top Committee members (the first one casts the last vote), or null to reuse the Top Committee accounts that exist</param>
    /// <param name="SupplierEmails">up to six e-mails that become the first approved supplier companies; the rest of the companies use made-up addresses</param>
    public sealed record ShowcaseCast(ShowcasePerson[] Requesters, ShowcasePerson Officer, ShowcasePerson Manager, ShowcasePerson[] Committee,
        ShowcasePerson[]? Top, string[] SupplierEmails);

    /// <summary>A made-up team (the old test accounts keep their e-mail and password and only get a real name). Used by the tests; no real addresses.</summary>
    public static ShowcaseCast FictionalShowcaseCast { get; } = new(
        Requesters:
        [
            new("requester@lumiere.local", "Lina Haddad", "Packaging", "Packaging Planner"),
            new("khaled.mansour@lumiere.local", "Khaled Mansour", "Marketing", "Marketing Coordinator"),
        ],
        Officer: new("officer@lumiere.local", "Omar Khalil", "Sourcing", "Sourcing Officer"),
        Manager: new("manager@lumiere.local", "Samer Odeh", "Sourcing", "Sourcing Manager"),
        Committee:
        [
            new("demo-department-manager@lumiere.local", "Tariq Barakat", "Packaging", "Department Manager"),
            new("financial@demo.local", "Dina Abu-Khalil", "Finance", "Department Financial Officer"),
            new("demo-sourcing-representative@lumiere.local", "Maha Qasem", "Sourcing", "Sourcing Department Representative"),
            new("rami.shawabkeh@lumiere.local", "Rami Shawabkeh", "Finance", "Financial Manager"),
        ],
        Top: null,
        SupplierEmails: []);

    private static readonly string[] DefaultSupplierEmails =
        ["ziad@petraglass.example", "rania@ammanpack.example", "mahmoud@jvclosures.example", "fadi@zarqaplastics.example", "lubna@aqabacarton.example", "osama@levantlabels.example"];

    private sealed record ShowcaseItem(string Name, decimal Quantity, string Unit, string Specification);

    /// <param name="Stage">draft, invited, offering, check, toSend, scoring, voting, report, manager, topvote or awarded</param>
    /// <param name="Suppliers">which companies (index in the company list) are invited, in the order of Prices</param>
    /// <param name="Prices">price per unit of every item, per offer (two decimals: the database keeps two)</param>
    private sealed record ShowcasePlan(string Stage, string Title, string Description, decimal Estimate, ShowcaseItem[] Items, int[] Suppliers, decimal[][] Prices);

    private sealed record ShowcaseCompany(string Email, string Contact, string Company, string City, string Country, string Category, string Status);

    private static ShowcaseItem Item(string name, decimal quantity, string unit, string specification) => new(name, quantity, unit, specification);

    /// <summary>
    /// Reads the people file: a header line, then one line per person: FullName,Email,Role,Department,JobTitle (no commas inside a value).
    /// A line with the role Supplier only needs the e-mail. Lines starting with # are ignored.
    /// </summary>
    public static ShowcaseCast ParseShowcaseCast(IEnumerable<string> lines)
    {
        var rows = new List<(string Name, string Email, string Role, string Department, string Title)>();
        foreach (var raw in lines.Skip(1))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var cells = line.Split(',').Select(c => c.Trim()).ToArray();
            if (cells.Length < 3 || !cells[1].Contains('@'))
                throw new InvalidOperationException($"showcase-accounts.csv: cannot read the line \"{line}\". Use FullName,Email,Role,Department,JobTitle.");
            rows.Add((cells[0], cells[1], cells[2], cells.Length > 3 ? cells[3] : "", cells.Length > 4 ? cells[4] : ""));
        }

        ShowcasePerson[] Of(string role, int most) => rows.Where(r => r.Role.Equals(role, StringComparison.OrdinalIgnoreCase)).Take(most)
            .Select(r => new ShowcasePerson(r.Email, string.IsNullOrWhiteSpace(r.Name) ? r.Email.Split('@')[0] : r.Name, r.Department, r.Title)).ToArray();

        var requesters = Of(Roles.Requester, 2);
        var officers = Of(Roles.SourcingOfficer, 1);
        var managers = Of(Roles.SourcingManager, 1);
        var committee = Of(Roles.EvaluationCommittee, 4);
        var top = Of(Roles.TopCommittee, 4);
        if (requesters.Length == 0 || officers.Length == 0 || managers.Length == 0)
            throw new InvalidOperationException("showcase-accounts.csv needs at least one Requester, one SourcingOfficer and one SourcingManager.");
        if (committee.Length < 4) throw new InvalidOperationException("showcase-accounts.csv needs four EvaluationCommittee people.");
        if (top.Length is > 0 and < 4) throw new InvalidOperationException("showcase-accounts.csv needs four TopCommittee people (or none).");
        foreach (var person in requesters.Concat(officers).Concat(managers).Concat(committee).Concat(top))
            if (string.IsNullOrWhiteSpace(person.Department))
                throw new InvalidOperationException("showcase-accounts.csv: " + person.Email + " needs a department.");
        var suppliers = rows.Where(r => r.Role.Equals(Roles.Supplier, StringComparison.OrdinalIgnoreCase)).Take(6).Select(r => r.Email).ToArray();
        return new ShowcaseCast(requesters, officers[0], managers[0], committee, top.Length == 0 ? null : top, suppliers);
    }

    /// <summary>Called from Program.cs after the other seeders. Never stops the application from starting.</summary>
    public static async Task SeedShowcaseAsync(IServiceProvider services, bool isDevelopment)
    {
        if (!isDevelopment || !Env.GetBool("SEED_SHOWCASE", false)) return;
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger("DemoDataSeeder");
        try
        {
            var db = services.GetRequiredService<ApplicationDbContext>();
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var password = Env.GetString("SEED_TEST_PASSWORD", string.Empty);
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Set SEED_TEST_PASSWORD in your local .env before using SEED_SHOWCASE.");
            var peopleFile = Path.Combine(services.GetRequiredService<IHostEnvironment>().ContentRootPath, "App_Data", "showcase-accounts.csv");
            var cast = File.Exists(peopleFile) ? ParseShowcaseCast(File.ReadAllLines(peopleFile)) : DefaultShowcaseCast;

            await using var transaction = await db.Database.BeginTransactionAsync();   // all or nothing
            var created = await BuildShowcaseAsync(db, users, password, DateTime.UtcNow, cast);
            // The old LAB seed stops the application when one of its accounts is inactive, so the old committees are only switched off when it is off.
            var oldSeedIsOn = Env.GetBool("SEED_DEMO_DATA", false);
            var tidied = await TidyDemoAccountsAsync(db, users, cast, retireOldCommittees: !oldSeedIsOn);
            await transaction.CommitAsync();
            if (tidied > 0) log.LogInformation("Old demo accounts tidied: {Count} change(s).", tidied);
            if (oldSeedIsOn) log.LogInformation("The old Evaluation Committee and Top Committee demo accounts stay active while SEED_DEMO_DATA=true (the old LAB seed needs them). Set SEED_DEMO_DATA=false to switch them off.");
            if (created) log.LogInformation("Showcase data created ({Source}). See Data/Seed/SHOWCASE-STORY.md for who does what.", File.Exists(peopleFile) ? "people from App_Data/showcase-accounts.csv" : "the default team");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "The showcase data could not be created; nothing was saved.");
        }
    }

    /// <summary>Builds the whole story. Returns false (and does nothing) when it already exists. The tests call this directly.</summary>
    public static async Task<bool> BuildShowcaseAsync(ApplicationDbContext db, UserManager<ApplicationUser> users, string password, DateTime now, ShowcaseCast cast)
    {
        if (await db.AuditLogs.AnyAsync(a => a.Action == ShowcaseAuditAction)) return false;
        if (cast.Committee.Length != 4) throw new InvalidOperationException("The committee needs exactly four people.");
        if (cast.Committee[0].Department != cast.Requesters[0].Department)
            throw new InvalidOperationException("The first committee person is the Department Manager and must work in the department of the first requester (" + cast.Requesters[0].Department + ").");

        var departments = await db.Departments.ToDictionaryAsync(d => d.Name, d => d.Id);

        // ---- the people (an account that exists keeps its e-mail and password; it only gets the name of the story)
        var requesters = new List<ApplicationUser>();
        foreach (var person in cast.Requesters) requesters.Add(await ShowcasePersonAsync(users, departments, person, Roles.Requester, password));
        var requester = requesters[0];
        var requester2 = requesters[^1];
        var officer = await ShowcasePersonAsync(users, departments, cast.Officer, Roles.SourcingOfficer, password);
        var manager = await ShowcasePersonAsync(users, departments, cast.Manager, Roles.SourcingManager, password);
        var committee = new List<ApplicationUser>();
        foreach (var person in cast.Committee) committee.Add(await ShowcasePersonAsync(users, departments, person, Roles.EvaluationCommittee, password));
        var top = await ShowcaseTopCommitteeAsync(users, departments, cast.Top, password);
        var adminId = (await users.GetUsersInRoleAsync(Roles.Admin)).FirstOrDefault()?.Id;

        // the four seats: the Department Manager of the requesting department, then the three fixed positions of the Admin page
        (string Code, ApplicationUser User)[] seats =
        [
            (Statuses.CommitteeRole.Department, committee[0]), (Statuses.CommitteeRole.SourcingManager, committee[1]),
            (Statuses.CommitteeRole.Technical, committee[2]), (Statuses.CommitteeRole.Financial, committee[3]),
        ];
        // The fixed positions are only filled when the Admin has not chosen yet, so a tender can be published.
        foreach (var (code, person) in seats.Skip(1))
            if (!await db.StandingCommitteeMembers.AnyAsync(s => s.PositionCode == code || s.UserId == person.Id))
                db.StandingCommitteeMembers.Add(new StandingCommitteeMember { PositionCode = code, UserId = person.Id });
        await db.SaveChangesAsync();

        // ---- the supplier companies (6 approved, 1 waiting for the Admin). The first ones use the e-mails of the people file.
        string Email(int i) => cast.SupplierEmails.ElementAtOrDefault(i) ?? DefaultSupplierEmails[i];
        ShowcaseCompany[] companies =
        [
            new(Email(0), "Ziad Haddadin", "Petra Glass Works", "Amman", "Jordan", "Packaging", Statuses.SupplierStatus.Approved),
            new(Email(1), "Rania Qawasmeh", "Amman Pack Solutions", "Amman", "Jordan", "Packaging", Statuses.SupplierStatus.Approved),
            new(Email(2), "Mahmoud Tarawneh", "Jordan Valley Closures", "Zarqa", "Jordan", "Packaging", Statuses.SupplierStatus.Approved),
            new(Email(3), "Fadi Bani Hani", "Zarqa Plastics Industries", "Zarqa", "Jordan", "Packaging", Statuses.SupplierStatus.Approved),
            new(Email(4), "Lubna Masri", "Aqaba Carton & Print", "Aqaba", "Jordan", "Packaging", Statuses.SupplierStatus.Approved),
            new(Email(5), "Osama Rababah", "Levant Label House", "Irbid", "Jordan", "Printing & Labels", Statuses.SupplierStatus.Approved),
            new("hiba@gulfaroma.example", "Hiba Khoury", "Gulf Aroma Ingredients", "Dubai", "United Arab Emirates", "Raw Materials", Statuses.SupplierStatus.Pending),
        ];
        var profiles = new List<SupplierProfile>();
        for (var i = 0; i < companies.Length; i++)
            profiles.Add(await ShowcaseSupplierAsync(db, users, companies[i], i, password, now, adminId));

        var departmentId = departments[cast.Requesters[0].Department];
        var departmentId2 = departments[cast.Requesters[^1].Department];
        var story = new ShowcaseBuilder(db, now, requester, officer, manager, seats, top, profiles.Take(6).ToList(), departmentId);

        // ---- requests that are not tenders yet: one for each step of the requester and the officer
        story.AddRequest("Amber glass dropper bottles 30 ml for the Vitamin C serum", "New serum line launching in Q1; the bottles must be ordered before the label artwork is final.",
            Statuses.RequestPriority.High, Statuses.RequestStatus.Draft, requester, departmentId, 5600, 2,
            [Item("Amber glass bottle 30 ml", 8000, "Piece", "Type III amber glass, neck 18 mm, UV protection, free of bubbles."),
             Item("Glass dropper with rubber teat", 8000, "Piece", "Black teat, 18 mm collar, calibrated pipette, no leakage when inverted.")]);

        story.AddRequest("Rigid gift boxes for the Ramadan collection", "Gift sets for the Ramadan campaign; the boxes must arrive three weeks before the launch.",
            Statuses.RequestPriority.High, Statuses.RequestStatus.Submitted, requester2, departmentId2, 9800, 1,
            [Item("Rigid gift box 24 x 18 x 8 cm", 1200, "Piece", "Matte black rigid board, magnetic flap closure, gold hot-foil logo on the lid."),
             Item("EVA foam insert, 3 compartments", 1200, "Piece", "Die-cut to hold two 100 ml bottles and one 50 ml jar.")]);

        var returned = story.AddRequest("Airless pump bottles 50 ml for the night cream", "The current jars let air in and shorten the shelf life of the night cream.",
            Statuses.RequestPriority.Medium, Statuses.RequestStatus.Returned, requester, departmentId, 7200, 6,
            [Item("Airless pump bottle 50 ml", 6000, "Piece", "PP body, matte white, piston system."),
             Item("Protective over-cap", 6000, "Piece", "Clear PET over-cap.")],
            "Please add the pump outlet size and your target price per unit, then submit it again.");

        story.AddRequest("Aluminium-lid cream jars 100 ml for the body butter", "Replaces the plastic jars; the aluminium lid is part of the new premium look.",
            Statuses.RequestPriority.Medium, Statuses.RequestStatus.Approved, requester, departmentId, 8400, 8,
            [Item("Glass jar 100 ml, frosted", 5000, "Piece", "Frosted flint glass, neck 70 mm, thick base."),
             Item("Brushed aluminium lid with liner", 5000, "Piece", "Screw lid, PE foam liner, must not scratch the jar neck.")]);

        story.AddRequest("Wooden display stands for the airport boutique", "Three oak display stands for the new airport boutique.",
            Statuses.RequestPriority.Low, Statuses.RequestStatus.Rejected, requester2, departmentId2, 4500, 20,
            [Item("Oak display stand 120 cm", 3, "Piece", "Solid oak, three shelves, brass fittings.")],
            "Rejected: shop furniture is a Marketing capital budget item and is not bought through production sourcing.");
        await story.SaveAsync();

        story.Notify(officer.Id, "RequestSubmitted", "Request waiting for review", $"{requester2.FullName} submitted: Rigid gift boxes for the Ramadan collection.", hoursAgo: 20);
        story.Notify(requester.Id, "RequestReturned", "Request returned", "Your request for airless pump bottles was returned with a note.", hoursAgo: 5);
        story.Notify(requester.Id, "ClarificationRequested", "A question about your request", $"{officer.FullName} asked about the pump outlet size.", hoursAgo: 5);
        story.AddClarification(officer.Id, requester.Id, "Airless pump bottles: outlet size and target price",
            "Which pump outlet size do you need (0.15 ml or 0.25 ml per press) and what is your target price per unit? We need both before this goes to tender.", requisitionId: returned.Id);

        // ---- the tenders, from the draft to the award
        await story.AddTenderAsync(new("draft", "Folding cartons for the serum line", "Printed folding cartons and leaflets for the Vitamin C serum launch.", 4200,
            [Item("Folding carton for a 30 ml serum bottle", 8000, "Piece", "350 gsm SBS board, 4-colour offset print, soft-touch matte lamination, gold hot-foil logo."),
             Item("Printed leaflet insert", 8000, "Piece", "A5 folded to A6, 90 gsm uncoated paper, black print on both sides.")], [], []));

        await story.AddTenderAsync(new("invited", "PET shampoo bottles 250 ml with flip-top caps", "Bottles and caps for the new shampoo range, delivered in two shipments.", 9800,
            [Item("PET bottle 250 ml, clear", 20000, "Piece", "Neck 24/410, food-grade PET, wall at least 0.35 mm, drop-tested when filled."),
             Item("Flip-top cap 24/410", 20000, "Piece", "PP cap with silicone valve, white, no leakage after 24 hours upside down.")], [0, 1, 3, 2], []));

        await story.AddTenderAsync(new("offering", "Lip balm tubes 5 g with printed sleeves", "Twist-up tubes and shrink sleeves for the lip balm line.", 5200,
            [Item("Twist-up lip balm tube 5 g", 30000, "Piece", "PP, matte white, smooth twist mechanism, fits a 5 g stick."),
             Item("Printed shrink sleeve", 30000, "Piece", "PVC sleeve, 4-colour print with gloss varnish; Lumiere supplies the artwork files.")], [0, 1, 2, 3], [[0.12m, 0.03m]]));

        await story.AddTenderAsync(new("check", "Glass perfume bottles 50 ml with mist pumps", "Bottles, pumps and caps for the eau de parfum range.", 8000,
            [Item("Glass perfume bottle 50 ml, clear", 6000, "Piece", "Neck FEA 15 mm, thick-base flint glass, no bubbles or chips."),
             Item("Fine-mist crimp pump 15 mm", 6000, "Piece", "0.10 ml per spray, aluminium collar, no leakage after 48 hours."),
             Item("Gold over-cap", 6000, "Piece", "ABS inner part with an electroplated gold shell.")], [0, 2, 1],
            [[0.72m, 0.28m, 0.31m], [0.80m, 0.24m, 0.29m], [0.69m, 0.33m, 0.36m]]));

        await story.AddTenderAsync(new("toSend", "Aluminium sachets for sheet masks", "Printed sachets for the single-use sheet mask range.", 3700,
            [Item("Laminated aluminium sachet 120 x 160 mm", 40000, "Piece", "PET / aluminium / PE laminate, tear notch, 4-colour print, safe inner layer.")], [1, 4, 5],
            [[0.09m], [0.08m], [0.10m]]));

        await story.AddTenderAsync(new("scoring", "Hand cream tubes 75 ml", "Laminated tubes and closures for the hand cream range.", 4300,
            [Item("Laminated tube 75 ml, 35 mm", 15000, "Piece", "5-layer co-extruded laminate with barrier layer, white, offset print, matte varnish."),
             Item("Flip-top closure 35 mm", 15000, "Piece", "PP, white, snap-on, 5 mm orifice.")], [3, 1, 4],
            [[0.21m, 0.05m], [0.20m, 0.07m], [0.23m, 0.05m]]));

        await story.AddTenderAsync(new("voting", "Foaming hand-wash bottles 300 ml", "Frosted bottles with foamer pumps for the hand-wash range.", 6000,
            [Item("HDPE bottle 300 ml, frosted", 12000, "Piece", "Neck 43/410, frosted white finish, squeeze-proof."),
             Item("Foamer pump 43 mm", 12000, "Piece", "0.4 ml output, PP and PE, locking head for shipping.")], [0, 3, 2],
            [[0.27m, 0.21m], [0.24m, 0.20m], [0.26m, 0.19m]]));

        await story.AddTenderAsync(new("report", "Mascara tubes and brushes", "Tubes with wiper inserts and curved brushes for the mascara.", 2800,
            [Item("Mascara tube 10 ml with wiper", 10000, "Piece", "PP tube, black, 2 mm wiper insert, 10 ml fill."),
             Item("Curved mascara brush", 10000, "Piece", "Nylon bristles, 22 mm, twisted wire core.")], [1, 3, 4],
            [[0.17m, 0.09m], [0.15m, 0.10m], [0.18m, 0.09m]]));

        await story.AddTenderAsync(new("manager", "Airless eye-cream jars 15 ml", "Airless jars for the eye cream; the committee report waits for the Sourcing Manager.", 8200,
            [Item("Airless jar 15 ml, double wall", 8000, "Piece", "PP and SAN, piston-driven, matte white, 0.2 ml dose.")], [0, 2, 3],
            [[1.05m], [0.98m], [1.12m]]));

        await story.AddTenderAsync(new("topvote", "5-ply shipping cartons with dividers", "Shipping cartons for the export orders; three of four Top Committee members have voted.", 5200,
            [Item("5-ply corrugated shipper 40 x 30 x 25 cm", 4000, "Piece", "Kraft liner, B/C flute, 1-colour flexo print, edge crush at least 7 kN/m."),
             Item("Divider set for 24 bottles", 4000, "Piece", "3 mm board dividers, die-cut.")], [4, 1, 3],
            [[0.88m, 0.31m], [0.92m, 0.29m], [0.95m, 0.34m]]));

        await story.AddTenderAsync(new("awarded", "Glass cream jars 50 ml with silver lids", "Finished tender: awarded by the Top Committee.", 6300,
            [Item("Glass jar 50 ml, thick base", 7000, "Piece", "Flint glass, neck 48 mm, smooth inside."),
             Item("Aluminium lid with PP liner", 7000, "Piece", "Brushed silver finish, foam liner, no leakage.")], [0, 1, 2],
            [[0.58m, 0.21m], [0.62m, 0.19m], [0.60m, 0.23m]]));

        // ---- a supplier registration for the Admin
        if (adminId != null)
            story.Notify(adminId, "SupplierRegistration", "New supplier registration", "Gulf Aroma Ingredients (Dubai) registered and waits for approval.", hoursAgo: 4);

        db.AuditLogs.Add(new AuditLog { Action = ShowcaseAuditAction, EntityName = "Showcase", EntityId = "lumiere-story", CreatedAt = now,
            NewValues = "Showcase story created: requests, tenders from draft to awarded, supplier companies and the accounts of the story." });
        await db.SaveChangesAsync();
        return true;
    }

    // ───────────────────────── people ─────────────────────────

    /// <summary>
    /// Finds the account (and gives it the name of the story) or creates it. Demo accounts skip the fingerprint/face setup so they can be used at once.
    /// An account that already exists with ANOTHER role is never changed: the seed stops with a clear message.
    /// </summary>
    private static async Task<ApplicationUser> ShowcasePersonAsync(UserManager<ApplicationUser> users, Dictionary<string, int> departments,
        ShowcasePerson person, string role, string password)
    {
        if (!departments.TryGetValue(person.Department, out var departmentId))
            throw new InvalidOperationException($"The department \"{person.Department}\" of {person.Email} does not exist (names: {string.Join(", ", departments.Keys)}).");
        var user = await users.FindByEmailAsync(person.Email);
        if (user == null)
        {
            user = new ApplicationUser { UserName = person.Email, Email = person.Email, EmailConfirmed = true, FullName = person.Name, UserType = Statuses.UserTypes.Employee,
                DepartmentId = departmentId, JobTitle = person.JobTitle, IsActive = true, OnboardingStatus = Statuses.OnboardingStatus.Completed };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded) throw new InvalidOperationException("Could not create " + person.Email + ": " + string.Join("; ", created.Errors.Select(e => e.Description)));
            var assigned = await users.AddToRoleAsync(user, role);
            if (!assigned.Succeeded) throw new InvalidOperationException("Could not give " + person.Email + " the role " + role + ".");
            return user;
        }
        if (!await users.IsInRoleAsync(user, role))
            throw new InvalidOperationException($"{person.Email} already exists with another role than {role}. Remove that account or change the people file.");
        await ShowcaseRenameAsync(users, user, person.Name);
        return user;
    }

    private static async Task ShowcaseRenameAsync(UserManager<ApplicationUser> users, ApplicationUser user, string name)
    {
        var changed = user.FullName != name;
        user.FullName = name;
        if (user.OnboardingStatus == Statuses.OnboardingStatus.NotStarted)
        {
            user.OnboardingStatus = Statuses.OnboardingStatus.Completed;   // a person who is halfway through the setup is left alone
            changed = true;
        }
        if (changed) await users.UpdateAsync(user);
    }

    /// <summary>
    /// The Top Committee screens need EXACTLY four eligible members.
    /// With a list of four people: those accounts are used, and the old demo Top Committee accounts (@lumiere.local and @demo.local) are switched off.
    /// Without a list: the Top Committee accounts that exist are reused (top@lumiere.local first) and missing ones are added.
    /// </summary>
    private static async Task<ApplicationUser[]> ShowcaseTopCommitteeAsync(UserManager<ApplicationUser> users, Dictionary<string, int> departments,
        ShowcasePerson[]? people, string password)
    {
        if (people != null)
        {
            var chosen = new List<ApplicationUser>();
            foreach (var person in people) chosen.Add(await ShowcasePersonAsync(users, departments, person, Roles.TopCommittee, password));
            foreach (var old in await users.GetUsersInRoleAsync(Roles.TopCommittee))
            {
                var isDemoAccount = old.Email != null && (old.Email.EndsWith("@lumiere.local", StringComparison.OrdinalIgnoreCase) || old.Email.EndsWith("@demo.local", StringComparison.OrdinalIgnoreCase));
                if (isDemoAccount && old.IsActive && chosen.All(c => c.Id != old.Id) && (await users.GetRolesAsync(old)).Count == 1)
                {
                    old.IsActive = false;
                    await users.UpdateAsync(old);
                }
            }
            return chosen.ToArray();
        }

        string[] names = ["Hassan Al-Qudah", "Nadia Farouk", "Walid Jaber", "Sahar Mubarak"];
        var members = new List<ApplicationUser>();
        foreach (var user in await users.GetUsersInRoleAsync(Roles.TopCommittee))
            if (user.IsActive && user.UserType == Statuses.UserTypes.Employee && (await users.GetRolesAsync(user)).Count == 1)
                members.Add(user);
        members = members.OrderBy(u => u.Email == "top@lumiere.local" ? 0 : 1).ThenBy(u => u.Email).ToList();
        for (var i = members.Count; i < 4; i++)
            members.Add(await ShowcasePersonAsync(users, departments, new($"showcase.top{i + 1}@lumiere.local", names[i], "Finance", "Committee Member"), Roles.TopCommittee, password));
        var four = members.Take(4).ToArray();
        for (var i = 0; i < four.Length; i++) await ShowcaseRenameAsync(users, four[i], names[i]);
        return four;
    }

    private static async Task<SupplierProfile> ShowcaseSupplierAsync(ApplicationDbContext db, UserManager<ApplicationUser> users, ShowcaseCompany company,
        int index, string password, DateTime now, string? adminId)
    {
        if (await users.FindByEmailAsync(company.Email) != null)
            throw new InvalidOperationException(company.Email + " already exists as an account. Use another e-mail for this supplier or remove that account.");
        var approved = company.Status == Statuses.SupplierStatus.Approved;
        var user = new ApplicationUser { UserName = company.Email, Email = company.Email, EmailConfirmed = true, FullName = company.Contact,
            UserType = Statuses.UserTypes.Supplier, JobTitle = "Sales Manager", IsActive = true,
            OnboardingStatus = approved ? Statuses.OnboardingStatus.Completed : Statuses.OnboardingStatus.NotStarted };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded) throw new InvalidOperationException("Could not create " + company.Email + ": " + string.Join("; ", created.Errors.Select(e => e.Description)));
        var assigned = await users.AddToRoleAsync(user, Roles.Supplier);
        if (!assigned.Succeeded) throw new InvalidOperationException("Could not give " + company.Email + " the supplier role.");

        var profile = new SupplierProfile
        {
            UserId = user.Id, CompanyName = company.Company, TaxNumber = $"TAX-{410200 + index * 137}", CommercialRegNumber = $"CR-{2009 + index}-{3100 + index * 211}",
            Country = company.Country, City = company.City, Address = $"Industrial area, {company.City}", ContactPerson = company.Contact,
            ContactPhone = $"+962 79 {510 + index * 37} {4100 + index * 211}", Website = "https://www." + company.Company.ToLowerInvariant().Replace("&", "and").Replace(" ", "") + ".example",
            Category = company.Category, Status = company.Status, CreatedAt = now.AddDays(-70),
            ReviewedByUserId = approved ? adminId : null, ReviewedAt = approved ? now.AddDays(-60) : null,
        };
        db.SupplierProfiles.Add(profile);
        await db.SaveChangesAsync();
        return profile;
    }

    // ───────────────────────── the story builder ─────────────────────────

    private sealed class ShowcaseBuilder
    {
        private static readonly string[] EvaluatingStages = ["scoring", "voting", "report", "manager", "topvote", "awarded"];

        private readonly ApplicationDbContext _db;
        private readonly DateTime _now;
        private readonly ApplicationUser _requester, _officer, _manager;
        private readonly (string Code, ApplicationUser User)[] _seats;   // Department, SourcingManager, Technical, Financial: the four committee seats
        private readonly ApplicationUser[] _top;
        private readonly List<SupplierProfile> _suppliers;
        private readonly int _departmentId;
        private readonly List<PurchaseRequisition> _requests = [];
        private readonly List<Tender> _tenders = [];

        public ShowcaseBuilder(ApplicationDbContext db, DateTime now, ApplicationUser requester, ApplicationUser officer, ApplicationUser manager,
            (string Code, ApplicationUser User)[] seats, ApplicationUser[] top, List<SupplierProfile> suppliers, int departmentId)
        {
            _db = db; _now = now; _requester = requester; _officer = officer; _manager = manager;
            _seats = seats; _top = top; _suppliers = suppliers; _departmentId = departmentId;
        }

        private static string TempNumber() => "TMP-" + Guid.NewGuid().ToString("N")[..20];

        /// <summary>Saves, then gives every new request and tender the same kind of number the screens make (PR-2026-0007, TND-2026-0012).</summary>
        public async Task SaveAsync()
        {
            await _db.SaveChangesAsync();
            foreach (var r in _requests.Where(r => r.RequestNumber.StartsWith("TMP-"))) r.RequestNumber = $"PR-{r.CreatedAt:yyyy}-{r.Id:0000}";
            foreach (var t in _tenders.Where(t => t.TenderNumber.StartsWith("TMP-"))) t.TenderNumber = $"TND-{t.CreatedAt:yyyy}-{t.Id:0000}";
            await _db.SaveChangesAsync();
        }

        public void Notify(string userId, string type, string title, string message, string? link = null, int hoursAgo = 2) =>
            _db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Message = message, Link = link, CreatedAt = _now.AddHours(-hoursAgo) });

        public void AddClarification(string senderId, string receiverId, string subject, string description, int? requisitionId = null, int? tenderId = null) =>
            _db.Clarifications.Add(new Clarification { Subject = subject, Description = description, Status = Statuses.ClarificationStatus.Pending,
                SenderUserId = senderId, ReceiverUserId = receiverId, RequisitionId = requisitionId, TenderId = tenderId, CreatedAt = _now.AddHours(-5) });

        public PurchaseRequisition AddRequest(string title, string reason, string priority, string status, ApplicationUser by, int departmentId,
            decimal budget, int daysAgo, ShowcaseItem[] items, string? note = null)
        {
            var reviewed = status is Statuses.RequestStatus.Approved or Statuses.RequestStatus.Rejected or Statuses.RequestStatus.Returned or Statuses.RequestStatus.ConvertedToTender;
            var request = new PurchaseRequisition
            {
                RequestNumber = TempNumber(), Title = title, Reason = reason, Priority = priority, Status = status,
                TargetDate = _now.Date.AddDays(75), DepartmentId = departmentId, RequestedByUserId = by.Id,
                ReviewedByUserId = reviewed ? _officer.Id : null, ReviewNote = note, EstimatedBudget = budget,
                CreatedAt = _now.AddDays(-daysAgo),
                SubmittedAt = status == Statuses.RequestStatus.Draft ? null : _now.AddDays(-daysAgo).AddHours(3),
            };
            foreach (var item in items)
                request.PurchaseRequisitionItems.Add(new PurchaseRequisitionItem { ItemName = item.Name, Quantity = item.Quantity, Unit = item.Unit, Specifications = item.Specification });
            _db.PurchaseRequisitions.Add(request);
            _requests.Add(request);
            return request;
        }

        private List<EvaluationCriterion> Criteria(bool locked)
        {
            (string Name, decimal Weight)[] questions =
            [
                ("Meets the requested specifications", 24), ("Experience with cosmetics packaging", 12), ("Material quality and safety documents", 12),
                ("Samples and quality controls", 16), ("Delivery plan and lead time", 8), ("After-sales support and claims handling", 8),
            ];
            var list = questions.Select(q => new EvaluationCriterion { Name = q.Name, Type = Statuses.CriterionType.Technical, WeightPercent = q.Weight, MaxScore = 5, IsLocked = locked }).ToList();
            list.Add(new EvaluationCriterion { Name = FinancialAssessmentName, Type = Statuses.CriterionType.Financial, WeightPercent = 20, MaxScore = 5, IsLocked = locked });
            return list;
        }

        public async Task AddTenderAsync(ShowcasePlan plan)
        {
            var stage = plan.Stage;
            var published = stage != "draft";
            var evaluating = EvaluatingStages.Contains(stage);

            var request = AddRequest(plan.Title, "Needed for the next production run; the current stock covers about two months.", Statuses.RequestPriority.Medium,
                Statuses.RequestStatus.ConvertedToTender, _requester, _departmentId, decimal.Round(plan.Estimate * 1.1m, 0), 40, plan.Items);

            var deadline = stage switch
            {
                "draft" => _now.AddDays(21), "invited" => _now.AddDays(14), "offering" => _now.AddDays(9),
                "check" => _now.AddHours(-6), "toSend" => _now.AddDays(-1), _ => _now.AddDays(-6),
            };
            DateTime? publishDate = stage switch
            {
                "draft" => null, "invited" => _now.AddDays(-1), "offering" => _now.AddDays(-5),
                "check" => _now.AddDays(-16), "toSend" => _now.AddDays(-17), _ => _now.AddDays(-22),
            };
            var status = stage switch
            {
                "draft" => Statuses.TenderStatus.Draft,
                "invited" or "offering" or "check" => Statuses.TenderStatus.Published,
                "toSend" => Statuses.TenderStatus.Closed,
                "manager" => Statuses.TenderStatus.AwaitingManagerReview,
                "topvote" => Statuses.TenderStatus.AwaitingCommitteeDecision,
                "awarded" => Statuses.TenderStatus.Awarded,
                _ => Statuses.TenderStatus.UnderEvaluation,
            };

            var tender = new Tender
            {
                TenderNumber = TempNumber(), Requisition = request, Title = plan.Title, Description = plan.Description,
                Terms = "Prices in JOD; 16% sales tax is shown separately. Delivery to the Lumiere warehouse in Amman. Samples must be approved before mass production.",
                Status = status, PublishDate = publishDate, SubmissionDeadline = deadline, EstimatedValue = plan.Estimate,
                RequiresTopCommittee = true, CreatedByUserId = _officer.Id, CreatedAt = (publishDate ?? _now).AddDays(-2),
            };
            foreach (var criterion in Criteria(published)) tender.EvaluationCriteria.Add(criterion);
            // a draft only has the Department Manager; publishing adds the other three seats
            foreach (var seat in published ? _seats : _seats.Take(1))
                tender.CommitteeMembers.Add(new CommitteeMember { UserId = seat.User.Id, MemberRole = seat.Code });

            // invitations and offers
            for (var i = 0; i < plan.Suppliers.Length && published; i++)
            {
                var supplier = _suppliers[plan.Suppliers[i]];
                var declined = stage == "offering" && i == 3;
                var pending = stage == "invited";
                tender.TenderSuppliers.Add(new TenderSupplier { SupplierProfile = supplier, AddedAt = publishDate!.Value,
                    ParticipationStatus = pending ? Statuses.ParticipationStatus.Selected : declined ? Statuses.ParticipationStatus.Withdrawn : Statuses.ParticipationStatus.Participating });
                tender.Invitations.Add(new Invitation { SupplierProfile = supplier, SentAt = publishDate.Value, ExpiresAt = deadline,
                    Status = pending ? Statuses.InvitationStatus.Pending : declined ? Statuses.InvitationStatus.Declined : Statuses.InvitationStatus.Accepted,
                    RespondedAt = pending ? null : publishDate.Value.AddDays(1),
                    DeclineReason = declined ? "We cannot deliver 30,000 units before the end of the quarter." : null });
            }
            for (var i = 0; i < plan.Prices.Length; i++)
            {
                var bidStatus = stage == "offering" ? Statuses.BidStatus.Draft : stage == "check" ? Statuses.BidStatus.Submitted : Statuses.BidStatus.Compliant;
                var bid = NewBid(plan, request, _suppliers[plan.Suppliers[i]], i, bidStatus, deadline.AddDays(-2).AddHours(-i * 3));
                if (evaluating || stage == "toSend")
                    bid.ComplianceChecks.Add(new ComplianceCheck { CheckedByUserId = _officer.Id, Result = Statuses.ComplianceResult.Compliant,
                        Reason = "Commercial registration, tax certificate and technical data sheet reviewed.", CheckedAt = deadline.AddDays(1) });
                tender.Bids.Add(bid);
            }

            _db.Tenders.Add(tender);
            _tenders.Add(tender);
            await SaveAsync();

            switch (stage)
            {
                case "invited":
                    foreach (var i in plan.Suppliers)
                        Notify(_suppliers[i].UserId, "TenderInvitation", "You are invited to a tender", $"Lumiere Cosmetics invites you to quote: {plan.Title}. Deadline {deadline:dd MMM yyyy}.", hoursAgo: 20);
                    break;
                case "offering":
                    AddClarification(_suppliers[0].UserId, _officer.Id, "Printed sleeve: who prints the artwork?",
                        "Should we print the sleeve from your artwork files, or do you need us to prepare the artwork? It changes the lead time by about five days.", tenderId: tender.Id);
                    Notify(_officer.Id, "ClarificationRequested", "A supplier asked a question", $"{_suppliers[0].CompanyName} asked about the sleeve artwork.", hoursAgo: 5);
                    break;
            }
            if (evaluating) await AddEvaluationAsync(tender, stage);
            await _db.SaveChangesAsync();
        }

        private Bid NewBid(ShowcasePlan plan, PurchaseRequisition request, SupplierProfile supplier, int offer, string status, DateTime submittedAt)
        {
            int[] days = [21, 28, 18];
            string[] payment = ["Payment within 30 days of delivery.", "50% advance, 50% on delivery.", "Payment within 45 days of delivery."];
            var bid = new Bid
            {
                SupplierProfile = supplier, Status = status, Currency = "JOD", DeliveryDays = days[offer % 3], ValidityDays = offer % 3 == 1 ? 90 : 60,
                PaymentTerms = payment[offer % 3], SubmittedAt = status == Statuses.BidStatus.Draft ? null : submittedAt,
                TechnicalSummary = $"{supplier.CompanyName} offers every item as specified, with batch certificates and a sample set within 7 days. Production lead time: {days[offer % 3]} days.",
            };
            var items = request.PurchaseRequisitionItems.ToList();
            for (var k = 0; k < items.Count; k++)
            {
                var unit = plan.Prices[offer][k];
                var net = decimal.Round(items[k].Quantity * unit, 2);
                bid.BidItems.Add(new BidItem { RequisitionItem = items[k], Quantity = items[k].Quantity, UnitPrice = unit, TaxRate = 16,
                    TaxAmount = decimal.Round(net * 0.16m, 2), ShippingCost = 25, OfferedSpecifications = items[k].Specifications });
            }
            bid.TotalPrice = bid.BidItems.Sum(x => decimal.Round(x.Quantity * x.UnitPrice, 2) + x.TaxAmount + x.ShippingCost);
            return bid;
        }

        // ───────────────────────── scoring, votes, report, approvals ─────────────────────────

        // A score from 2.5 to 5 in steps of 0.5: the first offer is the strongest, and every member differs a little.
        private static decimal TechnicalScore(int offer, int member, int question)
        {
            decimal[] baseScores = [4.5m, 4.0m, 3.5m];
            return Math.Clamp(baseScores[offer % 3] + ((member + question) % 3 - 1) * 0.5m, 2.5m, 5m);
        }

        // The lowest price gets 5; dearer offers get less (in steps of 0.5).
        private static decimal FinancialScore(decimal price, decimal lowest) =>
            Math.Clamp(Math.Round(5m * lowest / price * 2m, MidpointRounding.AwayFromZero) / 2m, 1m, 5m);

        private async Task AddEvaluationAsync(Tender tender, string stage)
        {
            var criteria = tender.EvaluationCriteria.OrderBy(c => c.Id).ToList();
            var technicalCriteria = criteria.Where(c => c.Type == Statuses.CriterionType.Technical).ToList();
            var financialCriteria = criteria.Where(c => c.Type == Statuses.CriterionType.Financial).ToList();
            var bids = tender.Bids.OrderBy(b => b.Id).ToList();
            var lowest = bids.Min(b => b.TotalPrice);
            var technicalPoints = new decimal[_seats.Length, bids.Count];
            var financialPoints = new decimal[_seats.Length, bids.Count];

            for (var m = 0; m < _seats.Length; m++)
            {
                var member = _seats[m].User;
                // in "scoring" the last seat has scored two of the three offers and has not pressed Ready yet
                var ready = !(stage == "scoring" && m == 3);
                var scoredOffers = ready ? bids.Count : bids.Count - 1;
                for (var b = 0; b < scoredOffers; b++)
                {
                    var at = _now.AddDays(-4).AddMinutes(m * 41 + b * 13);
                    var rows = new List<TechnicalEvaluation>();
                    for (var k = 0; k < criteria.Count; k++)
                    {
                        var score = criteria[k].Type == Statuses.CriterionType.Technical ? TechnicalScore(b, m, k) : FinancialScore(bids[b].TotalPrice, lowest);
                        rows.Add(new TechnicalEvaluation { BidId = bids[b].Id, CriterionId = criteria[k].Id, EvaluatorUserId = member.Id, Score = score, EvaluatedAt = at });
                    }
                    _db.TechnicalEvaluations.AddRange(rows);
                    technicalPoints[m, b] = EvaluationScoring.Points(technicalCriteria, rows, member.Id) ?? 0;
                    financialPoints[m, b] = EvaluationScoring.Points(financialCriteria, rows, member.Id) ?? 0;
                    _db.FinancialEvaluations.Add(new FinancialEvaluation
                    {
                        BidId = bids[b].Id, EvaluatorUserId = member.Id, Score = decimal.Round(financialPoints[m, b], 2), TotalCost = bids[b].TotalPrice,
                        TaxesAndFees = bids[b].BidItems.Sum(x => x.TaxAmount), LogisticsCost = bids[b].BidItems.Sum(x => x.ShippingCost),
                        EvaluatedAt = at, CompletedAt = at, ReadyAt = ready ? _now.AddDays(-3).AddMinutes(m * 17) : null,
                    });
                }
            }

            if (stage is "scoring" or "voting")
                foreach (var seat in _seats)
                    Notify(seat.User.Id, "TenderEvaluation", tender.TenderNumber + " ready for evaluation", tender.Title, "/Sourcing/CommitteeBrief/Index/" + tender.Id, hoursAgo: 96);

            // who recommends which offer: the strongest offer wins (highest committee total; the lower price breaks a tie)
            var totals = bids.Select((bid, b) => (Bid: bid, Technical: Enumerable.Range(0, _seats.Length).Average(m => technicalPoints[m, b]),
                Financial: Enumerable.Range(0, _seats.Length).Average(m => financialPoints[m, b]))).ToList();
            var winner = totals.OrderByDescending(t => t.Technical + t.Financial).ThenBy(t => t.Bid.TotalPrice).First().Bid;

            for (var m = 0; m < _seats.Length; m++)
            {
                if (stage == "scoring" && m == 3) continue;     // no Ready, so no confirmation row yet
                var voted = stage == "voting" ? m < 3 : stage is "report" or "manager" or "topvote" or "awarded";
                _db.EvaluationCommitteeSubmissions.Add(new EvaluationCommitteeSubmission
                {
                    TenderId = tender.Id, EvaluatorUserId = _seats[m].User.Id, ReadyAt = _now.AddDays(-3).AddMinutes(m * 17), VotingRound = 1,
                    RecommendedBidId = voted ? winner.Id : null, VotedAt = voted ? _now.AddDays(-2).AddMinutes(m * 23) : null,
                });
            }
            if (stage is "scoring" or "voting") return;

            // ---- the evaluation report that the four votes create
            var technical = new StringBuilder();
            var financial = new StringBuilder();
            technical.AppendLine($"{tender.TenderNumber} — {tender.Title}; request {tender.Requisition.RequestNumber}. All four members confirmed every eligible offer.");
            financial.AppendLine("Confirmed committee financial results (20 points).");
            foreach (var t in totals)
            {
                technical.AppendLine($"Offer #{t.Bid.Id} — {t.Bid.SupplierProfile.CompanyName}: committee technical average {t.Technical:0.##}/80.");
                financial.AppendLine($"Offer #{t.Bid.Id} — {t.Bid.SupplierProfile.CompanyName}: {t.Bid.TotalPrice:0.00} {t.Bid.Currency}; financial {t.Financial:0.##}/20; total {t.Technical + t.Financial:0.##}/100.");
                financial.AppendLine($"Delivery {t.Bid.DeliveryDays} days; validity {t.Bid.ValidityDays} days; payment: {t.Bid.PaymentTerms}.");
            }
            financial.AppendLine("Results ranking, not an award decision:");
            foreach (var t in totals.OrderByDescending(x => x.Technical + x.Financial))
                financial.AppendLine($"Rank {1 + totals.Count(o => o.Technical + o.Financial > t.Technical + t.Financial)}: offer #{t.Bid.Id} — {t.Bid.SupplierProfile.CompanyName}: {t.Technical + t.Financial:0.##}/100.");
            var approvedByManager = stage is "topvote" or "awarded";
            var report = new EvaluationReport
            {
                TenderId = tender.Id, Status = approvedByManager ? Statuses.ReportStatus.ManagerApproved : Statuses.ReportStatus.RecommendationPending,
                RecommendedBidId = winner.Id, TechnicalSummary = technical.ToString(), FinancialSummary = financial.ToString(),
                Justification = $"Committee recommendation: {winner.SupplierProfile.CompanyName}. Voting round 1. Offer #{winner.Id}: 4 vote(s). The unique vote leader wins; tied vote leaders are compared by the final committee total rounded to two decimals.",
                PreparedByUserId = _seats[3].User.Id, CreatedAt = _now.AddDays(-2), SubmittedAt = _now.AddDays(-2),
            };
            _db.EvaluationReports.Add(report);
            await _db.SaveChangesAsync();

            if (stage == "report")
                Notify(_officer.Id, "EvaluationReportReady", "Full evaluation report ready", $"All four members confirmed their recommendations for {tender.TenderNumber}. The report is ready in Evaluation tracking.", hoursAgo: 40);
            if (stage == "manager")
                Notify(_manager.Id, "EvaluationReportReady", "Evaluation report ready for review", $"{tender.TenderNumber} — {tender.Title} was sent to you by the Sourcing Officer.", hoursAgo: 6);
            if (!approvedByManager) return;

            // ---- the Manager approved: the Top Committee votes (all four must approve)
            _db.TenderApprovals.Add(new TenderApproval
            {
                TenderId = tender.Id, ReportId = report.Id, DecidedByUserId = _manager.Id, Level = Statuses.ApprovalLevel.Manager,
                Decision = Statuses.ApprovalDecision.Approved, SelectedBidId = winner.Id, DecidedAt = _now.AddDays(-1),
                Comment = $"Approved. {winner.SupplierProfile.CompanyName} has the best combined technical and price score and acceptable delivery terms.",
            });
            var votes = stage == "awarded" ? 4 : 3;     // in "topvote" the first member has not voted yet
            for (var v = 0; v < votes; v++)
            {
                var member = stage == "awarded" ? _top[v] : _top[v + 1];
                _db.TopCommitteeVotes.Add(new TopCommitteeVote { TenderId = tender.Id, MemberUserId = member.Id, SelectedBidId = winner.Id,
                    Vote = Statuses.VoteType.Approve, Comment = "Agreed with the evaluation report.", VotedAt = _now.AddHours(-20 + v * 3) });
            }
            if (stage == "topvote")
                Notify(_top[0].Id, "TopCommitteeVote", "A tender awaits your decision", $"{tender.TenderNumber} — {tender.Title}: three members have voted.", hoursAgo: 3);
            if (stage == "awarded")
            {
                _db.TenderApprovals.Add(new TenderApproval
                {
                    TenderId = tender.Id, ReportId = report.Id, DecidedByUserId = _top[3].Id, Level = Statuses.ApprovalLevel.TopCommittee,
                    Decision = Statuses.ApprovalDecision.Approved, SelectedBidId = winner.Id, DecidedAt = _now.AddHours(-11),
                    Comment = "All 4 Top Committee members approved the recommended supplier.",
                });
                tender.AwardedSupplierId = winner.SupplierProfileId;
                Notify(_officer.Id, "TenderAwarded", "Tender awarded", $"{tender.TenderNumber} was awarded to {winner.SupplierProfile.CompanyName}.", hoursAgo: 11);
                Notify(winner.SupplierProfile.UserId, "TenderAwarded", "You won a tender", $"Lumiere Cosmetics awarded {tender.TenderNumber} — {tender.Title} to your company.", hoursAgo: 10);
            }
        }
    }
}
