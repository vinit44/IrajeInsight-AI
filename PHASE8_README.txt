IRAJEINSIGHT AI / PHASE 8 - PROFESSIONAL WORKSPACE
Prerequisite: install Phase 7 first. Phase 8 is an incremental replacement package. Stop frontend/backend and back up source files before extraction. No keys or datasets are included. No new npm, Python, NuGet or Docker dependency is required.

INSTALL
PowerShell at D:\IrajeInsight AI\IrajeInsight-AI:
  Expand-Archive -LiteralPath <downloaded ZIP> -DestinationPath . -Force
  dotnet build backend/IrajeInsight.Api.csproj
  cd frontend; npm run build; npm run dev
Separate terminal: cd backend (from root); dotnet run --no-launch-profile --urls http://localhost:5080
Keep existing MySQL and Elasticsearch running; no database import or reindex is needed.

FEATURES
- White, muted-blue, responsive enterprise navigation; one search bar and four modes; keyboard submit, cancel, explicit follow-up context.
- Overview requests /api/data-sources and /api/documents concurrently; shows actual metadata or unavailable, not hardcoded numbers. Inventory availability is not an Elasticsearch health probe.
- Session-only search history (max 100 entries); filter, clear, reuse question/mode, optional disable. Not saved to disk; reused follow-ups may need original context.
- Results preserve query evidence, coverage, source references and verification warnings. Chart only when returned rows contain a numeric metric; first 15 rows, magnitude bars with signed labels; no fabricated charts.
- Document library filters by type, title and period. Indexed text previews for all document formats, original download remains unchanged. New localhost-only GET /api/documents/{id}/preview reads existing trusted local index. Preview limited to 12 chunks and 6000 characters per chunk; may be stale until reindex, not an original visual rendering. Original download still checks file fingerprint.
- Settings: default mode, history toggle, API check. Session-only, no credential management or production authentication.
- Lazy-loaded Data Sources and Reports pages, no chart dependency. Existing data sources module retained.

MINIMAL SMOKE CHECKS (comprehensive testing deferred to Phase 10)
- dotnet build and npm run build must succeed.
- Visit Overview, Search, Reports, History, Settings. Check one real search and one indexed-text preview. Use a ranking question to see a chart if results contain numeric metrics.
- Reuse a history question, clear history, check original report download.
- Inspect /api/documents/1/preview if document id 1 exists.

LIMITATIONS
Source JSX was transpile-checked and CSS parsed in packaging environment; no full local Vite build, .NET compile, browser UI or live integrations tested here. Phase 6/7 integrated behavior remains to be verified. No PDF/Excel/CSV report generation until Phase 9; preview is indexed text not native Office/PDF rendering. No production deployment; local synthetic data only. No real company data to external AI services. Reuse history does not replay previous conversational context. Cancel stops browser request; upstream cancellation depends on server/provider.
