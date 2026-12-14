# Phase 10 — verification on original synthetic data
Run commands from the repository root with MySQL, Elasticsearch, backend and frontend already running. Do not push to GitHub yet. This package adds tests only; no application file is replaced. Do not run against real employee data. Keep result logs local; they include synthetic query parameters and row values.

## A. Build and isolated tests
```
dotnet build backend/IrajeInsight.Api.csproj
dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj
node tests/test_phase9.mjs
node tests/test_phase91.mjs
node tests/test_phase92.mjs
```
Expected existing package counts: 47 compiler, 15 export, 16 autocomplete, 25 metadata. If a test file is missing or count differs, record it; do not mark as passed. In frontend run `npm run build`.

## B. Live service, integrity and discovery checks
```
.\.venv\Scripts\python.exe tests/phase10/check_services.py
node tests/phase10/check_discovery.mjs
```
Checks all original file SHA-256 hashes and indexed previews, validation, deterministic login rule, verification safety and metadata. Live suggestion assertions are selected relevance checks, not an exhaustive evaluation. No LLM calls for autocomplete. The Verified test may call both providers; a safe refusal passes safety only.

## C. Benchmark
```
.\.venv\Scripts\python.exe tests/phase10/benchmark.py --dry-run
.\.venv\Scripts\python.exe tests/phase10/benchmark.py --limit 10 --delay 2
.\.venv\Scripts\python.exe tests/phase10/benchmark.py --category normal --delay 2
.\.venv\Scripts\python.exe tests/phase10/benchmark.py --delay 3
```
The same run name resumes remaining cases; stop with Ctrl+C between calls if quotas are low. Use `--category informal` (or typo, complex, document, followup, multilingual, ambiguous_unsupported) to run a batch. `--retry-errors` retries only infrastructure failures; JSONL preserves earlier attempts. For a clean after-fix run use `--run after-fix` and the same cases. Never regenerate the dataset or alter expectations to improve the score. The oracle reads original CSVs, catalog and fixed snapshot cutoff. Cases include 30 normal, 30 informal, 20 typo, 30 complex, 30 document, 20 follow-up, 20 multilingual, 20 ambiguous/unsupported. These include intentionally difficult/unimplemented cases. Exact grouped results compare unordered rows except rankings, which require ordering. Evidence checks require a source ID, locator and expected phrase; a human must judge context and other irrelevant evidence. Document policy retrieval requires relevant ID but permits extra results; report month/type tests require exact ID set. Follow-ups test the API previousQuestion field, not browser memory. Multilingual support is an evaluation target, not assumed implemented. Error responses count against overall pass rate and are separately reported. This measures benchmark task success, not universal model accuracy. Final successful-call token counts exclude failed attempts and nested dual-model token totals; use provider billing/usage records for actual cost.

## D. Load and failure recovery (after benchmark)
```
.\.venv\Scripts\python.exe tests/phase10/check_services.py --load
docker stats --no-stream infrastructure-elasticsearch-1
```
30 deterministic headcount requests at each of 1/3/5 concurrent workers, no LLM load. Report p95, throughput and correctness; not a production capacity claim. Separate manual step: stop Elasticsearch only, run fallback check, then restore it even if test fails:
```
docker compose -f infrastructure/compose.documents.yml stop elasticsearch
.\.venv\Scripts\python.exe tests/phase10/check_services.py --fallback
docker compose -f infrastructure/compose.documents.yml up -d
```
Wait for service to respond; document search cooldown may take 15 seconds. Do not stop MySQL for this test. Provider fallback and rate-limit recovery require controlled mock responses or observed real failures; do not remove or disclose API keys. Avoid paid API requests unless approved.

## E. Manual browser checks (record PASS/FAIL and screenshot/evidence)
- Type emp, report, login, logout, designation, rotation, and unseen valid values from discovery: relevant suggestions, no query submitted while typing. Unknown weather should not invent data.
- Arrow keys, Enter, Escape, mouse selection; verify selected suggestion executes the right query, exact document opens, focus works. Test mobile and keyboard navigation.
- Auto/Precision/Verified/Documents mode switching; inspect query interpretation and evidence. Check verified disagreement/unavailable shows no data rows.
- Headcount then active only; login count then November; new search resets context; check stale responses after cancellation.
- Retrieve November access PDF and security PDF; open and verify original downloads; compare indexed excerpt to original.
- Generate PDF, Excel, CSV from the same successful result (failed logins in November = 1687). Open each file; verify counts, columns, metadata in PDF/XLSX, page layout, CSV formula protection, no extra SQL or AI call on export. Test multi-row group and capped results; PDF/XLSX should flag truncation. CSV contains table only; UI must communicate cap. Check Generated Reports history and disabled search-history setting.
- Test a disallowed request (salary/password/write), no credentials or write action. Confirm read-only grants using `SHOW GRANTS FOR CURRENT_USER;` from reader MySQL connection, without sharing passwords. Compiler tests and refusals do not prove production security. Production auth/RBAC, audit and real-data governance remain requirements.
- Record Windows Task Manager peak RAM/CPU during normal workload, and Docker stats. Do not overload 8 GB machine.

## Results to send
`tests/phase10/results/baseline/summary.json`, `results.csv`, selected failed records from `results.jsonl` (synthetic only), plus `services.json`, `discovery-live.json`, `load.json`, `fallback.json` as available. Keep runs separate for before/after. No API keys, appsettings.Local.json or database passwords. Add `tests/phase10/results/` to existing .gitignore if you want to keep raw test logs local. Publish only sanitized benchmark summary in final documentation.
