IrajeInsight AI — Phase 5: secure structured Text-to-SQL

Extract into the existing IrajeInsight-AI root, not into a new subfolder.
Replaces complete backend/Program.cs and frontend/src/App.jsx.
Adds compiler, search controller, result component, result CSS, offline compiler test project and API test script.
Does NOT modify MySQL data, appsettings.Local.json, existing AI gateway, dependencies or Data Sources page.

Prerequisites: verified Phase 3/4 backend, MySqlConnector, React dependencies, .NET 10.
Backend: cd backend; dotnet build; dotnet run --no-launch-profile --urls http://localhost:5080
Frontend: cd frontend; npm run build; npm run dev
Compiler tests from root: dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj
Integration tests from root: powershell -NoProfile -ExecutionPolicy Bypass -File tests/test_phase5.ps1
The integration script sends 18 model requests and consumes provider quota; run manual checks first.

Boundaries: local synthetic prototype, no public deployment. No authentication/RBAC yet. All dates use snapshot time in IST. User questions go to external AI providers; do not enter confidential information. SQL is constructed from fixed source expressions, validated operators and parameters; the model cannot run raw SQL. No semantic correctness guarantee. No multi-fact joins, arbitrary calculations, report retrieval, conversations or independent verification yet. Master data is as of snapshot. Activity periods are based on event start timestamps. Percent matching is percent of base rows after other filters. A capped result is marked if more results exist. SQL evidence shows only generated query and parameters, not credentials. Source lists include all fixed joins. Real company onboarding requires a separate catalog and permission design.

No .NET SDK or live MySQL/AI accounts available in the preparation environment. Run tests on Windows; report actual results, not assumed accuracy.
