# HMS Build Plan (step by step, end to end)

Companion to [PRD.md](PRD.md), [schema.sql](schema.sql) and [ER-diagram.md](ER-diagram.md).
Four weeks, one vertical slice at a time.

## Phase 0: Setup (half a day)
- [x] `git init`, then create this layout:
  ```
  HMS/
  ├── backend/   (Hms.sln: Hms.Api, Hms.Modules.*, Hms.Tests)
  ├── frontend/  (Angular 21 app)
  ├── docker-compose.yml  (SQL Server 2022 only, for now)
  └── docs/
  ```
- [x] Install the .NET SDK, Node and Angular CLI, and Docker.
- [x] Start SQL Server 2022 in Docker.
- [x] Add a GitHub Actions workflow that builds and tests on every push.

## Phase 1: Walking skeleton (week 1)
Get one thin slice working from the browser to the database before building any feature.

### Backend
- [x] Create the Web API project and one `HmsDbContext`. Use one schema per module (`core`, `patient`, `opd`, `ipd`, `billing`) and one folder per module.
- [x] Express `schema.sql` as EF Core entities (Phase 1 covers core + patient only; opd, ipd and billing tables arrive with their own slices and migrations) and Fluent configuration, then create the first migration. `schema.sql` is a design reference, not something to run. The model must include:
  - the filtered unique indexes;
  - the `rowversion` columns;
  - the sequences (`MrnSeq`, `InvoiceSeq`);
  - the persisted computed columns.
- [x] Add ASP.NET Core Identity with `Guid` keys, a login endpoint that returns a JWT and refresh token, and roles. Put the active `BranchId` in the JWT.
- [x] Add a global query filter on `BranchId` and an `ICurrentUser` service that reads the claims.
- [x] Add a `SaveChanges` override on the DbContext (not an interceptor: it needs per-save state) that fills `CreatedBy`/`UpdatedAt` and writes `AuditLog` rows.
- [x] Seed the branch, roles, an admin user and the services.
- [x] Build the Patients feature: register with an MRN from the sequence, search by name, phone or MRN, a duplicate warning, and soft delete.

### Frontend
- [x] Scaffold the Angular app with PrimeNG, an auth interceptor, role route guards, and a layout with a role-based menu.
- [x] Build the login page, the patient list and search page, and the register form.

### Tests (do these now)
- [x] Set up xUnit with Testcontainers (SQL Server).
- [x] Write a test that asserts a user from branch A cannot see branch B data.

## Phase 2: Clinical flow (week 2)
Build in this order; each step depends on the previous one.
- [x] **Staff and doctors.** Admin screens plus doctor schedules.
- [x] **Appointments.**
  - The unique index is the real guard. Catch the duplicate-key error and return 409.
  - Add slot generation from the schedule, plus reschedule and cancel.
  - Add the daily queue per doctor.
- [x] **Consultation and prescription.** Medicine catalog, plus the doctor's screen for vitals, diagnosis and prescriptions.
- [x] **IPD.** (done: wards and beds, the admission state machine with transfer, the polling bed board, ward setup, admission requests and discharge)
  - Wards and beds.
  - Admission state machine (`Requested -> Admitted -> Discharged`) with transfer, using the two open-assignment unique indexes.
  - Occupancy board, polling every 5 seconds. Use SignalR later only if there is time.

## Phase 3: Billing, dashboard, audit (week 3)
- [ ] **Billing.**
  - Service catalog.
  - Invoice generation from consultations (one line each) and bed assignments (bed-days). Set `SourceType`/`SourceId` on every line.
  - Payments and refunds.
  - Finalize, which makes the invoice immutable, and void with a reason.
  - Unit-test all money logic.
  - PDF invoice (QuestPDF).
- [ ] **Dashboard.** Revenue, OPD count, occupancy and top diagnoses with ECharts, filtered by branch and date.
- [ ] **Audit viewer.** Admin-only screen over the audit log.
- [ ] **Patient timeline.** Visits, admissions, prescriptions and invoices in one view.

## Phase 4: Hardening and shipping (week 4)
- [ ] Playwright E2E for the main journey: register, book, consult, admit, bill, pay.
- [ ] Check performance: indexes in place and p95 under 500 ms.
- [ ] OWASP pass: rate-limit login, set CORS, check authorization on every endpoint.
- [ ] Dockerfiles and a full Compose file (API, web, DB), plus a backup script.
- [ ] Deploy and write the README.
- [ ] Stretch, only if time is left: pharmacy, SignalR.

## Rules throughout
- Build each feature as a vertical slice: entity, migration, endpoint, test, Angular screen. Don't build all the backend first.
- Use DTOs at the API boundary; never return entities.
- Use `decimal` for all money.
- When behind schedule, cut scope instead of extending the schedule (PRD section 11).

## Gaps in the docs to fix first
- [ ] `PRD.md` refers to `db/schema.sql`, but the file is at `docs/schema.sql`.
- [ ] `Cancelled` is an admission status in the schema but not in the PRD lifecycle. Decide whether it is allowed (suggestion: `Requested -> Cancelled` only).
- [ ] The PRD doesn't say how bed-days are counted (calendar days or 24-hour blocks). Decide before building billing.
