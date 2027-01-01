"""Read-only serving checks; demo POSTs normalize without shared persistence. Never logs credentials."""
import json, subprocess, urllib.request, urllib.error, hashlib, re, http.cookiejar
from pathlib import Path
base = 'http://127.0.0.1:3002'
container = 'shalimar-crm-final'
manifest = json.loads(subprocess.check_output(['docker', 'exec', container, 'cat', '/app/wwwroot/dist/.vite/manifest.json']))
info = json.loads(subprocess.check_output(['docker', 'inspect', container]))[0]
client = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
checks = []
def get(path):
    with client.open(base + path) as response:
        body = response.read()
        checks.append({'path': path, 'status': response.status, 'contentType': response.headers.get('Content-Type'), 'bytes': len(body), 'sha256': hashlib.sha256(body).hexdigest()})
        assert response.status == 200
        return body
entry = manifest['Client/main.tsx']
get('/health')
html = get('/').decode()
assert '/dist/' + entry['file'] in html
page = json.loads(re.search(r'<script id="__SHALIMAR_PAGE__" type="application/json">(.*?)</script>', html, re.S).group(1))
for path in ['/contacts', '/companies', '/pipeline', '/tasks', '/reports', '/settings']:
    get(path)
for asset in [entry['file'], *entry['css'], *entry['assets']]:
    get('/dist/' + asset)
token = json.loads(get('/_shalimar/mutation-token'))
media = 'application/vnd.shalimar.mutation.v1+json'
original = page['props']['data']['contacts'][0]
valid = {**original, 'name': original['name'] + ' container check'}
mutations = []
for label, payload, csrf, status, kind in [
    ('typed-success', valid, True, 200, 'success'),
    ('invalid-enum', {**valid, 'status': 'NotAContactStatus'}, True, 422, 'validation'),
    ('missing-csrf', valid, False, 400, 'invalid')]:
    headers = {'Accept': media, 'Content-Type': media, 'X-Shalimar-Version': token['assetVersion']}
    if csrf:
        headers['X-Shalimar-CSRF'] = token['token']
    request = urllib.request.Request(base + '/demo/contacts', data=json.dumps(payload).encode(), headers=headers, method='POST')
    try:
        response = client.open(request)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        body = json.loads(response.read())
        assert response.status == status, (label, response.status, body)
        assert body['kind'] == kind, body
        assert response.headers.get('Content-Type').split(';')[0] == media
        assert 'no-store' in response.headers.get('Cache-Control', '')
        if label == 'typed-success':
            assert body['data']['name'] == valid['name']
        mutations.append({'case': label, 'status': response.status, 'cacheControl': response.headers.get('Cache-Control'), 'envelope': body})
fresh = get('/contacts').decode()
fresh_page = json.loads(re.search(r'<script id="__SHALIMAR_PAGE__" type="application/json">(.*?)</script>', fresh, re.S).group(1))
assert next(c for c in fresh_page['props']['data']['contacts'] if c['id'] == original['id']) == original
result = {'sourceCommit': subprocess.check_output(['git', 'rev-parse', 'HEAD']).decode().strip(), 'imageId': info['Image'], 'containerUser': info['Config']['User'], 'runtimeId': subprocess.check_output(['docker', 'exec', container, 'id']).decode().strip(), 'manifest': manifest, 'checks': checks, 'mutations': mutations, 'serverSeedUnchanged': True}
assert result['containerUser'] == '1654'
Path(__file__).with_name('container-storage-final.json').write_text(json.dumps(result, indent=2))
print(json.dumps({'imageId': result['imageId'], 'user': result['containerUser'], 'passedGetChecks': len(checks), 'mutationChecks': len(mutations), 'serverSeedUnchanged': True}))
