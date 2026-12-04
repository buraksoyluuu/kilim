"""Reddedilen inceleme gönderimini tekrar gönderir (yalnızca elle tetiklenir)."""
exec(open('Tools/asc_prepare.py').read().split("app = call('GET'")[0])
sid = 'eaae2b24-65cf-41fb-b2ce-0629ebeca31c'
r = call('GET', f'/v1/reviewSubmissions/{sid}')
print('önce', r['data']['attributes'] if r else None)
for it in pages(f'/v1/reviewSubmissions/{sid}/items'):
    print('  item', it['id'], it['attributes'])
r = S.patch(API + f'/v1/reviewSubmissions/{sid}', json={'data': {'type': 'reviewSubmissions', 'id': sid, 'attributes': {'submitted': True}}})
print('PATCH', r.status_code, r.text[:1500])
r = call('GET', f'/v1/reviewSubmissions/{sid}')
print('sonra', r['data']['attributes'] if r else None)
