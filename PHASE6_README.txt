IrajeInsight AI — Phase 6: optimized document intelligence (local synthetic prototype)

Prerequisite: working Phase 5 Headcount Fix, existing data generated in datasets/demo_enterprise, and backend/appsettings.Local.json. This package contains full replacement source files, not secrets or datasets. Stop both applications and back up changed files before extracting. Extract into the existing project root (not a nested folder).

1. Start Docker Desktop; docker info must show Server.
2. docker compose -f infrastructure/compose.documents.yml up -d
3. curl.exe -s http://127.0.0.1:9200
4. .\.venv\Scripts\python.exe -m pip install pypdf python-docx openpyxl
5. .\.venv\Scripts\python.exe scripts\index_documents.py
   Expect LOCAL INDEX READY: 23 documents, 28 chunks for the original generated data, followed by ELASTICSEARCH READY.
   If Docker is unavailable: add --local-only. The fallback works without Docker. Rerun normal indexing later.
6. dotnet run --project tests/Phase5.CompilerTests/Phase5.CompilerTests.csproj
   Target: 47 checks. The injection test now uses employee.name, since invalid status values are rejected.
7. In backend: dotnet build; dotnet run --no-launch-profile --urls http://localhost:5080
8. In frontend: npm run build; npm run dev
9. From root, with both running:
   powershell -NoProfile -ExecutionPolicy Bypass -File tests/test_phase6.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File tests/test_phase5.ps1
10. Use Auto / Documents: Find the November access report PDF; What is the password and MFA policy?
    Reports page shows stored file inventory. Download returns exact indexed original bytes (hash checked).
11. Stop ES with docker compose -f infrastructure/compose.documents.yml stop and repeat tests/test_phase6.ps1 to verify local fallback. Start again with up -d. Failed ES calls have a 15-second cooldown.

Index is versioned by source content. After any catalog or source update, rerun indexing; older version indices are retained (remove them manually only when safe). The local catalog is cached until its file timestamp changes. For direct lookup no LLM is needed; policy questions use extractive RAG (LLM chooses bounded evidence IDs; displayed text is from source, not generated). No synthesized cross-document comparisons yet. Precision stays on SQL; Verified remains unavailable until Phase 7. Date/status grammar intentionally limited to supported full-string count requests. No guarantee of semantic accuracy for complex questions. The local index fallback is lexical, not BM25. Docker settings are for development only; ES security disabled and port bound to IPv4 localhost, no public deployment. Only index fictional data; external API receives selected synthetic excerpts for RAG. Do not send real company data to unapproved providers. Application has no production authentication/RBAC. No OCR, vector embedding, live synchronization, or arbitrary schema ingestion. 

Validation here: original generator executed, extraction produced 23 documents / 28 chunks, Python syntax checked. JS syntax checked separately. No .NET SDK / Docker daemon / live AI keys in authoring environment; run all local builds and tests before calling this complete.
