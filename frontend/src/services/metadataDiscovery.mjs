import {getSuggestions as legacySuggestions,isDiscoveryQuery as legacyDiscovery} from './searchSuggestions.mjs';
// Metadata-driven extension: the compiler's approved semantic catalog, not raw database schema.
const normalize=s=>String(s??'').normalize('NFKC').toLowerCase().replace(/[^\p{L}\p{N}]+/gu,' ').trim().replace(/\s+/g,' ');
const words=s=>normalize(s).split(' ').filter(Boolean);
const stop=new Set('a an the of for in on at by to from and or is are was were be been do does did can could would should please me my our show find give tell how many much what list display get'.split(' '));
const glossary={emp:'employee employees staff workforce personnel headcount',employee:'employee employees staff workforce personnel emp',staff:'employee employees staff workforce personnel emp',workforce:'employee employees staff workforce personnel',personnel:'employee employees staff workforce personnel',dept:'department departments team',department:'department departments dept team',authentication:'login logins sign in authentication',signin:'login logins authentication',logn:'login',signout:'logout logouts',unsuccessful:'failed failure',failure:'failed failure',faild:'failed',successful:'success successful',succeeded:'success successful',threat:'security event threat',incident:'security event incident',risk:'security severity sensitivity',privileged:'access session resource privileged',permission:'access policy permission',server:'server resource',avg:'average duration',mean:'average duration',cnt:'count total',stats:'count statistics summary',reprt:'report',mfa:'mfa authentication',retention:'retention',yearly:'year annual monthly',quarterly:'quarter period',highest:'top ranking maximum',lowest:'bottom minimum',mobile:'mobile device',laptop:'laptop device'};
const nouns={departments:'departments',employees:'employees',resources:'resources',login_logs:'login attempts',access_sessions:'access sessions',security_events:'security events'};
const native={department:'departments',employee:'employees',resource:'resources',login:'login_logs',access:'access_sessions',security:'security_events',event:null};
const months='january february march april may june july august september october november december'.split(' ');
const monthOf=t=>months.findIndex(m=>m===t||m.slice(0,3)===t||m==='september'&&t==='sept');
const periodLabel=p=>{const [y,m]=String(p).split('-');const name=months[Number(m)-1];return name?`${name[0].toUpperCase()+name.slice(1)} ${y}`:p;};
const documentWords=new Set('report reports document documents file files pdf excel xlsx docx txt policy policies'.split(' '));
// Do not suggest execution of destructive commands; other topics are judged against available metadata.
const unsafe=/^(?:please )?(?:delete|drop|truncate|insert|update|alter)\b/i;
const human=s=>String(s).replace(/[_\.]/g,' ');
const distinct=a=>[...new Set(a)];
function distance(a,b){let p=Array.from({length:b.length+1},(_,i)=>i);for(let i=1;i<=a.length;i++){const r=[i];for(let j=1;j<=b.length;j++)r[j]=Math.min(r[j-1]+1,p[j]+1,p[j-1]+(a[i-1]!==b[j-1]?1:0));p=r;}return p[b.length];}
function tokenScore(t,w){if(t===w)return 12;if(t.length>=3&&w.startsWith(t))return 7;if(t.length>=5&&w.length>=5&&Math.abs(t.length-w.length)<=1&&distance(t,w)<=1)return 4;return 0;}
function expanded(t){return distinct([t,...words(glossary[t]||'')]);}
function match(tokens,lexicon){if(!tokens.length)return 0;let total=0;for(const t of tokens){let best=0;for(const variant of expanded(t))for(const w of lexicon){const n=tokenScore(variant,w);best=Math.max(best,variant===t?n:Math.max(0,n-2));}if(!best)return 0;total+=best;}return total/tokens.length;}
function validCatalog(c){return c&&Array.isArray(c.datasets)?c.datasets.filter(d=>typeof d?.id==='string'&&/^[a-z_]+$/.test(d.id)&&Array.isArray(d.fields)).slice(0,60):[];}
function validField(f){return typeof f?.id==='string'&&/^[a-z_]+\.[a-z_]+$/.test(f.id)&&typeof f.label==='string'&&['text','integer','number','datetime'].includes(f.type);}
function cleanLabel(s){return String(s).replace(/\s*\(IST\)/gi,'').replace(/\s*\(1=yes, 0=no\)/gi,'').trim();}
const cap=s=>s.charAt(0).toUpperCase()+s.slice(1);
// Build reusable candidate index only when API metadata changes, not on every keystroke.
export function buildDiscoveryIndex(catalog,documents=[]){
 const candidates=[];
 const add=(key,label,question,terms,base,options={})=>candidates.push({id:`meta:${key}`,label,question,kind:'Analytics',lexicon:distinct(words(terms)),base,...options});
 for(const d of validCatalog(catalog)){
  const noun=nouns[d.id]||human(d.id), core=words(`${noun} ${human(d.id)}`).join(' ');
  add(`${d.id}:count`,`Total ${noun}`,`How many ${noun} are in the entire dataset?`,`${core} count total number statistics summary`,22,{dataset:d.id,hasPeriod:!!d.hasPeriod});
  if(d.hasPeriod)for(const [label,terms] of [['today','today daily current day'],['yesterday','yesterday previous day'],['this month','this month current monthly'],['last month','last month previous monthly']])add(`${d.id}:relative:${label}`,`${cap(noun)} · ${label}`,`How many ${noun} occurred ${label}?`,`${core} ${terms} count total`,18,{dataset:d.id,hasPeriod:true,relative:true});
  for(const f of d.fields.filter(validField).slice(0,100)){
   const [entity,prop]=f.id.split('.'), label=cleanLabel(f.label), labelWords=`${label} ${human(f.id)} ${prop}`;
   const nativeBonus=native[entity]===d.id?10:0, shared=`${core} ${labelWords}`;
   // IDs are not suggested as aggregates. Names are intentionally not mined for values.
   if(!['id','name'].includes(prop)&&f.type!=='datetime'&&f.type!=='number'){
    add(`${d.id}:${f.id}:group`,`${cap(noun)} by ${label.toLowerCase()}`,`Show ${noun} count grouped by ${label.toLowerCase()}.`,`${shared} count grouped breakdown distribution category statistics`,14+nativeBonus,{dataset:d.id,hasPeriod:!!d.hasPeriod,groupLabel:label});
   }
   if(f.type==='number')for(const [op,word] of [['avg','average'],['sum','total'],['min','minimum'],['max','maximum']])
    add(`${d.id}:${f.id}:${op}`,`${cap(word)} ${label.toLowerCase()} · ${noun}`,`Show ${word} ${label.toLowerCase()} for ${noun}.`,`${shared} ${word} ${op} duration statistics`,16+nativeBonus,{dataset:d.id,hasPeriod:!!d.hasPeriod});
   if(f.type==='datetime'){
    add(`${d.id}:${f.id}:list`,`${label} · ${noun}`,`Show ${label.toLowerCase()} for ${noun} records, limited to 100 rows.`,`${shared} timestamp date time list`,14+nativeBonus,{dataset:d.id,hasPeriod:!!d.hasPeriod});
   }
   if(['name','id'].includes(prop)){
    add(`${d.id}:${f.id}:distinct`,`Distinct ${label.toLowerCase()} · ${noun}`,`How many distinct ${label.toLowerCase()} values are in ${noun}?`,`${shared} unique distinct count`,5+nativeBonus,{dataset:d.id,hasPeriod:!!d.hasPeriod});
   }
   // Actual category values, plus compiler-approved enums. Never arbitrary row contents.
   const values=distinct([...(Array.isArray(f.allowedValues)?f.allowedValues:[]),...(Array.isArray(catalog?.values?.[f.id])?catalog.values[f.id]:[])]).filter(v=>typeof v==='string'&&v.length<=60&&/^[\p{L}\p{N}][\p{L}\p{N} /&_.()\-]*$/u.test(v)).slice(0,40);
   for(const v of values){
    const phrase=`${label} equals ${v}`;
    add(`${d.id}:${f.id}:value:${v}`,`${cap(noun)} · ${label}: ${v}`,`How many ${noun} have ${phrase}?`,`${shared} ${v} count total`,11+nativeBonus,{dataset:d.id,hasPeriod:!!d.hasPeriod,category:v});
   }
  }
 }
 const docs=documents.filter(d=>Number.isInteger(d?.id)&&typeof d.title==='string'&&typeof d.kind==='string').slice(0,300);
 for(const d of docs){const vocab=Array.isArray(catalog?.documentVocabulary?.[d.id])?catalog.documentVocabulary[d.id].filter(x=>typeof x==='string').slice(0,48):[];const titleWords=words(`${d.title} ${d.kind} ${d.period||''} ${periodLabel(d.period||'')} ${d.kind==='xlsx'?'excel workbook spreadsheet':d.kind==='docx'?'word policy document':''}`);candidates.push({id:`doc:${d.id}`,label:d.title,detail:`${d.period?periodLabel(d.period):'Reference'} · ${d.kind.toUpperCase()}`,kind:'Document',doc:d,lexicon:distinct([...titleWords,...vocab.flatMap(words)]),titleWords,base:19});}
 return candidates;
}
function rankingQuery(raw){const q=normalize(raw);return q.match(/^(?:top|highest|most)(?: (\d+))?(?: (.+))?$/);}
export function getSuggestions(raw,documents=[],mode='auto',limit=8,index=[],history=[]){
 const q=normalize(raw);if(!q||q.length>180||unsafe.test(q))return [];
 const tokens=words(q), top=rankingQuery(q), n=Number(top?.[1]||10);
 if(top&&(n<1||n>100))return [];
 const max=Math.max(1,Math.min(8,limit));
 const explicitMonth=tokens.map(monthOf).find(i=>i>=0),year=tokens.find(t=>/^\d{4}$/.test(t));
 const temporal=explicitMonth!==undefined||!!year;
 const explicitKind=tokens.includes('pdf')?'pdf':tokens.some(t=>['xlsx','excel'].includes(t))?'xlsx':tokens.includes('docx')?'docx':tokens.includes('txt')?'txt':null;
 const docIntent=tokens.some(t=>documentWords.has(t));
 const periodAllowed=p=>(explicitMonth===undefined||String(p??'').slice(5,7)===String(explicitMonth+1).padStart(2,'0'))&&(!year||String(p??'').startsWith(year+'-'));
 // Maintain old supported shortcuts. Strong metadata matches are preferred for new vocabulary.
 let legacy=legacySuggestions(raw,documents,mode,8).map((x,i)=>({...x,rank:x.page&&tokens.length===1?200:x.question&&!docIntent?155-i:130-i}));
 if(docIntent&&!temporal){const extra=legacySuggestions(raw,[],mode,8).filter(x=>x.kind==='Generate');legacy.push(...extra.map((x,i)=>({...x,rank:154-i})));}
 if(tokens.length>1&&docIntent){const meaningful=tokens.filter(t=>!stop.has(t)&&!documentWords.has(t)&&monthOf(t)<0&&!/^\d{4}$/.test(t));if(meaningful.length)legacy=legacy.filter(x=>x.page||x.doc&&match(meaningful,words(x.doc.title))||x.question&&match(meaningful,words(x.question)));}
 if(top&&!top[2])return legacy.filter(x=>x.question&&normalize(x.question).includes(`top ${n}`)).slice(0,max); // preserve curated ranking choices
 if(temporal&&tokens.some(t=>['security','severity','access','resource','employees','employee','emp'].includes(t)))legacy=legacy.filter(x=>x.doc||x.page||!String(x.id).startsWith('period:')&&!String(x.id).startsWith('year:'));
 const content=tokens.filter(t=>!stop.has(t)&&monthOf(t)<0&&!/^\d{4}$/.test(t)&&!(top&&['top','highest','most',String(n)].includes(t)));
 const significant=content.filter(t=>!documentWords.has(t));
 const dynamic=[];
 const recent=history.filter(x=>x?.status==='success').slice(0,10).map(x=>normalize(x.question));
 for(const c of index){
  if(c.doc){if(explicitKind&&c.doc.kind!==explicitKind||!periodAllowed(c.doc.period))continue;if(top)continue;
   const relevant=significant.length?match(significant,c.lexicon):docIntent||temporal?8:0;if(!relevant)continue;
   const titleScore=significant.length?match(significant,c.titleWords||[]):0;
   dynamic.push({...c,rank:relevant*10+c.base+titleScore*2+(docIntent?30:-18)});continue;}
  if(mode==='documents'||docIntent||!significant.length)continue;
  if(top&&!c.groupLabel)continue;
  if(temporal&&(!c.hasPeriod||c.relative))continue;
  if(c.relative&&!significant.some(t=>['today','yesterday','daily','month','monthly','current','previous','last'].includes(t)))continue;
  const relevance=match(significant,c.lexicon);if(!relevance)continue;
  if(c.category&&!significant.some(t=>match([t],words(c.category))))continue;
  // Date-qualified suggestions retain the date. Only suggest periods known from inventory; no invented dates.
  let periods=[null];if(temporal){const known=distinct(documents.map(d=>d.period).filter(p=>/^\d{4}-(0[1-9]|1[0-2])$/.test(p)&&periodAllowed(p)));periods=explicitMonth!==undefined?known:distinct(known.map(p=>p.slice(0,4)));if(!periods.length)continue;}
  for(const period of periods){let label=c.label,question=c.question;
   if(top){const noun=nouns[c.dataset]||human(c.dataset);label=`Top ${n} ${c.groupLabel.toLowerCase()} groups by ${noun} count`;question=`Show the top ${n} ${c.groupLabel.toLowerCase()} groups by ${noun} count.`;}
   if(period){const p=period.includes('-')?periodLabel(period):period;question=question.replace(/\s+in the entire dataset\?$/i,'?').replace(/[?.]$/,'')+` in ${p}?`;label+=` · ${p}`;}
   const bonus=recent.some(h=>h===normalize(question))?4:0;
   // Exact category value should beat a generic group match.
   const categoryBonus=c.category&&significant.some(t=>words(c.category).includes(t))?16:0;
   dynamic.push({...c,id:c.id+(period?`:${period}`:'')+(top?`:top${n}`:''),label,question,rank:relevance*10+c.base+categoryBonus+bonus});
  }
 }
 // Deduplicate both IDs and normalized executable questions, not just visible labels.
 const seen=new Set(),out=[],deferred=[];
 const sorted=[...legacy,...dynamic].sort((a,b)=>b.rank-a.rank||String(b.doc?.period||'').localeCompare(String(a.doc?.period||''))||a.label.localeCompare(b.label));
 const hasAnalytics=sorted.some(x=>x.question),hasDocs=sorted.some(x=>x.doc);let docCount=0,queryCount=0;
 const docCap=hasAnalytics?(docIntent?Math.max(1,max-2):Math.max(1,Math.floor(max/2))):max;
 const queryCap=hasDocs&&docIntent?Math.max(1,Math.floor(max/2)):max;
 for(const item of sorted){const key=item.doc?`doc:${item.doc.id}`:item.page?`page:${item.page}`:`q:${normalize(item.question)}`;if(seen.has(key))continue;seen.add(key);if(item.doc&&docCount>=docCap||item.question&&queryCount>=queryCap){deferred.push(item);continue;}out.push(item);if(item.doc)docCount++;if(item.question)queryCount++;if(out.length>=max)break;}
 return [...out,...deferred].slice(0,max);
}
export function isDiscoveryQuery(raw,previous){const q=normalize(raw);if(!q||unsafe.test(q))return false;if(previous&&(/^(active|inactive|today|yesterday|only|last month|this month|last year)$/.test(q)||monthOf(q)>=0))return false;if(legacyDiscovery(raw,previous))return true;return /^\p{L}[\p{L}\p{N}]*$/u.test(q)||/^(?:top|highest|most)(?: \d+)?$/.test(q);}
