# IrajeInsight AI

**Unified Enterprise Search, Analytics & Reporting**  
Developer: Vinit Dabholkar | Independent software developer interview assignment

IrajeInsight AI enables natural-language exploration of structured enterprise data and retrieval of existing reports and policies from one interface. It combines deterministic analytics, validated LLM query plans and lexical document retrieval. This is an independent prototype using fictional data, not an official Iraje Software product or a production security system.

## Features

- Natural-language analytics, conservative spelling and multilingual normalization, and limited contextual follow-ups.
- Metadata-driven suggestions from approved query capabilities, categorical database values and indexed documents.
- Exact counts, grouped analytics and supported Top-N rankings through parameterized SQL.
- Four modes: Auto, Precision, Documents and Verified.
- Groq, Gemini and OpenRouter gateway; independent Groq/Gemini planning in Verified mode when needed.
- Elasticsearch BM25 retrieval with local lexical fallback; source-backed policy excerpts and original document downloads.
- Browser-generated PDF, XLSX and CSV exports; in-session search and generated-report history.

## Architecture

```mermaid
flowchart TD
    U[React workspace] --> A[ASP.NET Core API]
    U --> M[Approved metadata discovery]
    A --> N[Question interpreter and routing]
    N --> R[Deterministic planner]
    N --> L[LLM JSON query planner]
    R --> C[Allowlisted query compiler]
    L --> C
    C --> D[(MySQL read-only account)]
    N --> S[Document retrieval]
    S --> E[(Elasticsearch BM25)]
    S --> F[Local lexical fallback]
    S --> O[Original synthetic documents]
    D --> V[Results and evidence]
    O --> V
    V --> U
    U --> X[PDF / Excel / CSV exports]
```

| Layer | Technologies |
|---|---|
| Frontend | React, JavaScript, Vite |
| Backend | C#, ASP.NET Core 10, MySqlConnector |
| Database | MySQL 8 |
| Retrieval | Elasticsearch 8.19.26, Python indexing scripts |
| AI | Groq, Gemini, OpenRouter via server-side HTTP gateway |
| Export | jsPDF, jsPDF-AutoTable, ExcelJS, CSV |
| Testing | C# compiler tests, JavaScript regression tests, Python API benchmark |
| Demo hosting | Local services with an access-protected ngrok HTTPS tunnel |

### Search modes

| Mode | Behavior |
|---|---|
| Auto | Routes supported analytics or document requests |
| Precision | Structured analytics using validated SQL |
| Documents | Report and policy retrieval with document evidence |
| Verified | Deterministic rules when applicable; otherwise independently validated Groq and Gemini plans must agree before execution. Agreement is not proof of semantic correctness. |

## Synthetic data

Snapshot: July 1, 2026 through December 3, 2026 at 13:00 IST (exclusive). Relative dates in supported queries are snapshot-relative, not live company activity.

| Table | Rows |
|---|---:|
| departments | 10 |
| employees | 1,000 |
| resources | 100 |
| login_logs | 100,000 |
| access_sessions | 25,000 |
| security_events | 10,000 |
| document_catalog | 23 |
| dataset_metadata | 1 |
| **Total** | **136,134** |

Document inventory: 10 PDF reports, 5 XLSX reports, 5 DOCX policies and 3 TXT references; 28 indexed chunks in the measured snapshot. Security events are observations, not necessarily confirmed attacks.

## Run locally (Windows PowerShell)

Prerequisites: .NET 10 SDK, compatible Node.js/npm (see frontend package requirements), Python 3, MySQL 8, Docker Desktop with Linux containers, and optional AI provider keys. Run commands from the repository root unless indicated.

### First-time setup only

Do not regenerate or reimport an existing working database just to start the application. Use a dedicated empty demo database for first-time setup.

```powershell
py -m venv .venv
.\.venv\Scripts\python.exe -m pip install reportlab python-docx openpyxl pypdf mysql-connector-python
.\.venv\Scripts\python.exe scripts\generate_enterprise_data.py
.\.venv\Scripts\python.exe scripts\import_enterprise_mysql.py --check-files
.\.venv\Scripts\python.exe scripts\import_enterprise_mysql.py
.\.venv\Scripts\python.exe scripts\import_enterprise_mysql.py --reader
```

The importer prompts for credentials and refuses to overwrite populated tables. Keep the dedicated reader password private. In `backend/appsettings.Local.json` configure the following using your own credentials and supported model IDs. This file must never be committed.

```json
{
  "Database": { "Password": "YOUR_LOCAL_READER_PASSWORD" },
  "GROQ_API_KEY": "YOUR_KEY",
  "GEMINI_API_KEY": "YOUR_KEY",
  "OPENROUTER_API_KEY": "YOUR_KEY",
  "AI": { "EnableDiagnostics": false }
}
```

Use existing model settings or the checked-in example configuration if needed; verify provider availability. Never put secrets in frontend environment variables. Keep real company data out of this prototype.

### Start document search

```powershell
docker compose -f infrastructure/compose.documents.yml up -d
curl.exe http://127.0.0.1:9200/_cluster/health?pretty
```

First setup or after changing source documents:

```powershell
.\.venv\Scripts\python.exe scripts\index_documents.py
```

