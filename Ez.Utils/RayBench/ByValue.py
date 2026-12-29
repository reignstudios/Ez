# Experiment only: rewrites generated C so the receiver of small struct methods is passed by value.
import re, sys, glob, os
d = sys.argv[1]
files = sorted(glob.glob(os.path.join(d, '*.c')))
src = {f: open(f).read() for f in files}
TYPES = r'(?:EzMath[VN][234]D_CFloat|BenchmarkColor)'
defre = re.compile(r'^((?:EZ_INLINE_\w+ |static inline )?(?!void)[\w ]+?\**\s*)(' + TYPES + r'_me_\w+)\((struct ' + TYPES + r')\* me([,)])', re.M)
# 1. pick functions: non-void methods of the small types; a non-operator must not write `me`.
names = set()
skipped = set()
for f, s in src.items():
    for m in defre.finditer(s):
        name = m.group(2)
        end = s.find('\n', m.end())
        line = s[m.start():end]
        if line.rstrip().endswith('{'):
            body = s[end:s.find('\n}\n', end)]
            isOperator = '_me__' in name
            if not isOperator and re.search(r'me->\w+\s*(=[^=]|[-+*/]=)|\(\*me\)\s*=[^=]', body):
                skipped.add(name); continue
            names.add(name)
names -= skipped
callre = re.compile(r'\b(' + '|'.join(sorted(map(re.escape, names), key=len, reverse=True)) + r')\(')
out = {}
for f, s in src.items():
    res = []; pos = 0; inside = False
    lines = s.split('\n')
    new = []
    for line in lines:
        m = defre.match(line)
        isDef = False
        if m and m.group(2) in names:
            line = line[:m.start(3)] + m.group(3) + ' me' + line[m.end(3) + len('* me'):]
            isDef = True
            if line.rstrip().endswith('{'): inside = True
        elif inside and line == '}':
            inside = False
        if inside and not isDef:
            line = line.replace('(*me)', 'me').replace('me->', 'me.')
        # calls
        def fix(mm, line=line):
            return mm.group(0)
        i = 0; buf = ''
        start = len(m.group(1)) + len(m.group(2)) + 1 if isDef else 0
        buf = line[:start]; i = start
        while True:
            mm = callre.search(line, i)
            if not mm: buf += line[i:]; break
            buf += line[i:mm.end()]
            j = mm.end()
            if line.startswith('&', j): j += 1
            elif inside and re.match(r'me\s*[,)]', line[j:]): pass
            else: buf += '*'
            i = j
        new.append(buf)
    out[f] = '\n'.join(new)
for f, s in out.items(): open(f, 'w').write(s)
print(len(names), 'functions by value;', len(skipped), 'left:', sorted(skipped))
