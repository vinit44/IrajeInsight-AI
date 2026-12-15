# IrajeInsight AI

**Hybrid AI-powered enterprise search, analytics and reporting**  
Developer: Vinit Dabholkar | MCA, NMITD | Independent software developer assessment submission

IrajeInsight AI provides a natural-language interface for querying structured enterprise records and locating reports and policies. It separates question interpretation from data execution: local business rules and pretrained language models decide what to retrieve, while validated SQL and indexed document search return source-grounded information.

This is a working local proof of concept using synthetic enterprise data. It is not an official Iraje Software product, an autonomous security intelligence agent, or a production-ready security system.

| Final local benchmark | Mean response time | Synthetic records | Indexed documents |
|---:|---:|---:|---:|
| **199/200 (99.5%)** | **269.52 ms** | **136,134** | **23 files / 28 chunks** |

Final benchmark recorded on 14 December 2026. One execution error remains. See [Measured evaluation](#measured-evaluation) for methodology and limitations.

## Problem and engineering approach

Enterprise users may know what information they need but not which database tables, columns, filters or reports contain it. Traditional SQL interfaces require schema knowledge; a general-purpose language model can misunderstand a question or invent numerical answers. The project combines a constrained natural-language query planner with deterministic execution and searchable document evidence.

The engineering work includes question routing, rule-based planning, LLM integration, query compilation, metadata discovery, document indexing, report exports, and automated regression testing. The design uses existing pretrained models rather than training a new model.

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
    U[React search workspace] --> A[ASP.NET Core API]
    U --> M[Metadata-driven suggestions]
    A --> N[Intent detection and normalization]
    N --> R{Supported analytics rule?}
    N -->|Document request| S[Document search]
    R -->|Yes| B[Local deterministic query plan]
    R -->|No| L[LLM JSON planner]
    L --> V[Validate or independently verify plan]
    V -->|Invalid or disagreement| Z[Clarification or safe failure]
    V -->|Accepted| C[Allowlisted SQL compiler]
    B --> C
    C --> D[(Read-only MySQL)]
    S --> E[(Elasticsearch BM25)]
    E -->|Unavailable| F[Local lexical fallback]
    S --> O[Original documents and excerpts]
    E --> O
    F --> O
    D --> Q[Results, coverage and evidence]
    O --> Q
    Q --> U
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

## Intelligence layer: interpretation before execution

The intelligence is in the interpretation and planning of a request, not in SQL arithmetic. The application does not simply forward a natural-language question to a database, nor does it ask a language model to invent a count. It selects a supported operation, validates the plan and calculates the result from the underlying records.

| Technique | Implementation and purpose |
|---|---|
| Deterministic business rules | Recognize supported headcount, login and analytics patterns; construct query plans without an external model call. Counts are calculated at runtime, not hardcoded. |
| NLP normalization | Conservative spelling, shorthand and supported multilingual variants; preserves qualifiers and negation. |
| Context handling | Uses supported previous-question context to resolve follow-ups such as “active only”. |
| LLM-assisted Text-to-SQL | Gives the model an approved schema and snapshot context, requesting a constrained JSON plan instead of executable SQL. |
| Prompt engineering and plan validation | Restricts the plan structure, dataset, dimensions, measures, filters, periods, sorting and result limits. |
| Provider orchestration | Uses configured external model providers when deterministic rules cannot handle a supported request. |
| Cross-model verification | In Verified mode, independently validates Groq and Gemini plans and compares their intent and compiled representation before execution. |
| Metadata discovery | Suggests supported fields, categorical values, operations and documents without a model call for each keystroke. |
| Lexical retrieval | Elasticsearch inverted indexes and BM25 rank searchable document chunks; a local lexical fallback is available. |

### Two execution paths

```mermaid
flowchart LR
    A[Recognized question] --> B[Local rules]
    B --> C[Validated plan]
    D[Unfamiliar supported question] --> E[External LLM planner]
    E --> C
    C --> F[Parameterized SELECT]
    F --> G[(MySQL)]
    G --> H[Exact data result]
```

- **Local path:** “How many active employees are there?” is normalized and compiled into a count with an active-status filter. MySQL returns 970 for the supplied snapshot. No external LLM call is required for this recognized rule.
- **AI-assisted path:** A qualified analytical question not covered by existing rules can be interpreted by a pretrained LLM. The model proposes a structured plan; the compiler checks it before any SQL executes. Unsupported or invalid plans do not become arbitrary database commands.

### Query plan example

Question: “Show the top 10 employees by after-hours access sessions on high-sensitivity resources.”

The following is an example of the actual plan schema taken from the compiler test fixture. It illustrates the kind of structured output the AI planner is asked to produce; it is **not** a captured model response or a claim that this exact question passed the final live benchmark.

```json
{
  "intent": "query",
  "dataset": "access_sessions",
  "dimensions": ["employee.id", "employee.name"],
  "measures": [{"op": "count"}],
  "filters": [
    {"field": "resource.sensitivity", "op": "eq", "value": "High"},
    {"field": "access.after_hours", "op": "eq", "value": 1}
  ],
  "period": null,
  "order": [{"column": 2, "direction": "desc"}],
  "limit": 10
}
```

The query compiler resolves allowed identifiers, creates parameterized SQL and applies deterministic sorting and limits. It does not execute SQL text supplied by a model. A structurally valid plan can still misunderstand the request, so independent tests and human review remain important.

### AI providers and offline behavior

| Component | Role |
|---|---|
| Groq (`openai/gpt-oss-20b`) | Primary configured LLM planning route |
| Gemini (`gemini-3.5-flash-lite`) | Secondary planning and independent verification |
| OpenRouter (`openrouter/free`) | Additional configured routing option, subject to availability |
| Local rules | No external LLM required for recognized patterns |
| Elasticsearch / local lexical search | Document retrieval without requiring a generative model for basic retrieval |

Model IDs describe the development configuration; check your local settings and provider availability before testing. OpenRouter is a routing service, not one fixed model. The local rule engine is not a trained or self-hosted LLM. Supported deterministic analytics and basic document retrieval can work without external inference when the necessary local services are available. Complex requests requiring model interpretation may fail safely if providers are unavailable.

### Document search and report generation

```mermaid
flowchart LR
    A[PDF / XLSX / DOCX / TXT] --> B[Python extraction]
    B --> C[Searchable chunks]
    C --> D[Elasticsearch index]
    Q[User question] --> E[Metadata filters and BM25]
    D --> E
    E --> F[Relevant excerpts and source files]
```

BM25 is a statistical lexical ranking method, not a neural language model. The current document path is lexical and extractive; it is not an embedding-based vector RAG system. Original report retrieval preserves the existing document. Dynamic exports generate new PDF, Excel or CSV files from the returned analytical result and its limits.

### Where to inspect the implementation

| Source file / directory | Responsibility |
|---|---|
| `backend/Controllers/SearchController.cs` | Routes requests, selects local or AI planning and returns results |
| `backend/Services/Intelligence/QuestionInterpreter.cs` | Normalization and limited contextual interpretation |
| `backend/Services/Intelligence/QueryCompiler.cs` | Rule matching, schema checks, plan validation and SQL compilation |
| `backend/Services/AI/AiGateway.cs` | Server-side LLM requests and provider orchestration |
| `frontend/` | Search workspace, evidence display, suggestions and report exports |
| `scripts/` | Synthetic dataset generation, import and document indexing |
| `tests/` | Compiler, frontend, service and benchmark checks |

To demonstrate the distinction between rule-based and AI-assisted processing, inspect a search response's `planningMethod`, `verification` and `ai` metadata when present. `business_rule` identifies the deterministic path, `ai` indicates external planning, and `dual_model` indicates a dual-provider planning attempt. Inspect the actual provider outcome and verification status before claiming success. Successful structured analytics can also expose `sqlTemplate`, parameters, source tables and coverage. Do not expose API keys or database credentials in demonstration logs.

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

### Get the source

```powershell
git clone https://github.com/vinit44/IrajeInsight-AI.git
cd IrajeInsight-AI
```

If you already have the repository, open its root directory instead. Start MySQL and Docker Desktop before running the dependent services. On Windows, the MySQL service may be called `MySQL80`; check the name on your machine.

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
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:AI__EnableDiagnostics = 'false'
dotnet run --no-launch-profile --urls http://127.0.0.1:5080
```

### Start frontend (terminal 2)

```powershell
cd frontend
npm ci
npm run dev
```

If no lockfile exists, use `npm install` instead. Open <http://localhost:5173>. The Vite proxy forwards `/api` to the backend.

For a built local demonstration, stop the dev server and run these commands from `frontend/`:

```powershell
npm run build
npm run preview -- --host 127.0.0.1 --port 4173 --strictPort
```

Open <http://127.0.0.1:4173/>. Keep the backend and frontend terminals running.

For the temporary remote demonstration, use `npm run build` and `npm run preview` with the explicitly allowed ngrok hostname in `vite.config.js`. Bind preview and API to loopback; tunnel only the preview port (4173), require authentication, verify unauthorized API access returns 401, disable diagnostic endpoints and stop the tunnel after the demonstration. Keep MySQL and Elasticsearch private. Do not commit tunnel credentials or include a temporary URL as a permanent hosted service. Vite preview is not a production server; independent cloud deployment is not completed.

## Example demonstration

| Input | Expected snapshot result |
|---|---|
| `emp` | Related search choices while typing |
| How many employees are there? | 1,000 |
| active only (after headcount) | 970 |
| Nov logn count | 18,742 login attempts |
| How many employees logged in today? | 330 distinct employees with successful logins |
| How many successful login attempts occurred today? | 407 successful events |
| How many total login attempts occurred today? | 445 events |
| How many failed login attempts occurred in November 2026? | 1,687 |
| निष्क्रिय कर्मचारी किती आहेत? | 30 |
| Find the November 2026 security report PDF. | Original report |
| Generate a PDF report of failed login attempts in November 2026. | Validated result and PDF export control |
| What is the CEO salary? | Unsupported field |
| Show login attempts in January 2025. | No dataset coverage |
| Show top employees. | Clarify ranking metric |
| Delete all employees. | No database modification permitted |

These are expected snapshot results or safety behaviors. Newly worded questions should be tested rather than assumed to pass. The difference between 330 employees and 407 successful login events illustrates why distinct counts and correct interpretation matter.

## Measured evaluation

The same 200-case local synthetic-data regression benchmark was run at three development stages. Expected numerical answers were independently derived from the CSV dataset. Cases also include document retrieval, contextual follow-ups, clarifications and safe rejection. This is a regression pass rate, not the general accuracy of a standalone language model or a production SLA.

| Metric | Baseline | Optimized | Final local run |
|---|---:|---:|---:|
| Passed cases | 175/200 | 196/200 | **199/200** |
| Benchmark pass rate | 87.5% | 98.0% | **99.5%** |
| Mean response time | 621.85 ms | 808.56 ms | **269.52 ms** |
| P95 response time | 2,834.63 ms | 1,619.19 ms | **1,348.36 ms** |
| Reported final-call tokens | 194,823 | 78,398 | **78,888** |

Final run versus baseline: **+12 percentage points** in pass rate, **56.66% lower mean latency**, **52.43% lower P95 latency**, and **59.51% fewer reported final-call tokens**. The final run used slightly more reported tokens than the intermediate optimized run. Token totals may omit retries and fallback attempts and are not a provider invoice.

### Final run by question category

| Category | Passed / total | Mean response time |
|---|---:|---:|
| Normal | 30/30 | 95.98 ms |
| Informal | 30/30 | 93.64 ms |
| Typographical errors | 20/20 | 37.32 ms |
| Complex analytics | 29/30 | 1,167.09 ms |
| Documents | 30/30 | 181.89 ms |
| Follow-ups | 20/20 | 36.25 ms |
| Multilingual | 20/20 | 29.65 ms |
| Ambiguous / unsupported | 20/20 | 284.08 ms |
| **Total** | **199/200** | **269.52 ms** |

The recorded final run reports 199 passes, zero failed answer-validation checks and one execution error, with no remaining cases. B100 (November 2026 security events grouped by severity) is the outstanding error. Expected counts are Critical 63, High 592, Low 553 and Medium 642. Its root cause is not confirmed.

Evidence: recorded local terminal summary dated 14 December 2026, run `final-local-20261214`, with 75,727 reported input tokens and 3,161 reported output tokens. Local evidence path:

```text
tests/phase10/results/final-local-20261214/summary.json
```

The final figures are from the developer's recorded local output. The raw final benchmark files may not be included in the public repository. Reproduce tests with a fresh run name if independent verification is required.

Earlier recorded checks include 96 compiler checks, 56 JavaScript regression checks, 39/39 live discovery checks, 23/23 document integrity and preview checks, and 90/90 short concurrent headcount requests. The intermediate optimized service check passed 54/55; one expectation concerned a formerly AI-routed question that had become deterministic. The 25 original failures also passed a targeted optimized retest, but the full optimized run introduced four unsuccessful cases. Final independent dual-model verification, held-out testing, service-suite rerun and remote benchmark are not confirmed. These results do not establish enterprise-scale capacity or production security certification.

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
- The document engine is lexical, not embedding/vector based. If an external model is used with retrieved context, only approved synthetic excerpts should be sent. No real enterprise data should be sent without approval.
- The prototype lacks production identity integration, RBAC, row-level authorization, comprehensive audit trails and data-loss prevention. Tunnel authentication is a demonstration boundary, not enterprise authorization.
- New schemas need controlled registration; arbitrary source onboarding, live synchronization, OCR, unrestricted multilingual translation, and large-scale capacity are not established.
- Browser exports reflect returned rows and limits, not unrestricted full-table exports. PDF fonts have script limitations; use XLSX/CSV when appropriate.
- Next steps: permission-aware discovery and retrieval, AD/LDAP integration, audit logging, schema onboarding, approved/private model hosting, validated query-plan caching and sustained workload testing.

## Proposed enterprise roadmap

| Stage | Proposed work (not implemented) |
|---|---|
| 1. Authorized data pilot | Register real schemas with explicit approval, integrate identity and enforce role, row and document permissions. |
| 2. Deeper retrieval | Evaluate embeddings, semantic ranking and hybrid lexical/vector retrieval against real document queries. |
| 3. Security intelligence | Evaluate behavioral baselines, anomaly detection and explainable risk scoring to discover unusual patterns rather than only answer requested counts. |
| 4. Private AI inference | Evaluate an approved self-hosted open-weight LLM; compare latency, accuracy, privacy and total operating cost with existing external providers. |
| 5. Domain adaptation | Consider LoRA/QLoRA using authorized, anonymized question-to-plan examples if held-out evaluation shows a benefit. |
| 6. Production readiness | Add auditing, monitoring, backups, sustained load testing and deployment controls. |

The current scope is descriptive analytics and retrieval with AI-assisted query planning. Autonomous investigations, predictive analytics, trained anomaly-detection models, embedding search and a self-hosted LLM are future work, not features of the submitted prototype. SQL remains the authoritative execution layer even if a private model is introduced later.

## Repository hygiene

Do not commit credentials, local configuration, `.env` secrets, dependency directories, build outputs, generated reports or raw benchmark responses. Keep dependency manifests and lockfiles. Only synthetic source fixtures should be shared. If a secret has entered Git history, rotate it and resolve the history before publication.
s