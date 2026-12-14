import {getSuggestions,buildDiscoveryIndex} from '../../frontend/src/services/metadataDiscovery.mjs';
import {mkdir,writeFile} from 'node:fs/promises';
import {performance} from 'node:perf_hooks';
const base='http://127.0.0.1:5080';
async function load(path){const r=await fetch(base+path,{signal:AbortSignal.timeout(15000)});if(!r.ok)throw Error(`${path}: ${r.status}`);return r.json();}
const [catalog,inventory]=await Promise.all([load('/api/discovery'),load('/api/documents')]);
if(catalog.valueStatus!=='available'||catalog.documentStatus!=='available'||inventory.count!==23)throw Error('Catalog or inventory not ready');
const docs=inventory.documents,index=buildDiscoveryIndex(catalog,docs), results=[];
function check(q,predicate,mode='auto'){
 const start=performance.now();const a=getSuggestions(q,docs,mode,8,index);const ms=performance.now()-start;
 const keys=a.map(x=>x.doc?`doc:${x.doc.id}`:x.page?`page:${x.page}`:`q:${String(x.question).toLowerCase()}`);
 const passed=a.length<=8&&new Set(keys).size===a.length&&predicate(a);
 results.push({query:q,mode,passed,localRankingMs:+ms.toFixed(3),suggestions:a.map(x=>({label:x.label,question:x.question,docId:x.doc?.id,period:x.doc?.period,kind:x.kind}))});console.log(passed?'PASS':'FAIL',q,`${ms.toFixed(2)} ms`,a.map(x=>x.label).join(' | '));
}
const has=(regex)=>a=>a.some(x=>regex.test(x.question||x.label||''));
for(const [q,re] of [['emp',/employee/i],['employee',/employee/i],['staff',/employee/i],['workforce',/employee/i],['personnel',/employee/i],['employe',/employee/i],['login',/login/i],['authentication',/login/i],['logout',/logout/i],['logn',/login/i],['department',/department/i],['dept',/department/i],['designation',/designation/i],['designaton',/designation/i],['device',/device/i],['duration',/duration/i],['sensitivity',/sensitivity/i],['critical',/critical/i],['severity',/severity/i],['resource',/resource/i],['session',/session/i],['today',/today/i],['yesterday',/yesterday/i],['year',/year|month|2026/i],['top 10',/top 10/i],['top 5',/top 5/i]])check(q,has(re));
check('report',a=>a.some(x=>x.doc)&&a.some(x=>x.page==='Reports')&&a.some(x=>x.kind==='Generate'));
check('November PDF',a=>a.some(x=>x.doc)&&a.filter(x=>x.doc).every(x=>x.doc.period==='2026-11'&&x.doc.kind==='pdf'));
check('October Excel',a=>a.some(x=>x.doc)&&a.filter(x=>x.doc).every(x=>x.doc.period==='2026-10'&&x.doc.kind==='xlsx'));
check('November security report',a=>a.some(x=>x.doc?.period==='2026-11'&&/security/i.test(x.doc.title)));
for(const field of ['employee.designation','department.location','login.device']){const value=catalog.values?.[field]?.[0];if(value)check(value,has(new RegExp('equals '+value.replace(/[.*+?^${}()|[\]\\]/g,'\\$&'),'i')));}
for(const q of ['weather','banana','salary','delete employees','top 101'])check(q,a=>a.length===0);
check('device',a=>a.every(x=>!x.question),'documents');
const out=new URL('./results/',import.meta.url);await mkdir(out,{recursive:true});await writeFile(new URL('discovery-live.json',out),JSON.stringify(results,null,2));console.log(`${results.filter(x=>x.passed).length}/${results.length} live metadata suggestion checks passed. Local ranking time excludes catalog fetch and browser rendering.`);
