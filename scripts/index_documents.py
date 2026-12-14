"""Index only the fictional Phase 2 document catalog; never read secrets or CSV rows."""
import argparse, hashlib, json, re, urllib.request, urllib.error
from pathlib import Path
from pypdf import PdfReader
from docx import Document
from openpyxl import load_workbook
ROOT = Path(__file__).resolve().parents[1] / 'datasets' / 'demo_enterprise'
OUT = ROOT / 'json' / 'document_search_index.json'
BASE = 'http://127.0.0.1:9200'
INDEX = 'iraje-documents-v1'

def extract(path, kind):
    if kind == 'pdf':
        for i, page in enumerate(PdfReader(path).pages, 1):
            yield f'Page {i}', page.extract_text() or ''
    elif kind == 'docx':
        doc = Document(path)
        yield 'Policy text', '\n'.join(p.text for p in doc.paragraphs if p.text.strip())
    elif kind == 'xlsx':
        wb = load_workbook(path, read_only=True, data_only=True)
        try:
            for sheet in wb:
                yield f'Worksheet {sheet.title}', '\n'.join(' | '.join('' if v is None else str(v) for v in row) for row in sheet.values)
        finally: wb.close()
    elif kind == 'txt': yield 'Text', path.read_text(encoding='utf-8')
    else: raise ValueError(f'Unsupported kind {kind}')

def chunks(text):
    text = text.strip()
    while text:
        if len(text) <= 2400:
            yield text; break
        end = text.rfind('\n', 1200, 2400)
        if end < 0: end = 2400
        yield text[:end].strip()
        text = text[end:].lstrip()

def request(method, path, body=None, content_type='application/json'):
    data = body if isinstance(body, bytes) else json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(BASE+path, data=data, method=method, headers={'Content-Type':content_type})
    with urllib.request.urlopen(req, timeout=20) as response: return json.load(response)

def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--local-only',action='store_true'); args=ap.parse_args()
    catalog=json.loads((ROOT/'json/document_catalog.json').read_text(encoding='utf-8'))
    docs=[]; sections=[]; seen=set()
    for row in catalog:
        docid=int(row['document_id']); kind=row['kind']; path=(ROOT/row['path']).resolve()
        if docid in seen or not path.is_relative_to(ROOT.resolve()) or path.suffix.lower() != '.'+kind or not path.is_file(): raise ValueError('Invalid catalog entry')
        seen.add(docid)
        docs.append({'id':docid,'title':row['title'],'kind':kind,'period':row['period'],'path':row['path'],'sha256':hashlib.sha256(path.read_bytes()).hexdigest()})
        count=0
        for locator,text in extract(path,kind):
            for i,part in enumerate(chunks(text),1):
                count+=1
                sections.append({'key':f'{docid}-{count}','documentId':docid,'title':row['title'],'kind':kind,'period':row['period'],'locator':locator+(f' · part {i}' if i>1 else ''),'text':part})
        if not count: raise ValueError(f'No extractable text: {path.name}')
    revision=hashlib.sha256(json.dumps({'docs':docs,'chunks':sections},sort_keys=True).encode()).hexdigest()
    payload={'revision':revision,'documents':docs,'chunks':sections}
    OUT.parent.mkdir(exist_ok=True); tmp=OUT.with_suffix('.tmp'); tmp.write_text(json.dumps(payload,ensure_ascii=False),encoding='utf-8'); tmp.replace(OUT)
    print(f'LOCAL INDEX READY: {len(docs)} documents, {len(sections)} chunks')
    if args.local_only: return
    # Use a version-specific index name: no deletion of existing indices.
    name=INDEX+'-'+revision[:16]
    mapping={'settings':{'number_of_shards':1,'number_of_replicas':0},'mappings':{'properties':{'key':{'type':'keyword'},'documentId':{'type':'integer'},'title':{'type':'text'},'kind':{'type':'keyword'},'period':{'type':'keyword'},'locator':{'type':'text'},'text':{'type':'text'}}}}
    try:
        try: request('PUT','/'+name,mapping)
        except urllib.error.HTTPError as e:
            body=e.read().decode()
            if e.code!=400 or 'resource_already_exists_exception' not in body: raise
        bulk=''.join(json.dumps({'index':{'_id':s['key']}})+'\n'+json.dumps(s,ensure_ascii=False)+'\n' for s in sections)
        r=request('POST','/'+name+'/_bulk?refresh=true',bulk.encode(),'application/x-ndjson')
        if r.get('errors'): raise RuntimeError('Bulk indexing had errors')
        count=request('GET','/'+name+'/_count')['count']
        if count!=len(sections): raise RuntimeError('Unexpected index count')
        print(f'ELASTICSEARCH READY: {name}, {count} chunks')
    except Exception as exc:
        print(f'Elasticsearch indexing unavailable ({type(exc).__name__}); local index remains usable. Rerun after Docker is ready.')
        raise SystemExit(2)
if __name__=='__main__': main()
