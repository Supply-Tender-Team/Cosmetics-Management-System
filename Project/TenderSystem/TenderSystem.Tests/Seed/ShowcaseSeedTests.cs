using Microsoft.EntityFrameworkCore;
using TenderSystem.Areas.Evaluation.Services;
using TenderSystem.Data.Entities.Identity;
using TenderSystem.Data.Entities.Tenders;
using TenderSystem.Data.Seed;
using TenderSystem.Infrastructure;
using TenderSystem.Services.Committee;
using TenderSystem.Tests.Web;

namespace TenderSystem.Tests.Seed;

/// <summary>
/// The presentation story (DemoDataSeeder.Showcase.cs). Every stage must really be "one step before the next", with data the real screens accept:
/// the committee confirmations match the scoring rules, the Top Committee has exactly four members, a draft tender can be published.
/// </summary>
public class ShowcaseSeedTests
{
    // A people file like the real one, with made-up addresses.
    private static readonly string[] PeopleFile =
    [
        "FullName,Email,Role,Department,JobTitle",
        "Dana Dep #1,dep1@team.example,Requester,IT,Galaxy Chief",
        "Nada SF,officer1@team.example,SourcingOfficer,Quality Control,Shawerma Chief",
        "Dana SM,manager1@team.example,SourcingManager,Research & Development,Broasted Chief",
        "Abdallah EV #1,ev1@team.example,EvaluationCommittee,IT,Pizza Chief",
        "sara EV #2,ev2@team.example,EvaluationCommittee,Production,Burger Chief",
        "Deyaa EV #3,ev3@team.example,EvaluationCommittee,Sourcing,Pan Cake Chief",
        "Marwa EV #4,ev4@team.example,EvaluationCommittee,IT,Chees Cake Chief",
        "Wadea TopComm #1,top1@team.example,TopCommittee,Packaging,Spagatey Chief",
        "Wadea TopComm #2,top2@team.example,TopCommittee,IT,Oreo Chief",
        "Abdallah TopComm #3,top3@team.example,TopCommittee,Quality Control,Twix Chief",
        "Deyaa TopComm #4,top4@team.example,TopCommittee,Research & Development,Snickers Chief",
        ",sup1@team.example,Supplier,,",
        ",sup2@team.example,Supplier,,",
        ",sup3@team.example,Supplier,,",
    ];

    private static async Task<AccountTestKit> NewKitAsync()
    {
        var kit = new AccountTestKit();
        foreach (var (name, code) in new[] { ("Production", "PRD"), ("Packaging", "PKG"), ("Research & Development", "RND"), ("Marketing", "MKT"), ("Quality Control", "QC"),
                     ("Finance", "FIN"), ("IT", "IT"), ("Sourcing", "SRC") })
            kit.Db.Departments.Add(new Department { Name = name, Code = code });
        await kit.Db.SaveChangesAsync();
        await kit.AddUserAsync("top@lumiere.local", Roles.TopCommittee);          // like IdentitySeeder: one Top Committee account already exists
        await kit.AddUserAsync("admin@lumiere.local", Roles.Admin);
        return kit;
    }

