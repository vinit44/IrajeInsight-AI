"""Compare complete benchmark runs without rewriting original measurements."""
import argparse,json,pathlib
from benchmark import ROOT,summary,read_json

def load(name):
    if not name.replace('-','').replace('_','').isalnum(): raise ValueError('Invalid run name')
    folder=ROOT/'tests/phase10/results'/name
    manifest=read_json(folder/'cases.json')
    latest={}
    for line in (folder/'results.jsonl').read_text(encoding='utf-8-sig').splitlines():
        if line.strip():
            row=json.loads(line);latest[row['id']]=row
    expected={x['id'] for x in manifest['cases']}
    if set(latest)!=expected: raise ValueError(f'{name}: {len(latest)}/{len(expected)} results; finish full run first')
    return manifest,latest

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--before',default='baseline');p.add_argument('--after',default='optimized');a=p.parse_args()
    m,b=load(a.before);n,c=load(a.after)
    if m!=n: raise ValueError('Cannot compare different benchmark manifests or snapshots')
    fixed=[k for k in sorted(b) if b[k]['result']!='PASS' and c[k]['result']=='PASS']
    regressions=[k for k in sorted(b) if b[k]['result']=='PASS' and c[k]['result']!='PASS']
    still=[k for k in sorted(c) if c[k]['result']!='PASS']
    out={'before':summary(list(b.values())),'after':summary(list(c.values())),'resolved':fixed,'regressions':regressions,'remainingFailures':still}
    out['passRateChangePercentagePoints']=round(out['after']['overall']['passRate']-out['before']['overall']['passRate'],2)
    path=ROOT/'tests/phase10/results'/a.after/'comparison.json';path.write_text(json.dumps(out,indent=2),encoding='utf-8');print(json.dumps(out,indent=2));print('Saved',path)
if __name__=='__main__': main()
