"""Collect dependency identities and the license files present in their NuGet archives."""
import json, os, re, zipfile, xml.etree.ElementTree as ET
from pathlib import Path
root=Path(__file__).resolve().parents[1]
assets=json.loads((root/'src/LedSlicer.Desktop/obj/project.assets.json').read_text(encoding='utf-8-sig'))
cache=Path(next(iter(assets['packageFolders'])))
out=root/'licenses/managed';out.mkdir(parents=True,exist_ok=True)
rows=[]
for identity,library in sorted(assets['libraries'].items()):
    if library['type']!='package':continue
    name,version=identity.rsplit('/',1)
    package=cache/library['path']
    nuspec=next(package.glob('*.nuspec'))
    node=ET.parse(nuspec).getroot()
    def field(key):
        value=node.find('.//{*}'+key)
        return value.text if value is not None else ''
    license_node=node.find('.//{*}license')
    repo=node.find('.//{*}repository')
    rows.append({'name':name,'version':version,'license':field('license'),'authors':field('authors'),'source':repo.get('url','') if repo is not None else ''})
    archive=next(package.glob('*.nupkg'))
    with zipfile.ZipFile(archive) as z:
        for item in z.namelist():
            if re.search(r'(^|/)(license|licence|copying|third.?party.?notices?|notice)(\.[^/]*)?$',item,re.I) and not item.endswith('/'):
                target=out/(re.sub(r'[^a-zA-Z0-9._-]','_',identity+'_'+item))
                target.write_bytes(z.read(item))
(root/'licenses/dependencies.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(f'Collected {len(rows)} managed dependency identities and bundled license files.')
