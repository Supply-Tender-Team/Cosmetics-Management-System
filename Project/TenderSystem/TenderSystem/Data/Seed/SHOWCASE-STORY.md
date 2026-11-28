# Showcase story (for presenting the system)

A cosmetics company, **Lumiere**, buys bottles, tubes, jars and cartons. Every stage of the process has one request or tender that waits for
**exactly one step**, so each part can be shown live without preparing anything first.

## Switch it on

1. In your local `.env`: `SEED_SHOWCASE=true` (Development only) and `SEED_TEST_PASSWORD=...`. That password is the password of every account of the story.
2. **Who the people are:** by default the project team itself (`DemoDataSeeder.ShowcaseTeam.cs`: one account per seat, so every teammate signs in with
   their own e-mail). To use other people without touching the code, create `App_Data/showcase-accounts.csv` (git ignores `App_Data`): it replaces the team.
3. Start the project. The story is added once (marker: one audit row `DemoShowcaseSeeded`) and is never changed or repeated on the next start.
   If something cannot be created (for example an e-mail already exists with another role) nothing is saved and the log says why. The application still starts.
4. Start again from nothing: run `clear-data-keep-admin.sql`, then start the project with the same setting.

The code is `DemoDataSeeder.Showcase.cs` (it only adds data, it changes no screen and needs no migration). The tests are `TenderSystem.Tests/Seed/ShowcaseSeedTests.cs`.
Demo accounts are marked "setup done", so none of them asks for the fingerprint or face setup (the supplier that waits for approval is not marked:
it does the setup after the Admin approves it, like a real supplier).

### The people file (optional: only to replace the team)

```
FullName,Email,Role,Department,JobTitle
Some Name,name@example.com,Requester,IT,Planner
...
,supplier@example.com,Supplier,,
```

- Roles are the real role names: `Requester` (1 or 2), `SourcingOfficer` (1), `SourcingManager` (1), `EvaluationCommittee` (exactly the first 4 are used),
  `TopCommittee` (4, or none), `Supplier` (up to 6: only the e-mail is read). No commas inside a value. Lines starting with `#` are ignored.
- The Department is the **name** of a department. The tenders belong to the department of the first requester, so the **first** `EvaluationCommittee` person
  must work in that same department (he is the Department Manager of the committee).
- An account that already exists keeps its e-mail and password and only gets the name of the file. If it exists with **another role** the seed stops and says which one.
- With four `TopCommittee` people, the old demo Top Committee accounts (`@lumiere.local`, `@demo.local`) are **switched off** (not deleted), because the
  Top Committee screens need exactly four active members. The first `TopCommittee` person is the one who casts the last vote in the story.
- The first `Supplier` e-mails become the first three companies below (Petra, Amman Pack, Jordan Valley). The other companies use made-up addresses and are background.
- With the default team the same happens: four Top Committee people, so the old demo Top Committee accounts are switched off.

## Who plays what

| Part in the story | Default team (`DemoDataSeeder.ShowcaseTeam.cs`) | Made-up team (used by the tests) |
|---|---|---|
| Requester (all requests) | Dana Dep #1 (IT) | Lina Haddad (+ Khaled Mansour) |
| Sourcing Officer | Nada SF | Omar Khalil |
| Sourcing Manager | Dana SM | Samer Odeh |
| Committee 1: Department Manager | Abdallah EV #1 (IT) | Tariq Barakat |
| Committee 2: Department Financial Officer | sara EV #2 | Dina Abu-Khalil |
| Committee 3: Sourcing Department Representative | Deyaa EV #3 | Maha Qasem |
| Committee 4: Financial Manager (**the member with a step left**) | Marwa EV #4 | Rami Shawabkeh |
| Top Committee 1 (**casts the last vote**) | Wadea TopComm #1 | Hassan Al-Qudah |
| Top Committee 2, 3, 4 | Wadea TopComm #2, Abdallah TopComm #3, Deyaa TopComm #4 | Nadia Farouk, Walid Jaber, Sahar Mubarak |
| Admin | the existing admin account | the existing admin account |

Suppliers (all approved unless marked): **Petra Glass Works** (the main supplier actor), **Amman Pack Solutions**, **Jordan Valley Closures**,
Zarqa Plastics Industries, Aqaba Carton & Print, Levant Label House, and **Gulf Aroma Ingredients** (Pending: waits for the Admin).
The first three companies are the logins of the team's three supplier e-mails (the contact people shown on the company pages are made up); the other companies use made-up addresses and are background.

## The one step of each part

