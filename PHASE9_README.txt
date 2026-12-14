IRAJEINSIGHT AI — PHASE 9: ON-DEMAND ANALYTICS EXPORTS
Requires the working Phase 8 installation. Incremental update; backend and source data unchanged.

INSTALL (Windows PowerShell)
1. Stop Vite. Back up any manually modified frontend files.
2. Extract ZIP to project root (not frontend/).
3. cd frontend
4. npm install jspdf jspdf-autotable exceljs
5. npm run build
6. npm run dev
Keep the existing backend, MySQL, Elasticsearch running. No new database, Python package or Docker service.

USE
- Run any successful structured query, then choose PDF, Excel or CSV below its result table.
- Generate a PDF report of failed login attempts by department in November 2026
- Export top 10 employees by successful logins to Excel
- Download this result as CSV (requires current successful structured result)
- Find the November access report PDF still retrieves a stored original document.
Explicit generation prefixes and format phrases are interpreted in the UI; new report requests run a normal validated structured search (Auto becomes Precision; Verified stays Verified). The requested format is highlighted, and a user clicks the format to generate the file. Other questions still use the original backend. Ambiguous metrics and unsupported comparisons remain subject to planner clarification/rejection. There is no arbitrary multi-query/report composition feature yet.

EXPORT CONTENT
PDF: metadata, result table, optional first-15-row numeric bar chart, SQL evidence, page numbers. Built-in Helvetica cannot faithfully represent all scripts; export rejects unsupported characters instead of silently replacing them (typographic punctuation may be normalized). Use XLSX/CSV for multilingual content.
XLSX: actual typed results, styled headers, frozen header/filter and separate metadata sheet. No embedded chart.
CSV: UTF-8 BOM, quoted rectangular result table; formula-like text prefixed with apostrophe for safety. CSV has no embedded coverage or SQL metadata; preserve metadata separately from the UI or use PDF/XLSX. Percent columns contain original API units (percentage points). Nulls become blank cells.
All exports use already returned rows, including the existing 100-row cap; partial coverage/truncation shown in UI and PDF/XLSX. No new AI/DB call on export. Browser-generated files are not tamper-evident server-signed reports. Report history holds up to 100 metadata records in React state, not file contents. Refresh clears the history. It records initiated downloads, not confirmed saves.

OPTIONAL BASIC CHECK
From root: node tests/test_phase9.mjs
15 pure-function checks were run in packaging environment, along with JSX syntax transpilation and CSS parsing. No actual npm dependency install, full Vite build or browser PDF/Excel export test was performed in packaging environment; run build locally and defer full tests to Phase 10.

GIT (FINAL PHASE ONLY)
No commit or push is performed by this update. Before final publication, confirm the cloned repo root with git rev-parse --show-toplevel, audit GitHub Desktop Changes for secrets and generated files; never commit backend/appsettings.Local.json, .env files, API keys, database password, .venv, node_modules, bin/obj or generated exports. Keep package.json and package-lock.json. If secrets are already tracked, removing them locally is insufficient; rotate keys and address history before publishing. Use GitHub Desktop to commit and push at the final phase, not now.
