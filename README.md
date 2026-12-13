# Cheung Cheung’s Adoption Center

A Singapore pet adoption application for ESE3014. Visitors can meet cats and dogs from partner shelters. Adopters apply and track decisions. Staff manage their organization’s listings, events and applications. The solution contains the website, server code, database migrations and automated tests.

## Run in Visual Studio Code

1. Install the **.NET 10 SDK** for your operating system. Install the **C# Dev Kit** extension in VS Code if you want to launch with F5. [Download the SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) · [C# Dev Kit](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csdevkit)
2. Extract the ZIP. In VS Code, choose **File → Open Folder** and select the folder containing `CheungCheungAdoption.slnx`.
3. Open **Terminal → New Terminal** and run the following command from that folder.

```sh
dotnet run --project src/AdoptionCenter
```

4. Open **http://localhost:5080**. The first run restores NuGet packages, applies the SQLite migration and creates six pet listings, two partner organizations, one event and four local accounts. Subsequent runs keep your changes.
5. To debug, stop the terminal server with **Ctrl+C** and press **F5**. Choose **Run Adoption Center**. Breakpoints in the controllers and services work from this launch profile.

If the terminal cannot find `dotnet`, restart VS Code after installing the SDK and run `dotnet --list-sdks`. Look for an entry beginning with `10.0.`. If port 5080 is busy, stop the earlier instance or use `dotnet run --project src/AdoptionCenter -- --urls http://localhost:5081`.

## Try the three roles

The **Development** profile generates a fresh demo password on first use and writes it to **`src/AdoptionCenter/App_Data/demo-credentials.txt`**. Open that file locally in VS Code. All four local demo accounts use the password from that file. You can also use **Create account** to register your own adopter.

| Sign in as | What to try |
| --- | --- |
| `adopter@adoption.test` | Search for Buddy, open his profile, apply, then choose **My account → My applications**. |
| `staff@adoption.test` | Open **Management → Applications**. Review Buddy’s application for Northside Animal Friends. |
| `east@adoption.test` | Manage the East Coast listings, including Miso. This account sees the East Coast application queue. |
| `admin@adoption.test` | Work across both organizations. Add a partner and assign a registered user a staff role and organization. |

**A short demo.** Keep the adopter signed in in one browser and open a private window for Northside staff. Submit an application for Buddy, approve it in the staff window, then click **Check latest status** in the adopter window. The application shows **Approved**. Buddy moves from **Available** to **Adopted** and stays visible when the listing filter is set to **All** or **Adopted**.

The starter profiles, contact information, events and shelter assessments are fictional. The demo photos are bundled so the seeded listings load offline after the first package restore.

## Use the lab’s SQL Server Express setup

SQLite is the default for a quick local start on Windows, macOS and Linux. The solution includes a separate native EF Core migration for SQL Server. On your Windows lab machine, start the **SQL Server (SQLEXPRESS)** service and run the following commands from the solution folder. Your Windows account needs permission to create the project database or apply the schema to an existing empty project database.

```powershell
dotnet user-secrets set "Database:Provider" "SqlServer" --project src/AdoptionCenter
dotnet run --project src/AdoptionCenter
```

The default instance is `.\SQLEXPRESS` and the database is `CheungCheungAdoption`. Open SSMS using Windows Authentication to inspect it. For LocalDB or another instance, set the connection string before starting the app. This example selects LocalDB.

```powershell
dotnet user-secrets set "ConnectionStrings:SqlServer" "Server=(localdb)\MSSQLLocalDB;Database=CheungCheungAdoption;Trusted_Connection=True;TrustServerCertificate=True" --project src/AdoptionCenter
```

The project applies migrations at startup. For an SSMS demonstration, select the project database and open `database/Initial-SqlServer.sql`. This is the idempotent schema script for the same migration. On the first Development run against an empty SQL Server database, the app writes `src/AdoptionCenter/App_Data/demo-credentials-sqlserver.txt`. Each provider has its own records and local demo credentials. To switch back, run the following command and restart.

```powershell
dotnet user-secrets remove "Database:Provider" --project src/AdoptionCenter
```

## Where to find the code

All paths below the first two rows are relative to `src/AdoptionCenter/`.

