# PRD: Hospital Management System (HMS), MVP v1.1

## 1. Overview
**Product:** Web-based HMS for a 50–150-bed multispecialty hospital, designed to support multiple branches.
**Problem:** Patient data, appointments, admissions and billing live on paper and spreadsheets. This causes duplicate records, scheduling conflicts, billing errors and no visibility into occupancy or revenue.
**Vision:** One system that follows a patient from registration to discharge and payment.

## 2. Goals and success metrics
| Goal | Metric (target) |
|---|---|
| Faster registration | Under 2 minutes per new patient |
| No double-booked doctors | 0 conflicting appointments (enforced by DB constraint) |
| Accurate billing | 100% of invoice lines traceable to a service rendered |
| Bed visibility | Occupancy board reflects changes within 5 s |
| Responsiveness | p95 API response under 500 ms |

## 3. Non-goals (MVP)
Insurance claims, radiology/PACS, HR and payroll, procurement, telemedicine, mobile apps, HL7/FHIR integration, tax, multi-currency. Pharmacy and Lab come after the MVP.

## 4. User roles
| Role | Primary needs |
|---|---|
| Admin | Users, roles, branches, master data, reports |
| Receptionist | Register patients, book appointments, collect payments |
| Doctor | Schedule, consult, diagnose, prescribe, request admission |
| Nurse | Admitted patients, bed status |
| Billing clerk | Invoices, payments, refunds |
| Management | Read-only dashboards (all or selected branches) |

## 5. Decisions (resolved from open questions)
| Question | Decision |
|---|---|
| Single or multi-branch? | **Multi-branch capable.** MVP runs with one seeded branch. Branch-owned data carries `BranchId`; EF Core global query filter limits users to their branches; `BranchId` goes in the JWT. Patients are hospital-wide. |
| Currency / tax | One currency, no tax. Money is `decimal(18,2)`. |
| Several appointments per patient per day | Allowed. Only the same doctor and time slot is blocked. |
| Database | SQL Server 2022 (Docker for dev). |

## 6. Functional requirements
P0 = must have, P1 = should have.

**6.1 Auth and access (P0)**
- FR-1 Email/password login, JWT + refresh tokens (ASP.NET Core Identity).
- FR-2 Role-based access on every endpoint and menu item.
- FR-3 Users are assigned to one or more branches; the active branch is a JWT claim.
- FR-4 Audit log of who viewed or changed patient data.

**6.2 Patient management (P0)**
- FR-5 Register patient (demographics, contact, emergency contacts, allergies); generate unique MRN.
- FR-6 Search by name, phone or MRN; warn on likely duplicates.
- FR-7 Patient timeline: visits, admissions, prescriptions, invoices.

**6.3 OPD (P0)**
- FR-8 Doctor weekly schedules and slot length.
- FR-9 Book, reschedule, cancel appointments. Overlap for the same doctor is rejected.
- FR-10 Daily queue per doctor.

**6.4 Doctor portal (P0)**
- FR-11 Record consultation (complaint, vitals, diagnosis, notes).
- FR-12 Prescription from medicine catalog.
- FR-13 Request admission.

**6.5 IPD (P0)**
- FR-14 Manage wards and beds.
- FR-15 Admit, transfer, discharge. One bed per admission at a time; one admission per bed at a time.
- FR-16 Bed occupancy board.

**6.6 Billing (P0)**
- FR-17 Service and tariff catalog.
- FR-18 Generate invoice lines from consultations and bed-days.
- FR-19 Payments (cash, card, partial), refunds, PDF invoice.

**6.7 Dashboard (P1)**
- FR-20 Revenue, OPD count, occupancy, top diagnoses, filterable by branch and date.

## 7. Business rules
- A doctor cannot have two non-cancelled appointments starting at the same time (unique filtered index).
- Bed status: `Available`, `Occupied`, `Cleaning`, `Maintenance`.
- Admission lifecycle: `Requested -> Admitted -> Discharged` (transfers are bed reassignments while `Admitted`). Invalid transitions are rejected.
- A bed can have only one open assignment; an admission can have only one open assignment (unique filtered indexes).
- A finalized invoice is immutable. Corrections are made by refund or void with reason.
- Patient records are soft-deleted only.
- A user may only read or write data of branches assigned to them.

## 8. Non-functional requirements
- **Security:** HTTPS, hashed passwords, least privilege, OWASP Top 10 review, audit trail. Practice project: no real patient data. A real deployment needs compliance review (HIPAA or local law).
- **Performance:** p95 under 500 ms for common reads; indexes on search columns.
- **Reliability:** versioned EF Core migrations; scheduled database backups.
- **Concurrency:** `rowversion` column on mutable tables for optimistic concurrency.
- **Usability:** responsive, desktop-first, keyboard-friendly forms.
- **Maintainability:** modular monolith (module = folder + DB schema), tests on risky logic, CI on every push.

## 9. Tech stack
| Layer | Choice |
|---|---|
| Frontend | Angular 21, TypeScript, Signals, RxJS, PrimeNG, ECharts |
| Backend | ASP.NET Core Web API, EF Core |
| Database | SQL Server 2022 |
| Auth | ASP.NET Core Identity + JWT (OIDC later) |
| Realtime | SignalR (stretch) |
| Infra | Docker (SQL Server container during development; full Compose for week 4 demo) |
| Testing | xUnit, Testcontainers (SQL Server), Playwright |

## 10. Milestones
| Week | Deliverable |
|---|---|
| 1 | Walking skeleton, auth + branches, Patients |
| 2 | OPD, Doctor portal, IPD |
| 3 | Billing, dashboard, audit |
| 4 | Pharmacy (stretch), E2E tests, CI/CD, deploy, docs |

## 11. Risks
| Risk | Mitigation |
|---|---|
| Scope creep | Hold the non-goals list; cut stretch items first |
| Schema churn | ER design done up front (see `db/schema.sql`) |
| Billing errors | Unit-test all money logic |
| Cross-branch data leaks | Global query filter + integration tests that assert isolation |
| Time overrun | One buffer day per week; cut scope instead of extending |

## 12. Open questions
- Should patients be able to be transferred between branches, or just visit any branch? (Assumed: visit any.)
- Branch-specific tariffs? (Assumed no: one hospital-wide price list.)
