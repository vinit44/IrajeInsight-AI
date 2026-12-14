IRAJEINSIGHT AI - PHASE 7 / NATURAL LANGUAGE INTELLIGENCE

This update is cumulative with the supplied Phase 6 package: it includes the complete Phase 6 source files (including the 47-check compiler) plus Phase 7 replacements and additions. No credentials, database records, generated indexes or node_modules are included. Back up existing source files before extraction; replacement files overwrite local edits.

IMPLEMENTED
- Full-input, conservative shorthand rewrites: headcounts, selected login counts, calendar aliases, report retrieval and common policy questions. Unrecognized inputs go unchanged to the existing planner. No hardcoded numerical answers.
- Snapshot-aware relative dates and named month handling for supported login counts.
- Limited in-memory browser follow-up context for headcount status and login-count date/status. Clear context removes it. Server accepts only full-pattern follow-ups; not general chat memory.
- Display interpreted question, preserving the user's visible original question.
- Report family metadata constraint when one explicit report family is requested, combined with existing period/type filters, BM25 and local fallback.
- Verified mode: independently request Groq and Gemini plans, validate both using QueryCompiler, require actual provider identity and exact compiled-plan agreement before executing once against MySQL. Conservative comparison may reject equivalent plans; agreement is not proof of correct intent. No SQL executed on disagreement or provider failure. Deterministic rules bypass models and are identified as such. Verified mode does not verify documents. Existing gateway may attempt fallback, but fallback from another provider is not accepted as independent verification.
- The existing Phase 6 categorical validation and deterministic login-count rules are retained.

INSTALL (PowerShell from project root)
1. Stop backend and frontend. Keep MySQL and Elasticsearch running.
2. Expand-Archive -LiteralPath <downloaded ZIP> -DestinationPath . -Force
3. dotnet build backend/IrajeInsight.Api.csproj
4. cd frontend; npm run build; npm run dev
5. In another terminal, cd backend; dotnet run --no-launch-profile --urls http://localhost:5080
No database import or reindex needed if Phase 6 index is present. If absent, run the existing index_documents.py script.

OPTIONAL SMOKE CHECKS (full testing deliberately deferred)
- dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj (59 expected checks, not a measured pass count).
- Open Auto and ask 'total emp'; then 'active only'; then 'and inactive?'.
- Ask 'nov faild login cnt', followed by 'October'.
- Ask 'nov security report' and check the month/type of the download.
- In Verified mode ask a complex structured question; inspect either plan agreement or explicit disagreement/unavailability. Do not assume agreement.

LIMITATIONS / NEXT WORK
- This is not complete general-purpose spell correction, multilingual NLP, semantic vector retrieval or arbitrary multi-turn conversation. Full grammar handles a limited vocabulary; the existing model handles other wording and can make semantic mistakes.
- Hybrid document + database questions, semantic embeddings, general multi-turn memory, plan caching, report generation, production authorization and permission-aware scaling remain future work. No new dependency or Redis is required.
- Full accuracy/latency/cost/benchmark tests are not executed here. .NET SDK is unavailable in the packaging environment; build locally before continuing. No production use: synthetic localhost prototype only.
