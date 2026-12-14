"""IrajeInsight AI Phase 2: reproducible, fictional enterprise demo data.
Run from project root: python scripts/generate_enterprise_data.py
Dependencies: reportlab, python-docx, openpyxl. No network or database access.
"""
import argparse
import csv
import json
import random
from collections import Counter, defaultdict
from datetime import datetime, timedelta, timezone
from pathlib import Path
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import getSampleStyleSheet
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle
from docx import Document
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill
from openpyxl.utils import get_column_letter

IST = timezone(timedelta(hours=5, minutes=30))
DEPTS = ['IT', 'Cybersecurity', 'Finance', 'Human Resources', 'Operations', 'Sales', 'Support', 'Engineering', 'Compliance', 'Administration']
FIRST = ['Aarav','Anaya','Aditya','Isha','Rohan','Meera','Nikhil','Neha','Kabir','Riya','Arjun','Sana','Vivaan','Diya','Karan','Aditi','Varun','Tara','Rahul','Nisha']
LAST = ['Shah','Patel','Rao','Joshi','Sharma','Mehta','Kulkarni','Naik','Desai','Iyer','Reddy','Kapoor','Nair','Sinha','Bhat','Menon','Gupta','Sen','Das','Verma']

def iso(t):
    return t.isoformat(timespec='seconds') if t is not None else None

def write_csv(path, rows):
    with path.open('w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0]))
        w.writeheader(); w.writerows(rows)

def write_json(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False)+'\n', encoding='utf-8')

def make_pdf(path, title, period, cutoff, labels, values):
    styles = getSampleStyleSheet()
    story = [Paragraph('IRAJEINSIGHT AI | FICTIONAL DEMO', styles['Heading3']),
             Paragraph(title, styles['Title']), Paragraph(period, styles['Heading2']),
             Paragraph('Snapshot cutoff (exclusive): '+iso(cutoff), styles['Normal']), Spacer(1,18),
             Paragraph('Metrics calculated from the synthetic source CSV records.', styles['Normal']), Spacer(1,12)]
    table = Table([['Metric','Value']]+[[k,f'{v:,}'] for k,v in zip(labels,values)], colWidths=[340,125], repeatRows=1)
    table.setStyle(TableStyle([('BACKGROUND',(0,0),(-1,0),colors.HexColor('#244b78')),('TEXTCOLOR',(0,0),(-1,0),colors.white),('FONTNAME',(0,0),(-1,0),'Helvetica-Bold'),('ALIGN',(1,1),(1,-1),'RIGHT'),('ROWBACKGROUNDS',(0,1),(-1,-1),[colors.white,colors.HexColor('#f0f3f7')]),('BOTTOMPADDING',(0,0),(-1,-1),9),('TOPPADDING',(0,0),(-1,-1),9),('LINEBELOW',(0,-1),(-1,-1),0.5,colors.grey)]))
    story.extend([table,Spacer(1,16),Paragraph('For prototype evaluation only. No real company or employee data.',styles['Normal'])])
    SimpleDocTemplate(str(path),pagesize=A4).build(story)

