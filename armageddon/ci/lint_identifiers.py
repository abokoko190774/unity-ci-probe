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

DECL2 = DECL  # same declaration shape, reused for the shadowing rule

def blank_strings(s):
    return re.sub(r'"(?:[^"\\]|\\.)*"', lambda m: '"' + ' ' * (len(m.group(0)) - 2) + '"', s)

def shadow_issues(src):
    """Names declared while an enclosing scope already has that name. This is
    the CS0136 class - a loop counter named like the parameter it sits inside.
    Tracks scope lifetimes with a stack, so sibling scopes with the same name
    are correctly allowed."""
    out = []
    for a, b in methods(src):
        body = blank_strings(src[a:b+1])
        sig = src[max(0, a - 400):a]
        params = set()
        op = sig.rfind('(')
        if op >= 0:
            for part in sig[op:].split(','):
                bits = part.replace('(', ' ').replace(')', ' ').strip().split()
                if len(bits) >= 2:
                    params.add(bits[-1].lstrip('&'))
        items = [(m.start(), 'brace', m.group(0)) for m in re.finditer(r'[{}]', body)]
        items += [(m.start(), 'decl', m.group(1)) for m in DECL2.finditer(body)]
        items.sort()
        stack = [set(params)]
        for pos, kind, val in items:
            if kind == 'brace':
                if val == '{':
                    stack.append(set())
                elif len(stack) > 1:
                    stack.pop()
                continue
            name = val
            if any(name in sc for sc in stack):
                out.append(f"{name} shadows an enclosing name")
            # A for/foreach variable whose body has no braces would otherwise
            # be registered in the enclosing scope and leak into later code.
            prefix = body[max(0, pos - 40):pos]
            if 'for (' not in prefix and 'foreach (' not in prefix:
                stack[-1].add(name)
    return sorted(set(out))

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
    return sorted(set(bad)), shadow_issues(src)

fail=0
for p in sorted(pathlib.Path('.').rglob('*.cs')):
    bad, shadow = check(p)
    if bad:
        print(f"{p}: used but not declared in scope -> {', '.join(bad)}")
        fail=1
    if shadow:
        print(f"{p}: shadowing -> {', '.join(shadow)}")
        fail=1
if not fail: print("LINT_OK no out-of-scope identifier, no shadowing")
sys.exit(fail)