| # | Sign in as | Open | The one step |
|---|---|---|---|
| 1 | Requester | Request: *Amber glass dropper bottles 30 ml for the Vitamin C serum* (Draft) | Submit it |
| 2 | Requester | Request: *Airless pump bottles 50 ml for the night cream* (Returned) | Read the note and the question of the Officer, fix it, submit again |
| 3 | Requester | New request | Create a request from nothing |
| 4 | Officer | Request: *Rigid gift boxes for the Ramadan collection* (Submitted) | Approve it or return it |
| 5 | Officer | Request: *Aluminium-lid cream jars 100 ml for the body butter* (Approved) | Create the tender: criteria, the Department Manager, suppliers, publish |
| 6 | Officer | Tender: *Folding cartons for the serum line* (Draft) | Choose suppliers, publish, send the invitations |
| 7 | Petra, Amman Pack or Jordan Valley | Tender: *PET shampoo bottles 250 ml with flip-top caps* (4 invitations Pending) | Accept the invitation |
| 8 | Petra | Tender: *Lip balm tubes 5 g with printed sleeves* (a draft offer; Amman Pack and Jordan Valley accepted but have no offer yet; Zarqa declined) | Submit the offer (the other two can make theirs from nothing) |
| 9 | Officer | Same tender, Clarifications | Answer the supplier's question about the sleeve artwork |
| 10 | Officer | Tender: *Glass perfume bottles 50 ml with mist pumps* (3 offers Submitted, deadline passed) | Review the compliance of each offer |
| 11 | Officer | Tender: *Aluminium sachets for sheet masks* (3 offers Compliant, deadline passed) | Send to the committee |
| 12 | Committee 4 | Tender: *Hand cream tubes 75 ml* (3 members are Ready) | Score the third offer, press Ready |
| 13 | Committee 4 | Tender: *Foaming hand-wash bottles 300 ml* (3 of 4 votes) | Confirm the recommendation (the 4th vote creates the report) |
| 14 | Officer | Tender: *Mascara tubes and brushes* (report ready) | Send to the Manager (Evaluation tracking) |
| 15 | Manager | Tender: *Airless eye-cream jars 15 ml* (report waiting) | Approve (it goes to the Top Committee) |
| 16 | Top Committee 1 | Tender: *5-ply shipping cartons with dividers* (3 of 4 approvals) | Cast the 4th vote: the tender is awarded |
| 17 | Officer or Petra | Tender: *Glass cream jars 50 ml with silver lids* (Awarded) | Show the finished result, the award and its history |
| 18 | Admin | Suppliers: *Gulf Aroma Ingredients* (Pending) | Approve it |
| 19 | Admin | Evaluation committee page | Show the three fixed positions |

Tender and request numbers are made like the real screens make them (`TND-2026-0012`, `PR-2026-0007`), so look the tender up by its title.

## The old demo accounts (DEMO, LAB, test accounts)

Every start with `SEED_SHOWCASE=true` also tidies the accounts of the older seeders (`DemoDataSeeder.ShowcaseTidy.cs`). It never deletes anything and never
changes an e-mail, a password, a role or a department:

- they get **real names and job titles** (for example `lab.officer@demo.local` is now Reem Tamimi, Sourcing Officer) and the old supplier accounts get real
  company and contact names (instead of "LAB Packaging 1");
- the old **Evaluation Committee and Top Committee** demo accounts are **switched off**, so the only active committee accounts are the people of the story.
  This part runs **only when `SEED_DEMO_DATA=false`**, because the old LAB seed stops the application when one of its accounts is inactive;
- a fixed committee position of the Admin page that still names an old demo account is given to the person of the story.

For a user list with **only** the people of the story, do this once on a machine: set `SEED_DEMO_DATA=false` (and `SEED_TEST_USERS=false` if you also do not want the
`@lumiere.local` accounts back), run `clear-data-keep-admin.sql`, and start with `SEED_SHOWCASE=true`. A database that keeps the old data still works: the old
accounts are only renamed (and switched off when `SEED_DEMO_DATA=false`). The old LAB and DEMO tenders keep their titles.

## Good to know

- Dates are relative to the moment the story is created (for example the draft's deadline is 21 days later, the "offers to check" deadline passed 6 hours ago).
  If you seed the day before, everything still works the next day, except that very short deadlines may have passed.
- The three fixed committee positions of the Admin page are filled with committee persons 2, 3 and 4 only when they are empty.
- All six approved suppliers can be invited to a new tender. The offers use realistic prices in JOD with 16% sales tax.
- No documents are uploaded: the story has no supplier files, no offer attachments and no fake fingerprints or faces.
- The accounts exist from the start, so the "create employees from an Excel file" command of the Admin cannot create the same people again (it would show them as already existing).
- The Top Committee decides **4 of 4**: one Reject or Retender vote ends it differently.