def make_xlsx(path, period, metrics, department_rows):
    wb=Workbook(); ws=wb.active; ws.title='Summary'
    ws.append(['Metric','Value']); ws.append(['Period',period]); ws.append(['Source','Fictional enterprise CSV snapshot'])
    for k,v in metrics.items(): ws.append([k,v])
    ds=wb.create_sheet('Department metrics'); ds.append(['Department','Login attempts','Successful logins','Unique successful employees','Failed logins','Access sessions','Security events','Critical security events'])
    for row in department_rows: ds.append(row)
    for sheet in wb:
        sheet.freeze_panes='A2'; sheet.auto_filter.ref=sheet.dimensions
        for cell in sheet[1]:
            cell.font=Font(bold=True,color='FFFFFF'); cell.fill=PatternFill('solid',fgColor='244B78')
        for col in sheet.columns:
            width=min(56,max(14,max(len(str(c.value or '')) for c in col)+3))
            sheet.column_dimensions[get_column_letter(col[0].column)].width=width
        for row in sheet.iter_rows(min_row=2):
            for cell in row:
                if isinstance(cell.value,int): cell.number_format='#,##0'
    wb.save(path)

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--output',default='datasets/demo_enterprise',type=Path)
    ap.add_argument('--as-of',default='2026-12-03T13:00:00+05:30',help='Exclusive snapshot cutoff, ISO timestamp with offset')
    ap.add_argument('--seed',default=2519,type=int)
    args=ap.parse_args()
    cutoff=datetime.fromisoformat(args.as_of)
    if cutoff.tzinfo is None: ap.error('--as-of requires a timezone offset, e.g. +05:30')
    cutoff=cutoff.astimezone(IST).replace(microsecond=0)
    # Previous five complete calendar months, plus the partial current month.
    month0=cutoff.year*12+cutoff.month-1
    months=[(m//12,m%12+1) for m in range(month0-5,month0)]
    start=datetime(*months[0],1,tzinfo=IST)
    out=args.output.resolve()
    if out.exists() and any(out.iterdir()): ap.error(f'Output is not empty: {out}. Use a new --output folder; no files overwritten.')
    for d in ['csv','json','reports/pdf','reports/excel','policies','text']:
        (out/d).mkdir(parents=True,exist_ok=True)
    rng=random.Random(args.seed)
    departments=[dict(department_id=i,name=n,location=['Mumbai','Pune','Bengaluru'][((i-1)//3)%3]) for i,n in enumerate(DEPTS,1)]
    employees=[]
    for i in range(1,1001):
        dep=(i-1)%10+1
        employees.append(dict(employee_id=i,name=f'{rng.choice(FIRST)} {rng.choice(LAST)}',email=f'emp{i:04d}@example.invalid',department_id=dep,designation=rng.choice(['Associate','Analyst','Engineer','Specialist','Manager','Lead']),status='Active' if i<=970 else 'Inactive'))
    resources=[dict(resource_id=i,name=f'{["Server","Database","Application","Network Device"][((i-1)//25)]}-{i:03d}',resource_type=['Server','Database','Application','Network Device'][((i-1)//25)],sensitivity='High' if i%5==0 else ('Medium' if i%3==0 else 'Low')) for i in range(1,101)]
    # Sample business hours heavily; retain nights/weekends for security scenarios.
    dates=[]; weights=[]; d=start.date()
    while d<=cutoff.date():
        daystart=datetime(d.year,d.month,d.day,tzinfo=IST)
        available=max(0,min(86400,int((cutoff-daystart).total_seconds())))
        if available:
            dates.append((daystart,available)); weights.append((1 if d.weekday()<5 else .23)*available/86400)
        d+=timedelta(days=1)
    chosen=rng.choices(dates,weights=weights,k=100000)
    raw=[]
    for day,available in chosen:
        if rng.random()<.82 and available>9*3600:
            sec=rng.randrange(9*3600,min(available,19*3600))
        else: sec=rng.randrange(available)
        t=day+timedelta(seconds=sec)
        eid=rng.randint(1,970)
        ok=rng.random()<.91
        # Avoid contradictory status: failed logins have no logout; open successes may be active.
        planned=t+timedelta(minutes=rng.randint(20,480)) if ok else None
        end=planned if planned is not None and planned<cutoff else None
        raw.append((t,eid,ok,end,rng.choice(['Windows','Linux','macOS','Mobile'])))
    raw.sort(key=lambda x:x[0])
    logs=[]; success=[]; failures=[]
    for i,(t,eid,ok,end,device) in enumerate(raw,1):
        row=dict(login_id=i,employee_id=eid,login_time=iso(t),logout_time=iso(end),status='Success' if ok else 'Failed',device=device)
        logs.append(row)
        (success if ok else failures).append((row,t,end))
    eligible=[x for x in success if (min(x[2] or cutoff,cutoff)-x[1]).total_seconds()>=120]
    access=[]
    for i,(l,t,end) in enumerate(rng.sample(eligible,25000),1):
        seconds=int((min(end or cutoff,cutoff)-t).total_seconds())
        offset=rng.randrange(0,seconds-60)
        st=t+timedelta(seconds=offset)
        duration=rng.randint(60,min(seconds-offset,7200))
        finish=st+timedelta(seconds=duration)
        active=finish>=cutoff
        access.append(dict(session_id=i,login_id=l['login_id'],employee_id=l['employee_id'],resource_id=rng.randint(1,100),start_time=iso(st),end_time=None if active else iso(finish),duration_seconds=duration,status='Active' if active else 'Completed'))
    events=[]
    def event(eid,loginid,sessionid,typ,sev,t):
        events.append(dict(event_id=len(events)+1,employee_id=eid,login_id=loginid,session_id=sessionid,event_type=typ,severity=sev,event_time=t))
    failed_count=min(5000,len(failures))
    for l,t,_ in rng.sample(failures,failed_count):
        event(l['employee_id'],l['login_id'],None,'Failed Login',rng.choice(['Low','Medium','High']),iso(t))
    for a in rng.sample(access,10000-failed_count):
        st=datetime.fromisoformat(a['start_time']); high=resources[a['resource_id']-1]['sensitivity']=='High'
        if high: typ='Sensitive Resource Access'; sev=rng.choice(['Medium','High','Critical'])
        elif st.hour<9 or st.hour>=18 or st.weekday()>=5: typ='After Hours Access'; sev=rng.choice(['Low','Medium','High'])
        else: typ='Access Review Required'; sev=rng.choice(['Low','Medium','High'])
        event(a['employee_id'],a['login_id'],a['session_id'],typ,sev,a['start_time'])
    tables={'departments':departments,'employees':employees,'resources':resources,'login_logs':logs,'access_sessions':access,'security_events':events}
    for name,rows in tables.items(): write_csv(out/'csv'/f'{name}.csv',rows)
    # Independent structural checks, before report generation.
    em={e['employee_id']:e for e in employees}; lm={l['login_id']:l for l in logs}; am={a['session_id']:a for a in access}
    assert len(em)==1000 and len(lm)==100000 and len(am)==25000 and len(events)==10000
    assert all(e['department_id'] in range(1,11) for e in employees)
    assert all(l['employee_id'] in em and start<=datetime.fromisoformat(l['login_time'])<cutoff for l in logs)
    assert all((l['status']=='Success' or l['logout_time'] is None) and (not l['logout_time'] or l['login_time']<l['logout_time']<iso(cutoff)) for l in logs)
    assert all(a['employee_id']==lm[a['login_id']]['employee_id'] and lm[a['login_id']]['status']=='Success' and 1<=a['resource_id']<=100 and lm[a['login_id']]['login_time']<=a['start_time']<iso(cutoff) and (not a['end_time'] or a['end_time']<= (lm[a['login_id']]['logout_time'] or iso(cutoff))) for a in access)
    assert all(e['employee_id']==lm[e['login_id']]['employee_id'] and (e['session_id'] is None or (am[e['session_id']]['login_id']==e['login_id'] and am[e['session_id']]['employee_id']==e['employee_id'])) and (e['event_type']!='Failed Login' or lm[e['login_id']]['status']=='Failed') for e in events)
    def summarize(lo,ac,ev):
        return {'Login attempts':len(lo),'Successful logins':sum(l['status']=='Success' for l in lo),'Unique successful employees':len({l['employee_id'] for l in lo if l['status']=='Success'}),'Failed logins':sum(l['status']=='Failed' for l in lo),'Access sessions':len(ac),'Security events':len(ev),'Critical security events':sum(e['severity']=='Critical' for e in ev)}
    manifest=[]
    def record(path,kind,title,period=None):
        manifest.append(dict(document_id=len(manifest)+1,path=path.relative_to(out).as_posix(),kind=kind,title=title,period=period,snapshot_cutoff=iso(cutoff)))
    monthly={}
    for y,m in months:
        period=f'{y:04d}-{m:02d}'
        lo=[l for l in logs if l['login_time'].startswith(period)]; ac=[a for a in access if a['start_time'].startswith(period)]; ev=[e for e in events if e['event_time'].startswith(period)]
        metrics=summarize(lo,ac,ev); monthly[period]=metrics
        groups=[defaultdict(list) for _ in range(3)]
        for rows,g in zip([lo,ac,ev],groups):
            for row in rows:g[em[row['employee_id']]['department_id']].append(row)
        department_rows=[[dep['name'],*summarize(*(g[dep['department_id']] for g in groups)).values()] for dep in departments]
        for suffix,title,keys in [('login_access','Monthly Login and Access Report',list(metrics)[:5]),('security','Monthly Security Event Report',list(metrics)[5:])]:
            p=out/'reports/pdf'/f'{period}_{suffix}.pdf'; make_pdf(p,title,period,cutoff,keys,[metrics[k] for k in keys]); record(p,'pdf',title,period)
        p=out/'reports/excel'/f'{period}_enterprise_metrics.xlsx'; make_xlsx(p,period,metrics,department_rows); record(p,'xlsx','Monthly Enterprise Metrics',period)
    policies={
      'access_control':('Access Control Policy',['Employees must use their assigned identities. Shared privileged credentials are prohibited.','Privileged access requires documented approval, a business justification and least-privilege permissions.','Access to high-sensitivity resources must be reviewed by the designated security team.']),
      'password_mfa':('Password and MFA Policy',['Multi-factor authentication is required for privileged access.','Do not share passwords or store them in reports, tickets or search prompts.','Suspected credential compromise must be reported to the security team immediately.']),
      'after_hours':('After-Hours Access Policy',['Standard business hours are 09:00 to 18:00 IST, Monday to Friday.','Access outside standard hours requires documented business justification and approval.','An after-hours event is not proof of misconduct; reviewers must check approval evidence. Approval records are not included in this demo dataset.']),
      'incident_response':('Incident Response Policy',['Critical events require immediate triage by the designated security team.','Preserve evidence and record investigation findings.','A security event is an observation, not proof of a confirmed incident.']),
      'data_governance':('Data Governance Policy',['Only authorized users may access employee and security records.','Use read-only analytics access and audit data retrieval.','Report answers must identify source, reporting period and data freshness. Do not disclose credentials.'])}
    for stem,(title,paragraphs) in policies.items():
        doc=Document(); doc.add_heading(title,0); doc.add_paragraph('IrajeInsight AI | Fictional demo policy | Version 1.0'); doc.add_heading('Policy requirements',1)
        for para in paragraphs: doc.add_paragraph(para,style='List Bullet')
        doc.add_paragraph('This is a simulated policy, not an official Iraje policy.'); p=out/'policies'/f'{stem}.docx'; doc.save(p); record(p,'docx',title)
    notes={
        'data_dictionary': 'Fictional enterprise dataset. All timestamps are ISO 8601 with IST offset +05:30. Snapshot cutoff is exclusive. Empty logout on a successful login means no recorded logout at cutoff. Failed login has no logout. Access duration is observed seconds. Login counts mean events unless explicitly described as distinct employees. Security events are not confirmed incidents. Employee names are not unique; use employee_id. Inactive employees have no generated login records. High sensitivity is a resource attribute, not proof of unauthorized access.',
        'reporting_rules': 'Reports cover five complete calendar months preceding the snapshot month. Period filtering uses the event start timestamp in IST. Current-month records are partial and available in CSV, not a completed monthly report. Unique employee counts across departments or months must be recomputed, not blindly summed across months. Top employee ranking requires a defined metric. Current sessions are successful login events without logout, or access sessions with status Active, depending on requested scope.',
        'source_limitations': 'This is entirely fictional data. Approval tickets, salaries, passwords, actual company records, and live system telemetry are not available. Do not infer approval or misconduct from access logs. No network or live system access was used. Historical report values apply only to their stated period and snapshot.'}
    for stem,body in notes.items():
        p=out/'text'/f'{stem}.txt'; p.write_text(body+'\n',encoding='utf-8'); record(p,'txt',stem.replace('_',' ').title())
    write_json(out/'json'/'document_catalog.json',manifest)
    today=cutoff.date().isoformat(); today_metrics=summarize([l for l in logs if l['login_time'].startswith(today)],[a for a in access if a['start_time'].startswith(today)],[e for e in events if e['event_time'].startswith(today)])
    checks={'synthetic':True,'seed':args.seed,'start_inclusive':iso(start),'snapshot_cutoff_exclusive':iso(cutoff),'row_counts':{k:len(v) for k,v in tables.items()},'full_snapshot':summarize(logs,access,events),'today_as_of_cutoff':today_metrics,'monthly':monthly,'integrity_checks':'passed','document_counts':dict(Counter(r['kind'] for r in manifest))}
    write_json(out/'json'/'validation_summary.json',checks)
    print(json.dumps(checks,indent=2)); print(f'\nGenerated dataset: {out}')

if __name__=='__main__': main()
