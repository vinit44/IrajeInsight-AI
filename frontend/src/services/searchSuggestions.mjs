// Capability templates, not stored answers. Actual documents are from the inventory API.
const groups = [
 ['employees','emp employee employees employe staff workforce personnel headcount',[
 ['Total employees','How many employees are there?'],['Active employees','How many active employees are there?'],['Inactive employees','How many inactive employees are there?'],['Employees by department','Show employee count grouped by department.'],['Employee login activity','How many unique employees successfully logged in today?'],['Top employees by logins','Show the top 10 employees by successful login count.']]],
 ['login','login logins log log-in authentication',[
 ['Total login attempts','How many login attempts are in the entire dataset?'],['Successful logins','How many successful login events are in the entire dataset?'],['Failed logins','How many failed login attempts are in the entire dataset?'],['Employees logged in today','How many unique employees successfully logged in today?'],['Monthly login activity','Show login attempt counts grouped by month.'],['Currently logged in employees','How many distinct employees are currently logged in at the snapshot cutoff?']]],
 ['logout','logout logouts signout sign-out',[
 ['Login and logout timestamps','Show employee ID, login time and logout time for successful login records, most recent login first.'],['Recorded logouts','How many successful login records have a non-null logout time?'],['Open login records','How many successful login records have no logout time at the snapshot cutoff?']]],
 ['security','security incident incidents critical severity threat',[
 ['Total security events','How many security events are in the entire dataset?'],['Critical security events','How many critical security events are in the entire dataset?'],['Events by severity','Show security event counts grouped by severity.'],['Monthly security activity','Show security event counts grouped by month.']]],
 ['department','department departments dept team',[
 ['Department count','How many departments are there?'],['Employees by department','Show employee count grouped by department.'],['Login activity by department','Show login attempt count grouped by department.']]],
 ['resource','resource resources server application',[
 ['Resource count','How many resources are there?'],['Top accessed resources','Show the top 10 resources by access session count.'],['Resources by sensitivity','Show resource count grouped by sensitivity.']]],
 ['session','session sessions access duration',[
 ['Total access sessions','How many access sessions are in the entire dataset?'],['Active access sessions','How many access sessions have Active status at the snapshot cutoff?'],['After-hours access','How many after-hours access sessions are in the entire dataset?']]],
 ['top','top rank ranking highest most',[
 ['Top employees by successful logins','Show the top {n} employees by successful login count.'],['Top employees by failed logins','Show the top {n} employees by failed login count.'],['Top departments by login attempts','Show the top {n} departments by login attempt count.'],['Top resources by access sessions','Show the top {n} resources by access session count.'],['Top employees by security events','Show the top {n} employees by security event count.']]],
 ['report','report reports document documents pdf excel xlsx csv policy policies mfa password file files',[
 ['Generate employee headcount report','Generate a PDF report of total employee headcount.'],['Generate monthly login report','Generate a PDF report of login attempt counts grouped by month.'],['Generate security summary','Generate an Excel report of security event counts grouped by severity.']]],
 ['year','year years yearly annual month months monthly date dates',[
 ['Monthly login activity','Show login attempt counts grouped by month.'],['Monthly security activity','Show security event counts grouped by month.']]]
];
const months=['january','february','march','april','may','june','july','august','september','october','november','december'];
const norm=s=>String(s??'').toLowerCase().replace(/[^\p{L}\p{N}]+/gu,' ').trim().replace(/\s+/g,' ');
function dist(a,b){let p=Array.from({length:b.length+1},(_,i)=>i);for(let i=1;i<=a.length;i++){const r=[i];for(let j=1;j<=b.length;j++)r[j]=Math.min(r[j-1]+1,p[j]+1,p[j-1]+(a[i-1]===b[j-1]?0:1));p=r;}return p[b.length];}
function score(t,w){return t===w?9:t.length>=2&&w.startsWith(t)?5:t.length>=4&&Math.abs(t.length-w.length)<=1&&dist(t,w)<=1?3:0;}
function matchMonth(t){return months.findIndex(m=>t===m||t===m.slice(0,3)||t==='sept'&&m==='september');}
function periodLabel(p){const [y,m]=String(p??'').split('-');return months[Number(m)-1]?`${months[Number(m)-1][0].toUpperCase()+months[Number(m)-1].slice(1)} ${y}`:p;}
export function isDiscoveryQuery(raw,previous){const q=norm(raw);if(!q)return false;if(/^top(?: (?:[1-9]|[1-9]\d|100))?$/.test(q))return true;const t=q.split(' ');if(t.length!==1)return false;if(matchMonth(q)>=0)return !previous;return groups.some(([,aliases])=>aliases.split(' ').includes(q));}
export function getSuggestions(raw,documents=[],mode='auto',limit=8){
 const q=norm(raw);if(!q||q.length>180)return [];const tokens=q.split(' ');const top=q.match(/^top(?: (\d+))?$/);const n=top?Number(top[1]||10):10;if(top&&(n<1||n>100))return [];
 const wantedMonth=tokens.map(matchMonth).find(x=>x>=0);const wantedYear=tokens.find(t=>/^20\d{2}$/.test(t));const wantedKind=tokens.includes('pdf')?'pdf':tokens.some(t=>['excel','xlsx'].includes(t))?'xlsx':tokens.includes('docx')?'docx':null;
 const out=[];const add=(item,rank)=>out.push({...item,rank});
 const reportish=tokens.some(t=>['report','reports','document','documents','file','files','pdf','excel','xlsx','policy','policies','mfa','password'].includes(t));
 for(const [group,aliases,templates] of groups){const words=aliases.split(' ');const r=tokens.reduce((s,t)=>s+Math.max(0,...words.map(w=>score(t,w))),0);if(!r||mode==='documents')continue;if(top&&group!=='top')continue;if(group==='top'&&!top&&!tokens.some(t=>['top','rank','ranking'].includes(t)))continue;if(wantedMonth!==undefined||wantedYear)continue;if(reportish&&group!=='report')continue; if(group==='report'&&tokens.some(t=>['policy','policies','mfa','password'].includes(t)))continue;if(group==='report'&&wantedKind&&wantedKind!=='pdf'&&wantedKind!=='xlsx')continue;
 templates.forEach(([label,question],i)=>{const generate=question.startsWith('Generate ');if(wantedKind&&generate&&!question.toLowerCase().includes(wantedKind==='xlsx'?'excel':'pdf'))return;add({id:`q:${question}`,label:label.replace('Top ',`Top ${n} `),question:question.replace('{n}',String(n)),kind:generate?'Generate':'Analytics'},r*10-i+(reportish&&generate?25:0));});}
 { // An explicit document selection previews the exact file, independent of query mode.
 const validDocs=documents.filter(d=>Number.isInteger(d?.id)&&typeof d.title==='string'&&typeof d.kind==='string');
 const docTokens=tokens.filter(t=>!['report','reports','document','documents','file','files','year','years','yearly','annual','month','months','monthly','date','dates'].includes(t)&&matchMonth(t)<0&&!/^20\d{2}$/.test(t)&&!['pdf','excel','xlsx','docx'].includes(t));
 for(const d of validDocs){if(wantedKind&&d.kind!==wantedKind)continue;if(tokens.some(t=>['year','years','yearly','annual','month','months','monthly'].includes(t))&&!d.period)continue;if(wantedMonth!==undefined&&String(d.period??'').slice(5,7)!==String(wantedMonth+1).padStart(2,'0'))continue;if(wantedYear&&!String(d.period??'').startsWith(wantedYear+'-'))continue;if(tokens.some(t=>['policy','policies'].includes(t))&&d.kind!=='docx')continue;if(tokens.some(t=>['report','reports'].includes(t))&&!d.period)continue;
 const words=norm(`${d.title} ${d.kind} ${d.period||''} ${d.period?periodLabel(d.period):''}`).split(' ');const r=docTokens.reduce((s,t)=>s+Math.max(0,...words.map(w=>score(t,w))),0);const generic=reportish||wantedMonth!==undefined||wantedYear||tokens.some(t=>['year','years','yearly','annual','month','months','monthly'].includes(t));if(!r&&(!generic||docTokens.length))continue;add({id:`doc:${d.id}`,label:d.title,detail:`${d.period?periodLabel(d.period):'Reference'} · ${d.kind.toUpperCase()}`,kind:'Document',doc:d},r*10+(generic?95:12));}
 if(tokens.some(t=>['report','reports','document','documents','file','files','pdf','excel','xlsx','policy','policies'].includes(t))||mode==='documents'&&tokens.some(t=>['year','month'].includes(t)))add({id:'browse',label:'Browse all available reports and policies',kind:'Library',page:'Reports'},120);
 }
 if(mode!=='documents'){
 const periods=[...new Set(documents.map(d=>d.period).filter(p=>/^20\d{2}-(0[1-9]|1[0-2])$/.test(p)))].sort().reverse();
 if(wantedMonth!==undefined||wantedYear||tokens.some(t=>['year','yearly','years','annual'].includes(t))){const selected=periods.filter(p=>(wantedMonth===undefined||p.slice(5)===String(wantedMonth+1).padStart(2,'0'))&&(!wantedYear||p.startsWith(wantedYear+'-')));if(wantedMonth!==undefined){for(const p of selected){const label=periodLabel(p);for(const [i,status] of ['failed','successful',''].entries())add({id:`period:${p}:${status}`,kind:'Analytics',label:`${status?status[0].toUpperCase()+status.slice(1)+' ':''}Login attempts · ${label}`,question:`How many ${status?status+' ':''}login attempts occurred in ${label}?`},85-i);}}else for(const y of [...new Set(selected.map(p=>p.slice(0,4)))])add({id:`year:${y}`,kind:'Analytics',label:`Login attempts in ${y} (available snapshot)`,question:`How many login attempts occurred in ${y}?`},110);}
 }
 // Keep complete query suggestions related; no fallback to unrelated generic content.
 return [...new Map(out.sort((a,b)=>b.rank-a.rank||String(b.doc?.period||'').localeCompare(String(a.doc?.period||''))).map(x=>[x.id,x])).values()].slice(0,Math.max(1,Math.min(8,limit)));
}
