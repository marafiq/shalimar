import datetime, hashlib, html, json, re, subprocess, tempfile
from pathlib import Path
BASE='https://shalimar-crm-marafiq.fly.dev'
DEST=Path(__file__).resolve().parent
def fetch(path, headers=()):
    with tempfile.TemporaryDirectory(dir=DEST) as tmp:
        body=Path(tmp)/'body'; head=Path(tmp)/'headers'
        args=['curl','--silent','--show-error','--location','--proto','=https','--proto-redir','=https','--max-time','45','--output',str(body),'--dump-header',str(head),'--write-out','%{http_code}\n%{url_effective}',BASE+path]
        for header in headers: args.extend(['--header',header])
        process=subprocess.run(args,capture_output=True,text=True,check=True)
        status,url=process.stdout.split('\n',1)
        fields={}
        for line in head.read_text().splitlines():
            if ':' in line:
                key,value=line.split(':',1); fields[key.lower()]=value.strip()
        assert url.startswith(BASE+'/'),url
        return int(status),fields,body.read_bytes()
result={'checkedAtUtc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'baseUrl':BASE,'transport':'curl default certificate verification; HTTPS only; no insecure options','routes':[],'assets':[]}
status,headers,body=fetch('/health'); assert status==200 and json.loads(body)=={'status':'ok','demo':True}
result['health']={'status':status,'body':json.loads(body)}
version=None;asset_paths=set();main=None
for route,component in [('/','dashboardProps'),('/contacts','contactsProps'),('/companies','companiesProps'),('/pipeline','pipelineProps'),('/tasks','tasksProps'),('/reports','reportsProps'),('/settings','settingsProps')]:
    status,headers,body=fetch(route); assert status==200 and headers['content-type'].startswith('text/html'),(route,status)
    text=body.decode(); bootstrap=json.loads(re.search(r'<script id="__SHALIMAR_PAGE__" type="application/json">(.*?)</script>',text,re.S).group(1))
    assert bootstrap['component']==component and bootstrap['url']==route and bootstrap['protocol']==1 and bootstrap['kind']=='page'
    assert bootstrap['context']['isDemo'] is True
    version=version or bootstrap['assetVersion']; assert bootstrap['assetVersion']==version
    for asset in re.findall(r'(?:src|href)="(/dist/assets/[^\"]+)"',text):
        asset_paths.add(asset)
        if asset.endswith('.js'): main=asset
    js,jh,jb=fetch(route,['Accept: application/vnd.shalimar.page.v1+json','X-Shalimar-Version: '+version])
    page=json.loads(jb);assert js==200 and jh['content-type'].startswith('application/vnd.shalimar.page.v1+json')
    assert page['component']==component and page['url']==route and page['assetVersion']==version and page['protocol']==1
    assert 'accept' in jh.get('vary','').lower() and 'x-shalimar-version' in jh.get('vary','').lower()
    result['routes'].append({'path':route,'htmlStatus':status,'component':component,'title':html.unescape(re.search(r'<title>(.*?)</title>',text).group(1)),'jsonStatus':js,'jsonContentType':jh['content-type'],'vary':jh.get('vary'),'cacheControl':jh.get('cache-control')})
assert main
status,headers,body=fetch(main); assert status==200
for name in ['Reports','Contacts','Pipeline']:
    chunks=set(re.findall(name+r'-[A-Za-z0-9_-]+\.js',body.decode()))
    assert len(chunks)==1,(name,chunks)
    asset_paths.update('/dist/assets/'+chunk for chunk in chunks)
for asset in sorted(asset_paths):
    status,headers,body=fetch(asset); assert status==200
    assert re.search(r'-[A-Za-z0-9_-]+\.(?:css|js)$',asset)
    assert 'javascript' in headers['content-type'] if asset.endswith('.js') else 'text/css' in headers['content-type']
    result['assets'].append({'path':asset,'status':status,'contentType':headers['content-type'],'bytes':len(body),'sha256':hashlib.sha256(body).hexdigest(),'cacheControl':headers.get('cache-control')})
status,headers,body=fetch('/independent-delivery-check-missing'); assert status==404 and b'Page not found' in body
result['notFound']={'status':status,'message':'Page not found'}
result['assetVersion']=version;result['verdict']='PASS'
(DEST/'public-delivery.json').write_text(json.dumps(result,indent=2)+'\n')
print(json.dumps({'verdict':'PASS','htmlRoutes':len(result['routes']),'jsonRoutes':len(result['routes']),'hashedAssets':len(result['assets']),'health':result['health'],'notFound':result['notFound']},indent=2))
