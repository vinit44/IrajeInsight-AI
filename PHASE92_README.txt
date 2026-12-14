IRAJEINSIGHT AI — Phase 9.2 — Metadata-driven search discovery
Prerequisite: working Phase 9 and cumulative Phase 7 backend. This archive also includes Phase 9.1 UI and matching engine so it can be applied over Phase 9 directly. Back up manually edited source files before extracting. No database changes, new dependencies, or reindex required.

Changes:
- GET /api/discovery: loopback-only. Reads the approved semantic datasets and fields directly from QueryCompiler, including allowed enum values. Six fixed, bounded DISTINCT queries obtain non-personal demo categories (department names/locations, designation, device, resource type, security type). Results cached for five minutes. If unavailable, returns compiler catalog without DB categories. No arbitrary SQL, credentials, or employee row contents returned. Verifies synthetic metadata before reading values. Document vocabulary from indexed synthetic files is bounded (up to 200 docs, 48 tokens per doc, first 1500 chunks, 12 chunks/doc, 6000 characters/chunk). Vocabulary cache keyed by index revision. Only local demo: do not enable on a real data server without RBAC, access-filtered metadata, and privacy review.
- Frontend creates candidate index from catalog once per metadata change. Generates count/group/aggregation/time listing/category-filter suggestions from approved field types and values. Existing curated query templates remain for well-defined business metrics. Actual document inventory and vocabulary produce exact document selection. Prefix, edit-distance, glossary expansion, multi-token matching, deduplication, category diversity, recent successful session history tie-break. Eight suggestions max. No LLM or SQL call per keystroke. The full query still follows existing search pipeline; suggestions do not directly execute raw SQL.
- Refresh catalog when entering Unified Search or connection status changes; reload page after reindexing. If endpoint unavailable, retain Phase 9.1 behavior. No ongoing polling. Relative days are interpreted against snapshot as before.
- Scope: bounded lexical matching with curated glossary, not unrestricted semantic embeddings or multilingual autocomplete. New tables/fields require registration and validation in compiler before suggested; approved fields then discovered automatically. New DB value sources require explicit registration, no unrestricted schema mining. Full accuracy of dynamically generated natural-language suggestions is not guaranteed, and complex selections still use AI. No AI fallback on keystrokes. Unknown/unsupported requests go through ordinary submitted search. Production authorization not included. The package is based on Phase 7 compiler; if you independently changed it, merge the DiscoveryCatalog method and AllowedCategoricalValues extraction rather than overwriting your changes.

Install from project root: extract archive with -Force after stopping backend and frontend. Restart backend with dotnet build and dotnet run --no-launch-profile --urls http://localhost:5080. Start frontend with npm run build and npm run dev. Keep MySQL and Elasticsearch running.
Quick endpoint check:
  $catalog = Invoke-RestMethod http://localhost:5080/api/discovery
  $catalog.datasets | Select-Object id,hasPeriod
  $catalog.valueStatus
  $catalog.documentStatus
Expected six datasets and available category/document status if services are running. Type designation, device, duration, Manager, Mumbai, rotation, report, top 10, or today. The suggestions depend on actual data and metadata.

Optional tests from project root (Node):
  node tests/test_phase91.mjs   (16 checks)
  node tests/test_phase92.mjs   (25 checks)
Both passed against fixtures in packaging environment, along with JSX syntax check. C# build, API, Vite build, browser and real data relevance tests still need local verification. Comprehensive benchmark in Phase 10. Do not push to GitHub until final phase.
