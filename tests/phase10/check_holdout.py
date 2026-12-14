"""Separate post-fix holdout questions; expected values from CSV, not AI."""
import collections,json,time
from benchmark import ROOT,read_table,run,read_json,DATA

def main():
    assert read_json(DATA/'json/validation_summary.json')['synthetic'] is True
    l,a,s,e=[read_table(n) for n in ('login_logs','access_sessions','security_events','employees')]
    cases=[]
    def add(q,v,src,kind='scalar'):
        cases.append(dict(id=f'H{len(cases)+1:02}',category='holdout',question=q,expected=v,source=src,kind=kind,mode='auto',previousQuestion=None))
    for month,word in [('2026-08','Aug'),('2026-10','Oct')]:
        add(f'{word} high security events',sum(x['event_time'].startswith(month) and x['severity']=='High' for x in s),'security_events')
        add(f'{word} access session count',sum(x['start_time'].startswith(month) for x in a),'access_sessions')
    for month,word in [('2026-07','July'),('2026-10','October')]:
        add(f'{word} successfull logins count',sum(x['login_time'].startswith(month) and x['status']=='Success' for x in l),'login_logs')
        add(f'{word} logns count',sum(x['login_time'].startswith(month) for x in l),'login_logs')
    for n,status in [(7,'Failed'),(13,'Success'),(37,'Failed')]:
        rows=collections.Counter(int(x['employee_id']) for x in l if x['status']==status and x['login_time'].startswith('2026-09'))
        add(f'Top {n} employee IDs by {"failed" if status=="Failed" else "successful"} login count in September 2026', [list(x) for x in sorted(rows.items(),key=lambda x:(-x[1],x[0]))[:n]],'login_logs','ordered_rows')
    add('inactve personnel count',sum(x['status']=='Inactive' for x in e),'employees')
    add('एकूण विभाग किती आहेत?',len(read_table('departments')),'departments')
    add('काल किती अयशस्वी लॉगिन झाले?',sum(x['login_time'].startswith('2026-12-02') and x['status']=='Failed' for x in l),'login_logs')
    add('How many access sessions occurred in 2024?','no_coverage',None,'status')
    out=[]
    for c in cases:
        row=run(c);out.append(row);print(row['id'],row['result'],row['question'],row['detail'],flush=True);time.sleep(.5)
    folder=ROOT/'tests/phase10/results';folder.mkdir(parents=True,exist_ok=True)
    (folder/'holdout.json').write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
    print(f'{sum(x["result"]=="PASS" for x in out)}/{len(out)} holdout checks passed')
if __name__=='__main__': main()
