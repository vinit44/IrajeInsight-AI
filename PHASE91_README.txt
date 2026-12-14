IRAJEINSIGHT AI — Phase 9.1: Intelligent search discovery
Requires working Phase 9. Extract at project root, replacing App.jsx. No backend or package changes.

- Suggestions appear below search while typing, and under submitted results.
- Broad recognized keywords show clickable clarification locally; no LLM request is sent.
- Arrow Up/Down selects; Enter runs selected item; Esc hides the typing list. Tab reaches buttons.
- Selecting an analytics or generation suggestion uses the existing search pipeline in the selected mode. Selecting an exact document opens its existing indexed-text preview by ID with original download, independently of mode. Browse opens Reports.
- Capability templates are curated against the current compiler catalog; no hardcoded numerical answers. The actual document inventory is loaded on entering Unified Search or connection status change, not each keystroke. Reload the page after reindexing to discover new reports.
- No external AI or embedding calls for suggestions. Local memoized prefix/limited edit-distance matching; maximum 8 items.
- This is not arbitrary semantic autocomplete. Some full questions can yield loosely related options, and complex selected analytics still depend on the validated planner. Document metadata failure limits discovery. Existing follow-up handling is retained for month-only follow-ups when prior context exists. No production authorization is added.

Install:
  cd frontend
  npm run build
  npm run dev

Optional smoke checks from project root:
  node tests/test_phase91.mjs
  Expected: 16 suggestion checks passed.
Full Vite build/browser integration/accuracy benchmark to be verified on the user's machine in Phase 10. No Git push at this stage.
