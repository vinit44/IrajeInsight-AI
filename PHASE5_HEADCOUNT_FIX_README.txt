Phase 5 deterministic headcount fix (apply over Phase 5 + ConsistencyFix).
Stop backend, extract ZIP into project root, build, restart.
Complete replacement files: QueryCompiler.cs, SearchController.cs, SearchResults.jsx,
compiler tests Program.cs. New script tests/test_headcount_rules.ps1.
No settings, credentials, database, or packages are changed.
Simple full-string English headcount grammar produces a validated count plan before the LLM.
Explicit active/inactive filters use SQL parameters. Unknown/qualified questions continue to AI.
Result planningMethod=business_rule, ai=null for deterministic queries. No cached/hardcoded answers.
Run dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj
Run powershell -NoProfile -ExecutionPolicy Bypass -File tests/test_headcount_rules.ps1
Targets: 41 compiler checks, 10 API checks (original synthetic dataset).
Limitations: no .NET runtime or live MySQL/API in authoring environment; tests must run locally.
