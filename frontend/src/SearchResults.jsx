import { useState } from "react";
import { Database, Info, AlertCircle, BarChart3 } from "lucide-react";
import { ReportActions } from "./pages/GeneratedReports";
import { DocumentPreview } from "./pages/DocumentPreview";

function ResultChart({columns,rows}) {
  const [metric,setMetric]=useState(1);
  const candidates=columns.map((c,i)=>({c,i})).filter(({i})=>i>0&&rows.every(r=>typeof r[i]==="number"&&Number.isFinite(r[i])));
  if(rows.length<2||!candidates.length||rows.some(r=>r[0]==null||typeof r[0]==="object"))return null;
  const chosen=candidates.find(x=>x.i===metric)||candidates[0];
  const values=rows.slice(0,15), max=Math.max(1,...values.map(r=>Math.abs(r[chosen.i])));
  return <div className="result-chart"><div className="chart-heading"><strong><BarChart3 size={17}/> Result visualization</strong><select aria-label="Chart metric" value={chosen.i} onChange={e=>setMetric(Number(e.target.value))}>{candidates.map(({c,i})=><option key={i} value={i}>{c.label}</option>)}</select></div><p className="muted">First {values.length} of {rows.length} returned rows · bar length represents magnitude; labels preserve sign.</p>{values.map((r,i)=><div className="chart-row" key={i}><span title={String(r[0])}>{display(r[0],columns[0].type)}</span><div className="chart-track"><div className={r[chosen.i]<0?'chart-bar negative':'chart-bar'} style={{width:`${Math.abs(r[chosen.i])/max*100}%`}}/></div><strong>{display(r[chosen.i],chosen.c.type)}</strong></div>)}</div>;
}

function display(value, type) {
  if (value === null || value === undefined) return "—";
  if (type === "percent") return `${value}%`;
  if (typeof value === "number") return value.toLocaleString("en-IN", { maximumFractionDigits: 2 });
  if (type === "datetime" && typeof value === "string") return value.replace("T", " ");
  return String(value);
}
const time = value => value ? String(value).replace("T", " ") : "—";

export default function SearchResults({ result, question, preferredFormat, onExport }) {
  const [preview,setPreview]=useState(null);
  if (result.status === "document" && Array.isArray(result.documents)) return (
    <section className="query-result" aria-live="polite">
      <div className="query-result-heading"><Info size={19}/><strong>Document intelligence</strong></div>
      <p className="query-question">{question}</p>{result.interpretedQuestion && result.interpretedQuestion !== question && <p className="query-meta">Interpreted as: {result.interpretedQuestion}</p>}<p className="query-answer">{result.message}</p>
      <p className="query-meta">{result.engine} · {result.planningMethod} · {result.totalLatencyMs} ms · Synthetic snapshot</p>
      {result.documents.map(d=><div key={d.id} className="document-card"><strong>{d.title}</strong><p>{d.period || "Policy / reference"} · {d.kind.toUpperCase()}</p><div className="report-actions"><button className="secondary-button" onClick={()=>setPreview(d)}>Preview text</button><a href={d.downloadUrl}>Download original</a></div></div>)}
      {preview && result.documents.some(d=>d.id===preview.id) && <DocumentPreview doc={preview} onClose={()=>setPreview(null)}/>}
      {result.evidence?.map(e=><details key={e.key} className="query-details" open><summary>{e.title} · {e.period || "Reference"} · {e.locator}</summary><pre className="document-excerpt">{e.text}</pre></details>)}
      {result.ai && <details className="query-details"><summary>AI evidence selection details</summary><pre>{JSON.stringify(result.ai,null,2)}</pre></details>}
    </section>
  );
  const success = result.status === "success";
  const clarification = result.status === "clarify";
  const ai = result.ai;
  const coverage = result.coverage;
  return (
    <section className="query-result" aria-live="polite">
      <div className="query-result-heading">
        {success ? <Database size={19} /> : clarification ? <Info size={19} /> : <AlertCircle size={19} />}
        <strong>{success ? "Database result" : clarification ? "Clarification required" : "Search response"}</strong>
      </div>
      <p className="query-question">{question}</p>
      {result.interpretedQuestion && result.interpretedQuestion !== question && <p className="query-meta">Interpreted as: {result.interpretedQuestion}</p>}
      <p className="query-answer">{result.message}</p>
      {result.verification && result.verification !== "not_requested" && <p className="query-meta">Verification: {({deterministic_rule:"Deterministic rule; no independent AI calls",plan_agreement:"Two independently validated plans agree (not proof of correctness)",intent_agreement:"Two models agree on intent; no SQL executed",disagreement:"Plans disagree; no SQL executed",unavailable:"Independent verification unavailable"})[result.verification] || result.verification}</p>}
      {coverage?.partialCoverage && <div className="query-notice">The requested period is partially covered. Results include only available snapshot data.</div>}
      {success && (
        <>
          {result.rows?.length > 1 && <ResultChart columns={result.columns} rows={result.rows}/>}
          {result.rows?.length > 0 && <div className="query-table-scroll"><table className="query-table">
            <thead><tr>{result.columns.map((col, i) => <th key={i}>{col.label}</th>)}</tr></thead>
            <tbody>{result.rows.map((row, i) => <tr key={i}>{row.map((value, j) => <td key={j}>{display(value, result.columns[j].type)}</td>)}</tr>)}</tbody>
          </table></div>}
          {result.intentionalLimit && <p className="query-notice">Requested ranking limit: {result.resultLimit}. Showing {result.rows.length} rows.{result.hasMore ? " Additional matching groups exist outside this ranking." : ""}</p>}
          {result.truncated && <p className="query-notice">Showing the requested or capped {result.resultLimit} rows. Additional matching rows/groups exist.</p>}
          <ReportActions result={result} question={question} preferred={preferredFormat} onExport={onExport}/>
          <div className="query-evidence"><strong>Source</strong><span>{result.sources.join(", ")}</span>
            {coverage?.effectiveStart && <><strong>Effective period (IST)</strong><span>{time(coverage.effectiveStart)} to {time(coverage.effectiveEnd)} (exclusive)</span></>}
            <strong>Snapshot cutoff (IST)</strong><span>{time(result.snapshotCutoff)} (exclusive)</span>
            {result.planningMethod === "business_rule" && <><strong>Planning</strong><span>Business rule · no external AI call</span></>}
            {result.planningMethod === "ai" && <><strong>Planning</strong><span>AI-generated, validated query plan</span></>}
            <strong>Execution</strong><span>Read-only MySQL · synthetic snapshot · {result.totalLatencyMs} ms</span>
          </div>
          <details className="query-details"><summary>View SQL evidence</summary><pre>{result.sqlTemplate}</pre><pre>{JSON.stringify(result.parameters, null, 2)}</pre></details>
        </>
      )}
      {!success && result.snapshotCutoff && <p className="query-meta">Snapshot cutoff: {time(result.snapshotCutoff)} IST</p>}
      {ai && result.planningMethod === "dual_model" && <details className="query-details"><summary>Independent model planning details</summary><pre>{JSON.stringify(ai, null, 2)}</pre></details>}
      {ai && result.planningMethod !== "dual_model" && <details className="query-details"><summary>AI planning details</summary><div className="query-meta">Provider: {ai.provider || "None"} · Model: {ai.model || "—"} · Planning: {ai.latencyMs} ms · Fallback: {ai.fallbackUsed ? "Yes" : "No"}</div><pre>{JSON.stringify(ai.attempts, null, 2)}</pre></details>}
    </section>
  );
}
