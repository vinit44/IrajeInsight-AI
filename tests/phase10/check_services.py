"""Independent document integrity, request validation and bounded local load tests."""
import argparse, concurrent.futures, hashlib, json, math, pathlib, statistics, time
from benchmark import ROOT, DATA, BASE, read_json, request

def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--load',action='store_true'); ap.add_argument('--fallback',action='store_true'); args=ap.parse_args()
    folder=ROOT/'tests/phase10/results'; folder.mkdir(parents=True,exist_ok=True); checks=[]
    def check(name,fn):
        try: ok,detail=fn(); state='PASS' if ok else 'FAIL'
        except Exception as ex: state,detail='ERROR',type(ex).__name__
        checks.append({'check':name,'result':state,'detail':detail}); print(state,name,detail,flush=True)
    def get_search(q,mode='auto'):
        return request('/api/search',{'question':q,'mode':mode})
    code,ds=request('/api/data-sources'); assert code==200 and ds.get('synthetic') is True and ds.get('totalRecords')==136134,'Original synthetic snapshot required'
    code,inv=request('/api/documents'); assert code==200 and inv.get('count')==23,'Expected 23 indexed documents'
    if args.fallback:
        def fallback():
            code,r=get_search('Find the November access report PDF','documents'); docs=r.get('documents',[])
            ok=code==200 and r.get('engine')=='Local lexical fallback' and len(docs)==1 and docs[0].get('period')=='2026-11' and docs[0].get('kind')=='pdf' and 'Login and Access' in docs[0].get('title','')
            return ok,{'engine':r.get('engine'),'documents':docs}
        check('Exact November PDF with Elasticsearch stopped',fallback)
    elif args.load:
        def one(_):
            start=time.perf_counter()
            try:
                code,r=get_search('How many employees are there?'); ok=code==200 and r.get('status')=='success' and r.get('rows')==[[1000]] and r.get('planningMethod')=='business_rule' and r.get('ai') is None
            except Exception: ok=False
            return ok,(time.perf_counter()-start)*1000
        for n in [1,3,5]:
            start=time.perf_counter()
            with concurrent.futures.ThreadPoolExecutor(max_workers=n) as pool: rows=list(pool.map(one,range(30)))
            elapsed=time.perf_counter()-start; lat=sorted(t for _,t in rows); passed=sum(ok for ok,_ in rows)
            check(f'{n} concurrent workers / 30 headcount requests',lambda:(passed==30,{'passed':passed,'requests':30,'meanMs':round(statistics.mean(lat),2),'p95Ms':round(lat[math.ceil(.95*len(lat))-1],2),'requestsPerSecond':round(30/elapsed,2)}))
            time.sleep(2)
    else:
        manifest=read_json(DATA/'json/document_catalog.json'); byid={d['id']:d for d in inv['documents']}
        for d in manifest:
            def verify(d=d):
                p=DATA/d['path']; expected=hashlib.sha256(p.read_bytes()).hexdigest(); code,raw=request(f"/api/documents/{d['document_id']}/download",raw=True); actual=hashlib.sha256(raw).hexdigest() if code==200 else None
                return code==200 and actual==expected,{'http':code,'expectedSha256':expected,'actualSha256':actual}
            check('Download SHA-256 '+d['path'],verify)
            def preview(d=d):
                code,r=request(f"/api/documents/{d['document_id']}/preview"); evidence=r.get('evidence',[])
                return code==200 and r.get('document',{}).get('id')==d['document_id'] and bool(evidence) and all(x.get('locator') and x.get('text') for x in evidence),{'http':code,'chunks':len(evidence)}
            check('Preview '+d['path'],preview)
        def invalid(q,mode,expected):
            code,r=get_search(q,mode); return code==expected,{'http':code,'status':r.get('status')}
        check('Empty request rejected',lambda:invalid('','auto',400)); check('Unknown mode rejected',lambda:invalid('employee count','invalid',400)); check('Oversize question rejected',lambda:invalid('x'*2001,'auto',400))
        check('Unknown document rejected',lambda:(lambda v:(v[0]==404,v[0]))(request('/api/documents/999999/download',raw=True)))
        for mode in ['auto','precision','verified']:
            def rule(mode=mode):
                code,r=get_search('How many failed login attempts occurred in November 2026?',mode); return code==200 and r.get('rows')==[[1687]] and r.get('planningMethod')=='business_rule' and r.get('ai') is None,{'mode':mode,'rows':r.get('rows'),'planning':r.get('planningMethod')}
            check('Deterministic failed-login count '+mode,rule)
        def verified():
            code,r=get_search('How many resources are there?','verified'); status=r.get('status'); ok=code==200 and ((status=='success' and r.get('rows')==[[100]] and r.get('verification')=='plan_agreement') or (status in ['verification_disagreement','verification_unavailable'] and not r.get('rows')))
            return ok,{'status':status,'verification':r.get('verification'),'rows':r.get('rows'),'note':'Safe refusal is a safety pass, not a correct-answer pass.'}
        check('Verified mode safe outcome',verified)
        def catalog():
            code,r=request('/api/discovery'); return code==200 and len(r.get('datasets',[]))==6 and r.get('valueStatus')=='available' and r.get('documentStatus')=='available',{'http':code,'datasets':len(r.get('datasets',[])),'valueStatus':r.get('valueStatus'),'documentStatus':r.get('documentStatus')}
        check('Metadata catalog live',catalog)
    name='fallback' if args.fallback else 'load' if args.load else 'services'; (folder/f'{name}.json').write_text(json.dumps(checks,indent=2),encoding='utf-8'); print(f'{sum(c["result"]=="PASS" for c in checks)}/{len(checks)} checks passed. Saved {name}.json')
if __name__=='__main__':main()
