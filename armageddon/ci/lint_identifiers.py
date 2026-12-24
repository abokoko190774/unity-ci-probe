#!/usr/bin/env python3
"""Guard against the defect that has cost two build cycles: code referring to an
identifier that is not declared in the scope where it is used (the WEAPON_FIT
`k` failure, where k existed only in a different method).

Not a compiler. It does scope-aware checks for the shape that broke: a bare
identifier used with .ToString() that is declared in a different method.
"""
import re, sys, pathlib

DECL = re.compile(r'\b(?:float|int|double|bool|string|var|Vector2|Vector3|Vector4|Color|Bounds|Quaternion|Transform|GameObject|Material|Renderer|Camera|Light|AudioClip|AudioSource|RectTransform|Text|Image|List<[^>]+>|Dictionary<[^>]+>)\s+([A-Za-z_]\w*)\b')
USE = re.compile(r'(?<![\w.])([A-Za-z_]\w*)\.ToString\(')
SKIP = {'this','base','Mathf','Time','Screen','Application','PlayerPrefs','Object','Debug','System','Path','Directory'}

def methods(src):
    """(start,end) char ranges of method bodies, by brace matching."""
    out=[]
    for m in re.finditer(r'\n\s{4}[^\n;]*\([^;\n]*\)\s*\n?\s*\{', src):
        i=src.find('{', m.end()-1)
        if i<0: continue
        depth=0
        for j in range(i,len(src)):
            if src[j]=='{': depth+=1
            elif src[j]=='}':
                depth-=1
                if depth==0:
                    out.append((i,j)); break
    return out

def check(path):
    src=path.read_text()
    ms=methods(src)
    # fields: declarations outside any method body
    fields=set()
    covered=[False]*len(src)
    for a,b in ms:
        for k in range(a,b+1): covered[k]=True
    for m in DECL.finditer(src):
        if not covered[m.start()]:
            fields.add(m.group(1))
    bad=[]
    for u in USE.finditer(src):
        name=u.group(1)
        if name in SKIP or name in fields: continue
        scope=None
        for a,b in ms:
            if a<=u.start()<=b: scope=(a,b); break
        if scope is None: continue
        body=src[scope[0]:scope[1]+1]
        local=set(DECL.findall(body))
        for pm in re.finditer(r'\(([^)]*)\)', src[max(0,scope[0]-400):scope[0]]):
            for part in pm.group(1).split(','):
                bits=part.strip().split()
                if len(bits)>=2: local.add(bits[-1].lstrip('&'))
        for fm in re.finditer(r'foreach\s*\(\s*[^)]*?\b([A-Za-z_]\w*)\s+in\b', body):
            local.add(fm.group(1))
        if name not in local:
            bad.append(name)
    return sorted(set(bad))

fail=0
for p in sorted(pathlib.Path('.').rglob('*.cs')):
    bad=check(p)
    if bad:
        print(f"{p}: used but not declared in scope -> {', '.join(bad)}")
        fail=1
if not fail: print("LINT_OK no out-of-scope identifier in .ToString()")
sys.exit(fail)