| Part | Location | Start here to understand |
| --- | --- | --- |
| VS Code configuration | `.vscode/` at the solution root | F5 launch and build task |
| Tests and acceptance cases | `tests/AdoptionCenter.Tests/`, `docs/Acceptance-Tests.md` at the solution root | Repeatable checks and a demonstration sequence |
| Application setup | `Program.cs` | Dependency injection, routing, Identity and provider choice |
| Domain and form inputs | `Models/Entities.cs`, `Models/Forms.cs` | Six ERD entities and server-side input validation |
| Database | `Data/AdoptionDb.cs`, `Data/Migrations/`, `Data/Seed.cs` | Keys, relationships, migrations and sample records |
| Search and listing pages | `Services/PetCatalog.cs`, `Controllers/PublicController.cs`, `Views/Public/` | Name, species, HDB and availability filters, partner events and reviews |
| Accounts | `Services/AccountService.cs`, `Controllers/AccountController.cs`, `Views/Account/` | Registration, sign-in, profile and logout |
| Applications | `Services/AdoptionService.cs`, `Controllers/ApplicationsController.cs`, `Views/Applications/` | Submission, edits, withdrawal and decisions |
| Management | `Services/AccessScope.cs`, `Controllers/ManagementController.cs`, `Views/Management/` | Role checks, organization scope and CRUD |
| Blazor | `Components/ApplicationGrid.razor` | Sortable, searchable staff queue using QuickGrid |
| JSON API | `Controllers/ApiController.cs` | Pet catalogue, cookie authentication and application endpoints |
| Front end | `Views/Shared/`, `wwwroot/site.css`, `wwwroot/site.js`, `wwwroot/images/` | Shared layout, responsive design, photos and live status checks |

The MVC views and JSON API both use the same search and adoption services. **Check latest status** calls the custom JSON endpoint and refreshes the decision when the saved version changes. Staff see only applications for their assigned organization. Administrators have system-wide management access.

## How the ERD translates into tables

| ERD entity | Stored data and relationships |
| --- | --- |
| USER | `AspNetUsers` holds profile fields, optional organization and the Identity password hash. `AspNetUserRoles` and `AspNetRoles` supply the role. A newly registered adopter has no organization. |
| ORGANIZATION | `Organizations` contains each partner’s contact and address details. A partner can exist before any pets, events or reviews are added. |
| PET | `Pets` links to one organization and one listing user. The species is Cat or Dog. Age is stored in months so kittens and puppies display accurately. |
| ADOPTION_APPLICATION | `Applications` links to the applicant, pet, receiving organization and optional reviewer. A composite foreign key ensures the receiving organization matches the pet. The form also keeps the submitted callback number and other-pets answer from the storyboard. |
| ORGANIZATION_EVENT | `Events` links to one host. Start and end use Singapore local time. The end must be later than the start. |
| USER_REVIEW | `Reviews` links an adopter to a partner, with a 1–5 rating, comment and date. Each adopter can maintain one review per partner. |

A pending application can be edited or withdrawn. Approving a pending application adopts the pet and closes its other pending applications in one database transaction. Filtered unique indexes guard against duplicate pending applications from the same person and multiple approvals for a pet. Editing a stale record returns a conflict. An approved adoption record and pets with application history are retained.

## Test and demonstrate

```sh
dotnet test tests/AdoptionCenter.Tests
```

Tests create temporary SQLite databases and isolated browser-cookie sessions. The supplied acceptance checklist identifies the behaviours exercised and the SQL Server check to run on your lab machine. [Acceptance tests](docs/Acceptance-Tests.md) · [REST API with PowerShell example](docs/Rest-API.md)

For your course report, record the changes your team makes, collect your own demonstration evidence and complete the AI-use declaration in the supplied template.

## Materials and assets

The design follows the supplied proposal, storyboard, six-entity ERD and site map. Labs 1–2 inform the HTML, CSS, JavaScript and SQL Server setup. Lab 3 informs the relational schema. Lab 4 informs the .NET and Blazor implementation. Labs 5–6 inform EF Core, seeded accounts, Identity roles, scoped queries and QuickGrid. The custom MVC API, adoption rules and test suite address the application-layer and developer-workflow criteria in the rubric.

The housing guide links to HDB’s current guidance. Each bundled photo is credited by its Pexels asset identifier and source. [HDB housing guidance](https://www.hdb.gov.sg/managing-my-home/home-ownership/keeping-pets) · [Photo sources](docs/Photo-Sources.md)
