IrajeInsight AI - Phase 10.9 accuracy optimization
Prerequisite: installed Phase 9.2 and Phase 10 test suite. Stop backend/frontend, back up modified source files, extract into project root. No secrets, dataset, index or previous results included. No new dependencies.

Changes:
- Conservative token correction and bounded Hindi/Marathi/Hinglish count grammar; full-input matching only. Not a general translator or arbitrary fuzzy correction. Unknown/qualified input still goes to the existing planner.
- Explicit calendar periods for security-event and access-session counts; month inference limited to one-year snapshots. Outside coverage stays no_coverage.
- Explicit employee login rankings with 1-100 requested rows, optional status/time, stable count-desc/ID-asc order. Query compiler remains authoritative. IntentionalLimit applies only to recognized deterministic ranking grammar. The extra SQL row is still retrieved to detect more matching groups; ordinary caps remain truncation. UI and PDF/Excel metadata distinguish these.
- Narrow out-of-domain rules for weather and salary questions. No database changes or weakening of allowlists.
- Benchmark expected answers and case manifest unchanged. New diagnostic fields record result limit, source, truncation, intentional limit and hasMore. Selective retest reads old results, does not change them. Full ranking grader still requires exact rows in correct order and correct source/status. Old ranking failures cannot be conclusively classified without original result evidence.

From root:
  dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj
  node tests/test_phase9.mjs
  node tests/test_phase91.mjs
  node tests/test_phase92.mjs
Start backend (dotnet build; dotnet run --no-launch-profile --urls http://localhost:5080) and frontend (npm run build; npm run dev).
  .\.venv\Scripts\python.exe tests/phase10/benchmark.py --run repaired-cases --failed-from baseline --delay 2
  .\.venv\Scripts\python.exe tests/phase10/check_holdout.py
  .\.venv\Scripts\python.exe tests/phase10/benchmark.py --run optimized --delay 3
  .\.venv\Scripts\python.exe tests/phase10/compare_runs.py
Use a new --run name after any code changes to avoid mixing revisions. Repaired-cases is only a subset, not overall accuracy. Keep baseline intact. Comparison requires full manifests to match. If the baseline JSONL is unavailable, skip selective rerun and use a full new run.

Validation in packaging environment: 56 existing JS checks passed; JSX transpile check; Python syntax; 6 strict ranking grader checks; 200-case manifest regeneration; selective rerun test with mock responses. No .NET SDK, MySQL or live provider execution in packaging environment. Local compilation and integration required. 15 holdout cases are additional and not counted toward original 200. No measured accuracy improvements claimed yet.
