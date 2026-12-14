// Client-side, on-demand exports. No new AI/database request and no server file storage.
const stamp=v=>v?String(v).replace('T',' '):'Not specified';
const str=v=>v==null?'':typeof v==='object'?JSON.stringify(v):String(v);
export function validateResult(r){
  if(r?.status!=='success'||!Array.isArray(r.columns)||!r.columns.length||r.columns.length>12||!Array.isArray(r.rows)||r.rows.length>100||r.rows.some(row=>!Array.isArray(row)||row.length!==r.columns.length))throw new Error('A successful structured result is required. Search again before exporting.');
}
export function reportMetadata(r,question,generated=new Date().toISOString()){
  const c=r.coverage||{};
  return [['Application','IrajeInsight AI'],['Data classification','Synthetic demo - not real company data'],['Original question',question],['Interpreted query',r.interpretedQuestion||question],['Result summary',r.message||''],['Generated at (UTC)',generated],['Snapshot start (IST)',stamp(r.snapshotStart)],['Snapshot cutoff (IST, exclusive)',stamp(r.snapshotCutoff)],['Timezone',r.timezone||'Asia/Kolkata'],['Requested start',stamp(c.requestedStart)],['Requested end (exclusive)',stamp(c.requestedEnd)],['Effective start',stamp(c.effectiveStart)],['Effective end (exclusive)',stamp(c.effectiveEnd)],['Partial coverage',c.partialCoverage?'YES - available portion only':'No'],['Returned rows',r.rows.length],['Query limit',r.resultLimit??'Not specified'],['Intentional ranking limit',r.intentionalLimit?'Yes':'No'],['Additional matching groups',r.hasMore?'Yes':r.hasMore===false?'No':'Not reported'],['Truncated',r.truncated?'YES - additional rows/groups exist':'No truncation reported'],['Source tables',(r.sources||[]).join(', ')],['Planning method',r.planningMethod||'Not specified'],['Verification',r.verification||'not_requested'],['SQL template',r.sqlTemplate||'Not supplied'],['SQL parameters',JSON.stringify(r.parameters||[])]];
}
// Protect spreadsheet applications from formula injection in textual cells.
export function csvCell(v){let s=str(v);if(typeof v==='string'&&/^[\s\uFEFF]*[=+\-@]|^[\t\r\n]/u.test(s))s="'"+s;return '"'+s.replace(/"/g,'""')+'"';}
export function makeCsv(r){validateResult(r);return '\uFEFF'+[r.columns.map(c=>csvCell(c.label)).join(','),...r.rows.map(row=>row.map(csvCell).join(','))].join('\r\n')+'\r\n';}
const view=(v,c)=>v==null?'':c?.type==='percent'?str(v)+'%':str(v);
function download(blob,name){const url=URL.createObjectURL(blob);const a=document.createElement('a');a.href=url;a.download=name;document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),30000);}
export async function exportReport(r,question,format){
  validateResult(r);
  if(!['pdf','xlsx','csv'].includes(format))throw new Error('Unknown report format.');
  const generated=new Date().toISOString(),meta=reportMetadata(r,question,generated);
  const name='IrajeInsight_Report_'+generated.replace(/[:.]/g,'-')+'.'+format;
  if(format==='csv'){
    download(new Blob([makeCsv(r)],{type:'text/csv;charset=utf-8'}),name);
  }else if(format==='xlsx'){
    const module=await import('exceljs');const ExcelJS=module.default||module;
    const wb=new ExcelJS.Workbook();wb.creator='IrajeInsight AI';wb.created=new Date(generated);
    const sheet=wb.addWorksheet('Query results',{views:[{state:'frozen',ySplit:1}]});
    sheet.addRow(r.columns.map(c=>c.label));
    const head=sheet.getRow(1);head.font={bold:true,color:{argb:'FFFFFFFF'}};head.fill={type:'pattern',pattern:'solid',fgColor:{argb:'FF244B78'}};
    for(const row of r.rows){const rr=sheet.addRow(row.map(v=>v==null?null:typeof v==='number'||typeof v==='boolean'?v:str(v)));rr.eachCell((cell,i)=>{if(r.columns[i-1].type==='percent'&&typeof cell.value==='number')cell.numFmt='0.00"%"';});if(rr.number%2===0)rr.eachCell(cell=>{cell.fill={type:'pattern',pattern:'solid',fgColor:{argb:'FFF1F5F9'}};});}
    r.columns.forEach((c,i)=>{sheet.getColumn(i+1).width=Math.min(55,Math.max(14,str(c.label).length+3,...r.rows.map(row=>Math.min(50,str(row[i]).length+2))));});
    if(r.rows.length)sheet.autoFilter={from:{row:1,column:1},to:{row:r.rows.length+1,column:r.columns.length}};
    const info=wb.addWorksheet('Report metadata');info.columns=[{width:35},{width:95}];info.addRow(['Field','Value']);info.getRow(1).font={bold:true,color:{argb:'FFFFFFFF'}};info.getRow(1).fill={type:'pattern',pattern:'solid',fgColor:{argb:'FF244B78'}};for(const row of meta){const rr=info.addRow(row.map(str));rr.getCell(2).alignment={wrapText:true,vertical:'top'};rr.height=Math.min(300,Math.max(18,Math.ceil(str(row[1]).length/85)*16));}
    const buffer=await wb.xlsx.writeBuffer();download(new Blob([buffer],{type:'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'}),name);
  }else{
    // Built-in PDF fonts are limited. Fail explicitly rather than corrupt non-Latin text.
    const safe=s=>str(s).replace(/[\u2018\u2019]/g,"'").replace(/[\u201c\u201d]/g,'"').replace(/[\u2013\u2014]/g,'-').replace(/\u2026/g,'...').replace(/\u2192/g,'->');
    const body=r.rows.map(row=>row.map((v,i)=>safe(view(v,r.columns[i]))));const headers=r.columns.map(c=>safe(c.label));const details=meta.map(row=>row.map(safe));
    if([...headers,...body.flat(),...details.flat()].some(t=>/[^\x09\x0a\x0d\x20-\x7e\xa0-\xff]/.test(t)))throw new Error('This PDF font does not support some characters in the result. Export Excel or CSV to preserve the full text.');
    const [{jsPDF},{autoTable}]=await Promise.all([import('jspdf'),import('jspdf-autotable')]);
    const doc=new jsPDF({orientation:r.columns.length>5?'landscape':'portrait',unit:'mm',format:'a4',compress:true});
    const w=doc.internal.pageSize.getWidth(),h=doc.internal.pageSize.getHeight();
    const tableOptions={theme:'grid',margin:{top:25,bottom:18,left:14,right:14},styles:{font:'helvetica',fontSize:9,overflow:'linebreak',cellPadding:2.5},headStyles:{fillColor:[36,75,120],textColor:255},alternateRowStyles:{fillColor:[243,246,250]},rowPageBreak:'avoid'};
    autoTable(doc,{...tableOptions,startY:25,head:[['Report detail','Value']],body:details.slice(0,19),columnStyles:{0:{cellWidth:48}}});
    let y=doc.lastAutoTable.finalY+8;if(y>h-35){doc.addPage();y=25;}doc.setFontSize(12);doc.setTextColor(36,75,120);doc.text('Query results',14,y);
    autoTable(doc,{...tableOptions,startY:y+5,head:[headers],body,horizontalPageBreak:true,horizontalPageBreakRepeat:0,showHead:'everyPage'});
    if(!r.rows.length){let yy=doc.lastAutoTable.finalY+6;if(yy>h-20){doc.addPage();yy=25;}doc.setFontSize(10);doc.text('No matching rows in the returned result.',14,yy);}
    // Simple data-driven bar chart only for a suitable numeric column.
    const metric=r.columns.findIndex((c,i)=>i>0&&r.rows.length>=2&&r.rows.every(row=>typeof row[i]==='number'&&Number.isFinite(row[i])));
    if(metric>0){doc.addPage();doc.setFontSize(12);doc.text('Result visualization (first 15 returned rows)',14,27);doc.setFontSize(9);doc.text(safe(r.columns[metric].label)+' - bar length is magnitude; values retain sign',14,34);const rows=r.rows.slice(0,15),max=Math.max(1,...rows.map(row=>Math.abs(row[metric])));rows.forEach((row,i)=>{const yy=43+i*8;doc.setTextColor(45,55,70);doc.text(safe(str(row[0])).slice(0,27),14,yy);doc.setFillColor(226,232,240);doc.rect(65,yy-4,w-107,5,'F');doc.setFillColor(...(row[metric]<0?[148,70,70]:[36,75,120]));doc.rect(65,yy-4,(w-107)*Math.abs(row[metric])/max,5,'F');doc.text(safe(view(row[metric],r.columns[metric])),w-14,yy,{align:'right'});});}
    doc.addPage();autoTable(doc,{...tableOptions,startY:25,head:[['Query evidence','Value']],body:details.slice(19),columnStyles:{0:{cellWidth:45}}});
    const pages=doc.internal.getNumberOfPages();for(let i=1;i<=pages;i++){doc.setPage(i);doc.setFillColor(36,75,120);doc.rect(0,0,w,17,'F');doc.setTextColor(255);doc.setFontSize(13);doc.text('IrajeInsight AI | Enterprise analytics report',14,11);doc.setTextColor(90,100,115);doc.setFontSize(8);doc.text('Synthetic demo | '+generated,14,h-9);doc.text(`Page ${i} of ${pages}`,w-14,h-9,{align:'right'});}download(doc.output('blob'),name);
  }
  return {id:generated+'-'+format,filename:name,format,question,generated,rows:r.rows.length,truncated:!!r.truncated,partial:!!r.coverage?.partialCoverage};
}