    private static async Task<AccountTestKit> SeededAsync()
    {
        var kit = await NewKitAsync();
        await kit.AddUserAsync("requester@lumiere.local", Roles.Requester);       // an old test account is renamed, not replaced
        Assert.True(await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, DemoDataSeeder.FictionalShowcaseCast));
        return kit;
    }

    private static Task<Tender> TenderAsync(AccountTestKit kit, string startOfTitle) =>
        kit.Db.Tenders.Include(t => t.Bids).ThenInclude(b => b.SupplierProfile).Include(t => t.Invitations).Include(t => t.EvaluationCriteria)
            .Include(t => t.CommitteeMembers).Include(t => t.Requisition).SingleAsync(t => t.Title.StartsWith(startOfTitle));

    [Fact]
    public async Task The_story_is_added_once_and_never_again()
    {
        using var kit = await SeededAsync();
        var tenders = await kit.Db.Tenders.CountAsync();
        Assert.False(await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, DemoDataSeeder.FictionalShowcaseCast));
        Assert.Equal(tenders, await kit.Db.Tenders.CountAsync());
        Assert.Equal(11, tenders);
        Assert.Equal(16, await kit.Db.PurchaseRequisitions.CountAsync());   // 5 requests of their own + one for each tender
    }

    [Fact]
    public async Task Every_stage_of_the_tender_process_is_there_once()
    {
        using var kit = await SeededAsync();
        var byStatus = (await kit.Db.Tenders.ToListAsync()).GroupBy(t => t.Status).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(1, byStatus[Statuses.TenderStatus.Draft]);
        Assert.Equal(3, byStatus[Statuses.TenderStatus.Published]);              // invitations to accept, an offer to submit, offers to check
        Assert.Equal(1, byStatus[Statuses.TenderStatus.Closed]);                 // ready to be sent to the committee
        Assert.Equal(3, byStatus[Statuses.TenderStatus.UnderEvaluation]);        // scoring, voting, report to send to the Manager
        Assert.Equal(1, byStatus[Statuses.TenderStatus.AwaitingManagerReview]);
        Assert.Equal(1, byStatus[Statuses.TenderStatus.AwaitingCommitteeDecision]);
        Assert.Equal(1, byStatus[Statuses.TenderStatus.Awarded]);

        var requests = (await kit.Db.PurchaseRequisitions.ToListAsync()).GroupBy(r => r.Status).ToDictionary(g => g.Key, g => g.Count());
        foreach (var status in new[] { Statuses.RequestStatus.Draft, Statuses.RequestStatus.Submitted, Statuses.RequestStatus.Returned, Statuses.RequestStatus.Approved, Statuses.RequestStatus.Rejected })
            Assert.Equal(1, requests[status]);
        Assert.Equal(11, requests[Statuses.RequestStatus.ConvertedToTender]);
    }

    [Fact]
    public async Task Numbers_look_like_the_ones_the_screens_make_and_are_unique()
    {
        using var kit = await SeededAsync();
        var tenderNumbers = await kit.Db.Tenders.Select(t => t.TenderNumber).ToListAsync();
        var requestNumbers = await kit.Db.PurchaseRequisitions.Select(r => r.RequestNumber).ToListAsync();
        Assert.All(tenderNumbers, n => Assert.Matches(@"^TND-\d{4}-\d{4}$", n));
        Assert.All(requestNumbers, n => Assert.Matches(@"^PR-\d{4}-\d{4}$", n));
        Assert.Equal(tenderNumbers.Count, tenderNumbers.Distinct().Count());
        Assert.Equal(requestNumbers.Count, requestNumbers.Distinct().Count());
    }

    [Fact]
    public async Task The_early_stages_wait_for_the_supplier_or_the_officer()
    {
        using var kit = await SeededAsync();
        var draft = await TenderAsync(kit, "Folding cartons");
        Assert.Empty(draft.Invitations);
        Assert.Single(draft.CommitteeMembers);                                        // only the Department Manager until it is published
        Assert.Equal(100, draft.EvaluationCriteria.Sum(c => c.WeightPercent));        // the Publish rule: weights add up to 100
        Assert.True(draft.SubmissionDeadline > DateTime.UtcNow && draft.SubmissionDeadline.Date <= draft.Requisition.TargetDate.Date);

        var invited = await TenderAsync(kit, "PET shampoo");
        Assert.Equal(4, invited.Invitations.Count(i => i.Status == Statuses.InvitationStatus.Pending));
        Assert.Empty(invited.Bids);

        var offering = await TenderAsync(kit, "Lip balm");
        Assert.Equal(3, offering.Invitations.Count(i => i.Status == Statuses.InvitationStatus.Accepted));
        Assert.Single(offering.Invitations, i => i.Status == Statuses.InvitationStatus.Declined && i.DeclineReason != null);
        Assert.Single(offering.Bids);
        Assert.Equal(Statuses.BidStatus.Draft, offering.Bids.Single().Status);

        var check = await TenderAsync(kit, "Glass perfume");
        Assert.Equal(3, check.Bids.Count(b => b.Status == Statuses.BidStatus.Submitted));
        Assert.True(check.SubmissionDeadline < DateTime.UtcNow);                       // closed for offers, so the officer can review them
        Assert.False(await kit.Db.ComplianceChecks.AnyAsync(c => check.Bids.Select(b => b.Id).Contains(c.BidId)));

        var toSend = await TenderAsync(kit, "Aluminium sachets");
        Assert.Equal(3, toSend.Bids.Count(b => b.Status == Statuses.BidStatus.Compliant));     // the Send-to-committee rule needs 3 compliant offers
        Assert.True(toSend.SubmissionDeadline < DateTime.UtcNow);
        Assert.Equal(4, toSend.CommitteeMembers.Count);
    }

    [Fact]
    public async Task The_committee_stages_each_lack_exactly_one_step()
    {
        using var kit = await SeededAsync();
        var db = kit.Db;

        var scoring = await TenderAsync(kit, "Hand cream");
        var seats = await db.EvaluationCommitteeSubmissions.Where(s => s.TenderId == scoring.Id).ToListAsync();
        Assert.Equal(3, seats.Count);                                                   // three members pressed Ready
        Assert.All(seats, s => Assert.Null(s.RecommendedBidId));
        var lastMember = scoring.CommitteeMembers.Single(m => m.MemberRole == Statuses.CommitteeRole.Financial).UserId;
        var lastScored = await db.FinancialEvaluations.Where(f => f.EvaluatorUserId == lastMember && scoring.Bids.Select(b => b.Id).Contains(f.BidId)).ToListAsync();
        Assert.Equal(2, lastScored.Count);                                              // two of three offers scored, none confirmed
        Assert.All(lastScored, f => Assert.Null(f.ReadyAt));

        var voting = await TenderAsync(kit, "Foaming hand-wash");
        var votes = await db.EvaluationCommitteeSubmissions.Where(s => s.TenderId == voting.Id).ToListAsync();
        Assert.Equal(4, votes.Count);
        Assert.Equal(3, votes.Count(v => v.RecommendedBidId != null && v.VotedAt != null));
        Assert.False(await db.EvaluationReports.AnyAsync(r => r.TenderId == voting.Id));

        var report = await TenderAsync(kit, "Mascara");
        Assert.Equal(4, await db.EvaluationCommitteeSubmissions.CountAsync(s => s.TenderId == report.Id && s.RecommendedBidId != null));
        var pending = await db.EvaluationReports.SingleAsync(r => r.TenderId == report.Id);
        Assert.Equal(Statuses.ReportStatus.RecommendationPending, pending.Status);
        Assert.Equal(Statuses.TenderStatus.UnderEvaluation, report.Status);             // "Ready to send to Manager"
        Assert.NotNull(pending.SubmittedAt);

        var manager = await TenderAsync(kit, "Airless eye-cream");
        Assert.Equal(Statuses.ReportStatus.RecommendationPending, (await db.EvaluationReports.SingleAsync(r => r.TenderId == manager.Id)).Status);
        Assert.False(await db.TenderApprovals.AnyAsync(a => a.TenderId == manager.Id));
    }

    [Fact]
    public async Task The_Top_Committee_has_four_members_and_the_last_vote_is_missing()
    {
        using var kit = await SeededAsync();
        var db = kit.Db;
        var topRole = await db.Roles.SingleAsync(r => r.Name == Roles.TopCommittee);
        var topIds = await db.UserRoles.Where(r => r.RoleId == topRole.Id).Select(r => r.UserId).ToListAsync();
        Assert.Equal(4, topIds.Count);                                                  // the Top Committee screens need exactly four
        var hassan = await kit.Users.FindByEmailAsync("top@lumiere.local");
        Assert.Equal("Hassan Al-Qudah", hassan!.FullName);

        var open = await TenderAsync(kit, "5-ply shipping");
        var report = await db.EvaluationReports.SingleAsync(r => r.TenderId == open.Id);
        Assert.Equal(Statuses.ReportStatus.ManagerApproved, report.Status);
        Assert.Single(await db.TenderApprovals.Where(a => a.TenderId == open.Id && a.Level == Statuses.ApprovalLevel.Manager && a.Decision == Statuses.ApprovalDecision.Approved).ToListAsync());
        var votes = await db.TopCommitteeVotes.Where(v => v.TenderId == open.Id).ToListAsync();
        Assert.Equal(3, votes.Count);
        Assert.DoesNotContain(votes, v => v.MemberUserId == hassan.Id);                 // the presenter casts the last vote
        Assert.All(votes, v => Assert.Equal(report.RecommendedBidId, v.SelectedBidId));

        var done = await TenderAsync(kit, "Glass cream jars");
        var doneReport = await db.EvaluationReports.SingleAsync(r => r.TenderId == done.Id);
        Assert.Equal(4, await db.TopCommitteeVotes.CountAsync(v => v.TenderId == done.Id && v.Vote == Statuses.VoteType.Approve));
        Assert.Single(await db.TenderApprovals.Where(a => a.TenderId == done.Id && a.Level == Statuses.ApprovalLevel.TopCommittee).ToListAsync());
        Assert.Equal(done.Bids.Single(b => b.Id == doneReport.RecommendedBidId).SupplierProfileId, done.AwardedSupplierId);
    }

    [Fact]
    public async Task Every_confirmed_score_matches_the_rule_the_report_service_checks()
    {
        using var kit = await SeededAsync();
        var db = kit.Db;
        var confirmed = await db.FinancialEvaluations.Include(f => f.Bid).ThenInclude(b => b.Tender).ThenInclude(t => t.EvaluationCriteria)
            .Where(f => f.ReadyAt != null).ToListAsync();
        Assert.NotEmpty(confirmed);
        foreach (var f in confirmed)
        {
            var financial = f.Bid.Tender.EvaluationCriteria.Where(c => c.Type == Statuses.CriterionType.Financial).ToList();
            var rows = await db.TechnicalEvaluations.Where(e => e.BidId == f.BidId).ToListAsync();
            var points = EvaluationScoring.Points(financial, rows, f.EvaluatorUserId);
            Assert.Equal(f.Bid.TotalPrice, f.TotalCost);
            Assert.Equal(decimal.Round(points!.Value, 2), f.Score);
            Assert.True(EvaluationScoring.ValidRubric(f.Bid.Tender.EvaluationCriteria));      // locked, weights add up to 100
        }
        // every offer that went to the committee has all seven answers from every member that scored it
        var perMember = await db.TechnicalEvaluations.GroupBy(e => new { e.BidId, e.EvaluatorUserId }).Select(g => g.Count()).ToListAsync();
        Assert.All(perMember, count => Assert.Equal(7, count));
    }

    [Fact]
    public async Task A_draft_tender_can_be_published_and_a_new_one_can_be_made()
    {
        using var kit = await SeededAsync();
        // the Publish screen needs the three fixed positions (Admin page) and a Department Manager from the requesting department
        var fixedPeople = await CommitteeDirectory.FixedReviewersAsync(kit.Db);
        Assert.All(fixedPeople, person => Assert.NotNull(person));
        var fixedIds = fixedPeople.Select(p => p!.Id).ToArray();
        var packaging = await kit.Db.Departments.SingleAsync(d => d.Code == "PKG");
        var departmentManagers = await CommitteeDirectory.EligibleEvaluators(kit.Db).Where(u => u.DepartmentId == packaging.Id && !fixedIds.Contains(u.Id)).ToListAsync();
        Assert.Contains(departmentManagers, u => u.FullName == "Tariq Barakat");

        // the approved request is ready to become a tender, and it has not been used yet
        var approved = await kit.Db.PurchaseRequisitions.SingleAsync(r => r.Status == Statuses.RequestStatus.Approved);
        Assert.Equal(packaging.Id, approved.DepartmentId);
        Assert.False(await kit.Db.Tenders.AnyAsync(t => t.RequisitionId == approved.Id));
    }

    [Fact]
    public async Task Suppliers_have_real_names_and_one_waits_for_the_Admin()
    {
        using var kit = await SeededAsync();
        var suppliers = await kit.Db.SupplierProfiles.Include(s => s.User).ToListAsync();
        Assert.Equal(6, suppliers.Count(s => s.Status == Statuses.SupplierStatus.Approved && s.User.OnboardingStatus == Statuses.OnboardingStatus.Completed));
        var pending = Assert.Single(suppliers, s => s.Status == Statuses.SupplierStatus.Pending);
        Assert.Equal("Gulf Aroma Ingredients", pending.CompanyName);
        Assert.Equal(suppliers.Count, suppliers.Select(s => s.TaxNumber).Distinct().Count());

        var lina = await kit.Users.FindByEmailAsync("requester@lumiere.local");
        Assert.Equal("Lina Haddad", lina!.FullName);                                      // the old account keeps its e-mail and password
        Assert.True(await kit.Users.CheckPasswordAsync(lina, AccountTestKit.Password));
        Assert.Equal(Statuses.OnboardingStatus.Completed, lina.OnboardingStatus);
    }

    // ───────────────────────── the people file ─────────────────────────

    [Fact]
    public void The_people_file_is_read_into_the_roles_of_the_story()
    {
        var cast = DemoDataSeeder.ParseShowcaseCast(PeopleFile);
        Assert.Equal("dep1@team.example", Assert.Single(cast.Requesters).Email);
        Assert.Equal("officer1@team.example", cast.Officer.Email);
        Assert.Equal("manager1@team.example", cast.Manager.Email);
        Assert.Equal(["ev1@team.example", "ev2@team.example", "ev3@team.example", "ev4@team.example"], cast.Committee.Select(p => p.Email));
        Assert.Equal(["top1@team.example", "top2@team.example", "top3@team.example", "top4@team.example"], cast.Top!.Select(p => p.Email));
        Assert.Equal(["sup1@team.example", "sup2@team.example", "sup3@team.example"], cast.SupplierEmails);
        Assert.Equal("Abdallah EV #1", cast.Committee[0].Name);          // the names of the file are kept as they are
    }

    [Fact]
    public void A_people_file_that_cannot_work_is_refused_with_a_clear_message()
    {
        Assert.Throws<InvalidOperationException>(() => DemoDataSeeder.ParseShowcaseCast(PeopleFile.Where(l => !l.Contains("ev4@")).ToArray()));          // only 3 committee people
        Assert.Throws<InvalidOperationException>(() => DemoDataSeeder.ParseShowcaseCast(PeopleFile.Where(l => !l.Contains("top4@")).ToArray()));         // 3 Top Committee people
        Assert.Throws<InvalidOperationException>(() => DemoDataSeeder.ParseShowcaseCast(PeopleFile.Append("not a line").ToArray()));
        Assert.Throws<InvalidOperationException>(() => DemoDataSeeder.ParseShowcaseCast(PeopleFile.Where(l => !l.Contains("Requester")).ToArray()));
    }

    [Fact]
    public async Task The_story_works_with_the_people_of_the_file()
    {
        using var kit = await NewKitAsync();
        await kit.AddUserAsync("lab.top1@demo.local", Roles.TopCommittee);        // old demo Top Committee accounts would make five
        var cast = DemoDataSeeder.ParseShowcaseCast(PeopleFile);
        Assert.True(await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, cast));
        var db = kit.Db;

        // exactly four ACTIVE Top Committee accounts: the people of the file (the old demo accounts are switched off, nothing is deleted)
        var topRole = await db.Roles.SingleAsync(r => r.Name == Roles.TopCommittee);
        var topUsers = await db.Users.Where(u => db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == topRole.Id)).ToListAsync();
        Assert.Equal(["top1@team.example", "top2@team.example", "top3@team.example", "top4@team.example"], topUsers.Where(u => u.IsActive).Select(u => u.Email).Order());
        Assert.False((await kit.Users.FindByEmailAsync("top@lumiere.local"))!.IsActive);
        Assert.False((await kit.Users.FindByEmailAsync("lab.top1@demo.local"))!.IsActive);

        // the first Top Committee person is the one who has not voted; the requests belong to the department of the requester (IT)
        var open = await TenderAsync(kit, "5-ply shipping");
        var first = await kit.Users.FindByEmailAsync("top1@team.example");
        Assert.DoesNotContain(await db.TopCommitteeVotes.Where(v => v.TenderId == open.Id).ToListAsync(), v => v.MemberUserId == first!.Id);
        var it = await db.Departments.SingleAsync(d => d.Name == "IT");
        Assert.All(await db.PurchaseRequisitions.ToListAsync(), r => Assert.Equal(it.Id, r.DepartmentId));

        // the Department Manager seat is the first committee person; the last one is the member with the missing step
        var scoring = await TenderAsync(kit, "Hand cream");
        var ev1 = await kit.Users.FindByEmailAsync("ev1@team.example");
        var ev4 = await kit.Users.FindByEmailAsync("ev4@team.example");
        Assert.Equal(ev1!.Id, scoring.CommitteeMembers.Single(m => m.MemberRole == Statuses.CommitteeRole.Department).UserId);
        Assert.False(await db.EvaluationCommitteeSubmissions.AnyAsync(s => s.TenderId == scoring.Id && s.EvaluatorUserId == ev4!.Id));

        // the first suppliers use the e-mails of the file
        var first3 = await db.SupplierProfiles.Include(s => s.User).Where(s => s.User.Email!.EndsWith("@team.example")).OrderBy(s => s.Id).ToListAsync();
        Assert.Equal(["Petra Glass Works", "Amman Pack Solutions", "Jordan Valley Closures"], first3.Select(s => s.CompanyName));
        Assert.Equal(Statuses.OnboardingStatus.Completed, (await kit.Users.FindByEmailAsync("sup1@team.example"))!.OnboardingStatus);

        // the Publish screen still works for the requesting department: fixed positions are filled, the Department Manager is the IT person who is not fixed
        var fixedPeople = await CommitteeDirectory.FixedReviewersAsync(db);
        Assert.All(fixedPeople, person => Assert.NotNull(person));
        var fixedIds = fixedPeople.Select(p => p!.Id).ToArray();
        var managers = await CommitteeDirectory.EligibleEvaluators(db).Where(u => u.DepartmentId == it.Id && !fixedIds.Contains(u.Id)).ToListAsync();
        Assert.Equal("Abdallah EV #1", Assert.Single(managers).FullName);
    }

    [Fact]
    public async Task An_account_with_another_role_is_never_changed()
    {
        using var kit = await NewKitAsync();
        var existing = await kit.AddUserAsync("ev1@team.example", Roles.Requester);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, DemoDataSeeder.ParseShowcaseCast(PeopleFile)));
        Assert.Contains("ev1@team.example", error.Message);
        Assert.Equal("Test Requester", (await kit.Users.FindByIdAsync(existing.Id))!.FullName);
    }

    [Fact]
    public async Task The_default_team_works_as_it_is()
    {
        using var kit = await NewKitAsync();
        var cast = DemoDataSeeder.DefaultShowcaseCast;
        Assert.True(await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, cast));   // the department rules of the cast are checked here
        var db = kit.Db;

        // every seat has its own account with the name of the team
        foreach (var person in cast.Requesters.Concat([cast.Officer, cast.Manager]).Concat(cast.Committee).Concat(cast.Top!))
            Assert.Equal(person.Name, (await kit.Users.FindByEmailAsync(person.Email))!.FullName);
        Assert.Equal(4, cast.Top!.Length);
        Assert.Equal(cast.Requesters[0].Department, cast.Committee[0].Department);      // the Department Manager works in the requesting department

        // exactly four active Top Committee accounts: the team (the demo account top@lumiere.local is switched off)
        var topRole = await db.Roles.SingleAsync(r => r.Name == Roles.TopCommittee);
        var active = await db.Users.Where(u => u.IsActive && db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == topRole.Id)).Select(u => u.Email!).ToListAsync();
        Assert.Equal(cast.Top.Select(p => p.Email).Order(), active.Order());

        // the supplier logins of the team are the first approved companies
        var petra = await db.SupplierProfiles.Include(s => s.User).SingleAsync(s => s.CompanyName == "Petra Glass Works");
        Assert.Equal(cast.SupplierEmails[0], petra.User.Email);
        Assert.Equal(cast.SupplierEmails.Length + 4, await db.SupplierProfiles.CountAsync());   // the team's suppliers + 3 made-up approved + 1 pending
    }

    // ───────────────────────── the old demo accounts ─────────────────────────

    private static async Task<AccountTestKit> KitWithOldAccountsAsync()
    {
        var kit = await NewKitAsync();
        await kit.AddUserAsync("lab.technical@demo.local", Roles.EvaluationCommittee);
        await kit.AddUserAsync("lab.officer@demo.local", Roles.SourcingOfficer);
        await kit.AddUserAsync("lab.top1@demo.local", Roles.TopCommittee);
        await kit.AddUserAsync("lab.supplier1@demo.local", Roles.Supplier, supplierStatus: Statuses.SupplierStatus.Approved);
        var technical = await kit.Users.FindByEmailAsync("lab.technical@demo.local");
        kit.Db.StandingCommitteeMembers.Add(new StandingCommitteeMember { PositionCode = Statuses.CommitteeRole.Technical, UserId = technical!.Id });   // the Admin page still names an old account
        await kit.Db.SaveChangesAsync();
        return kit;
    }

    [Fact]
    public async Task Old_demo_accounts_get_real_names_and_the_old_committees_are_switched_off()
    {
        using var kit = await KitWithOldAccountsAsync();
        var cast = DemoDataSeeder.ParseShowcaseCast(PeopleFile);
        Assert.True(await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, cast));
        Assert.True(await DemoDataSeeder.TidyDemoAccountsAsync(kit.Db, kit.Users, cast, retireOldCommittees: true) > 0);

        var officer = await kit.Users.FindByEmailAsync("lab.officer@demo.local");
        Assert.Equal("Reem Tamimi", officer!.FullName);                    // a real name; the role and the e-mail stay
        Assert.True(officer.IsActive);
        Assert.True(await kit.Users.IsInRoleAsync(officer, Roles.SourcingOfficer));
        Assert.True(await kit.Users.CheckPasswordAsync(officer, AccountTestKit.Password));

        Assert.False((await kit.Users.FindByEmailAsync("lab.technical@demo.local"))!.IsActive);    // old committee accounts are off, never deleted
        Assert.False((await kit.Users.FindByEmailAsync("lab.top1@demo.local"))!.IsActive);
        Assert.True((await kit.Users.FindByEmailAsync("ev1@team.example"))!.IsActive);             // the people of the story stay on

        var supplier = await kit.Db.SupplierProfiles.Include(p => p.User).SingleAsync(p => p.User.Email == "lab.supplier1@demo.local");
        Assert.Equal("Jerash Closures Factory", supplier.CompanyName);
        Assert.Equal("Tamer Khasawneh", supplier.ContactPerson);

        // the fixed position that named the old account now names the person of the story, so a tender can still be published
        var technicalSeat = await kit.Db.StandingCommitteeMembers.Include(s => s.User).SingleAsync(s => s.PositionCode == Statuses.CommitteeRole.Technical);
        Assert.Equal("ev3@team.example", technicalSeat.User.Email);
        Assert.All(await CommitteeDirectory.FixedReviewersAsync(kit.Db), person => Assert.NotNull(person));
    }

    [Fact]
    public async Task While_the_old_seed_is_on_the_old_committees_only_get_new_names()
    {
        using var kit = await KitWithOldAccountsAsync();
        var cast = DemoDataSeeder.ParseShowcaseCast(PeopleFile);
        await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, cast);
        await DemoDataSeeder.TidyDemoAccountsAsync(kit.Db, kit.Users, cast, retireOldCommittees: false);

        var technical = await kit.Users.FindByEmailAsync("lab.technical@demo.local");
        Assert.True(technical!.IsActive);                                    // the old LAB seed stops the application when its account is inactive
        Assert.Equal("Yazan Abu-Odeh", technical.FullName);
    }

    [Fact]
    public async Task Tidying_twice_changes_nothing_the_second_time_and_never_touches_other_accounts()
    {
        using var kit = await KitWithOldAccountsAsync();
        var real = await kit.AddUserAsync("someone.real@gmail.example", Roles.EvaluationCommittee);
        var cast = DemoDataSeeder.ParseShowcaseCast(PeopleFile);
        await DemoDataSeeder.BuildShowcaseAsync(kit.Db, kit.Users, AccountTestKit.Password, DateTime.UtcNow, cast);
        Assert.True(await DemoDataSeeder.TidyDemoAccountsAsync(kit.Db, kit.Users, cast, retireOldCommittees: true) > 0);
        Assert.Equal(0, await DemoDataSeeder.TidyDemoAccountsAsync(kit.Db, kit.Users, cast, retireOldCommittees: true));

        var untouched = await kit.Users.FindByIdAsync(real.Id);
        Assert.True(untouched!.IsActive);                                    // only the old demo e-mails are ever switched off
        Assert.Equal("Test EvaluationCommittee", untouched.FullName);
    }
}
