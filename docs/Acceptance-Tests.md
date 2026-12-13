# Factory acceptance checks

The release was exercised with .NET 10.0.404 and the SQLite provider. The test project runs real ASP.NET Core requests with separate sign-in cookies, antiforgery tokens and migrated databases. Each case uses isolated data. Sample records can be reused in these manual scenarios on a fresh Development database.

| ID | Setup and action | Expected result | Verification |
| --- | --- | --- | --- |
| F01 | As a visitor, search for `mi`, choose Cat and enable HDB suitability. Open Miso. | One matching pet with photo, story, partner and a login-to-apply link. A missing name shows an empty result. | Passed, HTTP tests and browser walkthrough. |
| F02 | Register, open My profile, log out and revisit a private API endpoint. Sign in after opening a pet’s application link. | New accounts are adopters. Logout ends access. The sign-in form preserves the local return path. Invalid duplicate registrations and missing request tokens are rejected. | Passed, HTTP tests. |
| F03 | Apply for Buddy twice as one adopter. Use a second adopter and a staff member from another partner to open the first application directly. | One pending application per adopter and pet. The unrelated accounts cannot read or review the first person’s submission. | Passed, HTTP tests. |
| F04 | Submit two applications for Buddy. Approve one as Northside staff and check both records. | The first becomes Approved, the other becomes Not approved, and Buddy becomes Adopted. Further submissions are refused. | Passed, HTTP tests. |
| F05 | Two authorized reviewers attempt approvals for two different applications for the same pet at the same time. | One approval succeeds, the other receives a conflict, and the database contains exactly one approved adoption. | Passed, concurrent integration test. |
| F06 | Edit a pending application, attempt a withdrawal using the old version, then withdraw using the current version and reapply. | Stale write is rejected. Valid withdrawal and resubmission succeed. | Passed, HTTP tests. |
| F07 | As admin, create and rename a partner, create a pet, place it on hold, reopen it and record an application on behalf of a registered adopter. | Public pages show the new data. On-hold pets reject applications. Linked records protect the listing. A declined application and then the unlinked pet and partner can be removed. | Passed, MVC form tests. |
| F08 | Create a north-side event ending before it starts. Fix the dates. Repeat with an east-side staff account choosing the north partner. | Invalid interval shows a form error. The scoped staff account can create a valid event. Cross-partner writes fail. | Passed, form and boundary tests. |
| F09 | As an adopter, add a five-star review, edit it to four stars, then delete it. Test rating boundaries 0, 1, 5 and 6. | One row per adopter and partner. Only values 1–5 are accepted. | Passed, form and unit tests. |
| F10 | As admin, try assigning staff access without a partner. Demote a signed-in staff user to adopter and reuse the staff session. | Staff require an organization. The old sign-in session loses access. Signing in again grants the new role. | Passed, Identity integration test. |
| F11 | Reopen the same database under a second app host. Separately start a fresh Production database. | Existing applications survive, sample pets are not duplicated, and Production starts without demo users or a demo password file. | Passed, lifecycle tests. |
| F12 | Display ages 0, 1, 11, 12, 13 and 36 months. | Labels use months, years, or both, including “Under 1 month” at zero. | Passed, six unit cases. |

## Repeat the automated run

```sh
dotnet test tests/AdoptionCenter.Tests --logger "trx;LogFileName=acceptance.trx"
```

The project contains **24 passing test cases**, including parameterized boundaries. Test results are written under the test project’s `TestResults` directory with the command above.

## SQL Server lab check

The SQL Server provider was compiled and its idempotent migration script was generated. A live Windows SQL Server Express run remains a local acceptance check. Start SQL Server Express, select the provider using the README instructions, repeat F03–F04 and run the following query against `CheungCheungAdoption` in SSMS. For each adopted pet with applications, expect one approved row. Here `1` is the stored value for Approved and `2` is Adopted.

```sql
SELECT p.PetName,
       COUNT(a.ApplicationId) AS TotalApplications,
       SUM(CASE WHEN a.ApplicationStatus = 1 THEN 1 ELSE 0 END) AS ApprovedApplications
FROM Pets AS p
JOIN Applications AS a ON a.PetId = p.PetId
WHERE p.AdoptionStatus = 2
GROUP BY p.PetId, p.PetName;
```

For a class demonstration, capture the adopter status page and the matching staff decision on your own machine.