For local lexical indexing without Elasticsearch, the indexing script supports `--local-only`.

### Start API (terminal 1)

```powershell
cd backend
dotnet build
$env:AI__EnableDiagnostics = 'false'
dotnet run --no-launch-profile --urls http://127.0.0.1:5080
```

### Start frontend (terminal 2)

```powershell
cd frontend
npm ci
npm run dev
```

If no lockfile exists, use `npm install` instead. Open `http://localhost:5173`. The Vite proxy forwards `/api` to the backend.

For the temporary remote demonstration, use `npm run build` and `npm run preview` with the explicitly allowed ngrok hostname in `vite.config.js`. Bind preview and API to loopback; tunnel only the preview port (4173), require authentication, verify unauthorized API access returns 401, disable diagnostic endpoints and stop the tunnel after the demonstration. Keep MySQL and Elasticsearch private. Do not commit tunnel credentials or include a temporary URL as a permanent hosted service. Vite preview is not a production server; independent cloud deployment is not completed.

## Example demonstration

| Input | Expected snapshot result |
|---|---|
| `emp` | Related search choices while typing |
| How many employees are there? | 1,000 |
| active only (after headcount) | 970 |
| Nov logn count | 18,742 |
| How many failed login attempts occurred in November 2026? | 1,687 |
| निष्क्रिय कर्मचारी किती आहेत? | 30 |
| Find the November 2026 security report PDF. | Original report |
| Generate a PDF report of failed login attempts in November 2026. | Validated result and PDF export control |
| What is the CEO salary? | Unsupported |

## Measured evaluation

The following results are from the local 200-case synthetic-data benchmark, not cloud results or a guarantee of general accuracy. Expected numeric answers were independently derived from CSV data. The pass rate includes document, clarification and safe-rejection cases.

| Metric | Baseline | Optimized |
|---|---:|---:|
| Passed cases | 175/200 | 196/200 |
| Benchmark pass rate | 87.5% | 98.0% |
| Mean response time | 621.85 ms | 808.56 ms |
| P95 response time | 2,834.63 ms | 1,619.19 ms |
| Reported final-call tokens | 194,823 | 78,398 |

Accuracy improved by 10.5 percentage points, P95 decreased by about 42.88%, and reported final-call tokens decreased by about 59.76%. Mean latency increased due to slow AI-dependent requests. Token totals may omit retries or other provider attempts. All 25 original failures passed the targeted optimized retest; four regressions appeared in the full rerun (three failures and one provider error). The final reliability patch's complete benchmark has not been confirmed.

Other observed checks: 96 compiler checks passed; 56 JavaScript regression checks passed; 39/39 live metadata discovery checks passed; all 23 original document hashes and 23 previews verified; 90/90 deterministic headcount requests correct across short 1/3/5-worker tests. The optimized service test passed 54/55; the remaining check expected dual-model verification for a query that had become deterministic. Genuine dual-model verification must be tested separately. Elasticsearch measured 1,013 MiB of memory in a single snapshot. These are local prototype results, not production load certification. Online automated benchmark is deferred.

### Reproduce local tests

```powershell
dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj
node tests/test_phase9.mjs
node tests/test_phase91.mjs
node tests/test_phase92.mjs
node tests/phase10/check_discovery.mjs
.\.venv\Scripts\python.exe tests/phase10/check_services.py
.\.venv\Scripts\python.exe tests/phase10/benchmark.py --dry-run
.\.venv\Scripts\python.exe tests/phase10/benchmark.py --run fresh-local --delay 3
```

Choose a new run name for each fresh benchmark; existing runs resume instead of repeating completed cases. Preserve baseline and optimized evidence locally. The current benchmark targets localhost; protected remote testing requires separate URL and authentication support.

## Security, limitations and production roadmap

- SQL plans are restricted to approved datasets, columns and operations. The compiler parameterizes values and applies row/time limits. The application uses a separate SELECT-only database account.
- Deterministic queries bypass external AI where supported. LLMs produce plans, not unrestricted SQL. Valid plans may still represent the wrong intent; agreement between models does not guarantee correctness.
- The document engine is lexical, not embedding/vector based. Extractive RAG may send selected synthetic excerpts to configured external providers. No real enterprise data should be sent without approval.
- The prototype lacks production identity integration, RBAC, row-level authorization, comprehensive audit trails and data-loss prevention. Tunnel authentication is a demonstration boundary, not enterprise authorization.
- New schemas need controlled registration; arbitrary source onboarding, live synchronization, OCR, unrestricted multilingual translation, and large-scale capacity are not established.
- Browser exports reflect returned rows and limits, not unrestricted full-table exports. PDF fonts have script limitations; use XLSX/CSV when appropriate.
- Next steps: permission-aware discovery and retrieval, AD/LDAP integration, audit logging, schema onboarding, approved/private model hosting, validated query-plan caching and sustained workload testing.

## Repository hygiene

Do not commit credentials, local configuration, `.env` secrets, dependency directories, build outputs, generated reports or raw benchmark responses. Keep dependency manifests and lockfiles. Only synthetic source fixtures should be shared. If a secret has entered Git history, rotate it and resolve the history before publication.
