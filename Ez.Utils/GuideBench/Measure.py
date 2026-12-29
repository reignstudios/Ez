# Reads the transcripts of benchmark sessions (JSONL, one event on each line) and prints their numbers.
#
#   python Measure.py FOLDER [-answers] [-csv FILE]
#
# Every `*.jsonl` of the folder whose first message holds a question of Tasks.md is one session. Its arm is
# "guide" when the message allows `ez guide`, and "before" otherwise. For each session: model turns, tool calls,
# files read, characters of tool results, `ez guide` calls and how many were `Invalid Term`, tokens the model
# was sent and wrote, seconds, and the answer. Then the averages of each arm, and of each question.
import json, sys, os, glob, re, datetime

here = os.path.dirname(os.path.abspath(__file__))

def readTasks():
    tasks = []
    for line in open(os.path.join(here, 'Tasks.md'), encoding='utf-8'):
        m = re.match(r'^\| (\d+) \| (.+?) \| (.+?) \| (.+?) \|\s*$', line)
        if m: tasks.append({'number': int(m.group(1)), 'task': m.group(2), 'key': m.group(3), 'section': m.group(4)})
    return tasks

def textOf(content):
    if isinstance(content, str): return content
    parts = []
    if isinstance(content, list):
        for item in content:
            if isinstance(item, dict):
                if item.get('type') == 'text': parts.append(item.get('text', ''))
                elif item.get('type') == 'tool_result': parts.append(textOf(item.get('content')))
    return '\n'.join(parts)

def when(event):
    stamp = event.get('timestamp')
    if not stamp: return None
    try: return datetime.datetime.fromisoformat(stamp.replace('Z', '+00:00'))
    except ValueError: return None

def measure(path, tasks):
    m = {'turns': 0, 'calls': 0, 'files': set(), 'chars': 0, 'guides': 0, 'invalid': 0, 'in': 0, 'out': 0,
         'answer': '', 'prompt': None, 'kinds': {}}
    first = None
    last = None
    seen = set()
    guideCalls = set()
    for line in open(path, encoding='utf-8'):
        line = line.strip()
        if not line: continue
        try: event = json.loads(line)
        except ValueError: continue
        message = event.get('message')
        if not isinstance(message, dict): continue
        content = message.get('content')
        # The task is the first message that holds a question; a harness may write others before it.
        if event.get('type') == 'user' and m['prompt'] is None and 'Question: ' in textOf(content):
            m['prompt'] = textOf(content)
            first = when(event)
        if m['prompt'] is None: continue
        stamp = when(event)
        if stamp: last = stamp
        if event.get('type') == 'assistant':
            # One model turn may be written as several events with the same id.
            ident = message.get('id')
            if ident not in seen:
                seen.add(ident)
                m['turns'] += 1
                usage = message.get('usage') or {}
                m['in'] += usage.get('input_tokens', 0) + usage.get('cache_read_input_tokens', 0) + usage.get('cache_creation_input_tokens', 0)
                m['out'] += usage.get('output_tokens', 0)
            if isinstance(content, list):
                for item in content:
                    if not isinstance(item, dict) or item.get('type') != 'tool_use': continue
                    name = item.get('name', '?')
                    given = item.get('input') or {}
                    if name == 'SubagentHandback':
                        m['answer'] = str(given.get('message', '')).strip()
                        continue
                    m['calls'] += 1
                    m['kinds'][name] = m['kinds'].get(name, 0) + 1
                    if name == 'Read': m['files'].add(str(given.get('file_path', '')).lower().replace('\\', '/'))
                    command = str(given.get('command', ''))
                    if re.search(r'\bez(\.exe)? guide\b', command):
                        m['guides'] += 1
                        guideCalls.add(item.get('id'))
                for item in content:
                    if isinstance(item, dict) and item.get('type') == 'text' and item.get('text', '').strip() and not m['answer']:
                        m['answer'] = item['text'].strip()
        elif event.get('type') == 'user' and isinstance(content, list):
            for item in content:
                if isinstance(item, dict) and item.get('type') == 'tool_result':
                    result = textOf(item.get('content'))
                    if item.get('tool_use_id') in guideCalls and 'Invalid Term' in result: m['invalid'] += 1
                    m['chars'] += len(result)
    if m['prompt'] is None: return None
    m['task'] = None
    for task in tasks:
        if task['task'] in m['prompt']: m['task'] = task
    if m['task'] is None: return None
    m['arm'] = 'guide' if 'You may run `ez guide`' in m['prompt'] else 'before'
    m['seconds'] = (last - first).total_seconds() if first and last else 0
    m['files'] = len(m['files'])
    # The section the answer cites, against the key.
    cited = re.search(r'Section:\s*`?([\w./-]+\.md#[\w-]+)', m['answer'])
    m['cited'] = cited.group(1).split('/')[-1] if cited else ''
    m['sectionRight'] = m['cited'] != '' and m['cited'] in m['task']['section']
    return m

def average(rows, key):
    if not rows: return 0
    return sum(r[key] for r in rows) / len(rows)

folder = sys.argv[1]
showAnswers = '-answers' in sys.argv
csvPath = sys.argv[sys.argv.index('-csv') + 1] if '-csv' in sys.argv else None
tasks = readTasks()
rows = []
for path in sorted(glob.glob(os.path.join(folder, '*.jsonl'))):
    m = measure(path, tasks)
    if m: rows.append(m)
rows.sort(key=lambda r: (r['task']['number'], r['arm']))

columns = ['turns', 'calls', 'files', 'chars', 'guides', 'invalid', 'in', 'out', 'seconds']
if csvPath:
    with open(csvPath, 'w', encoding='utf-8', newline='\n') as f:
        f.write('question,arm,' + ','.join(columns) + ',cited,sectionRight\n')
        for r in rows:
            f.write(f"{r['task']['number']},{r['arm']}," + ','.join(str(round(r[c], 1)) for c in columns) + f",{r['cited']},{int(r['sectionRight'])}\n")

if showAnswers:
    for r in rows:
        answer = ' / '.join(x for x in r['answer'].split('\n') if x.strip())
        print(f"Q{r['task']['number']} {r['arm']} guide={r['guides']} inv={r['invalid']} :: {answer[:330]}")
    print()

print('question  arm     n  turns calls files  chars  guide inval   tokens-in  out   sec  section')
for task in tasks:
    for arm in ('before', 'guide'):
        part = [r for r in rows if r['task'] is task and r['arm'] == arm]
        if not part: continue
        print(f"Q{task['number']:<8} {arm:<7} {len(part)} {average(part,'turns'):6.1f} {average(part,'calls'):5.1f} {average(part,'files'):5.1f} {average(part,'chars'):7.0f} {average(part,'guides'):5.1f} {average(part,'invalid'):5.1f} {average(part,'in'):11.0f} {average(part,'out'):5.0f} {average(part,'seconds'):5.1f}  {sum(r['sectionRight'] for r in part)}/{len(part)}")
print()
for arm in ('before', 'guide'):
    part = [r for r in rows if r['arm'] == arm]
    if not part: continue
    print(f"ALL       {arm:<7} {len(part)} {average(part,'turns'):6.2f} {average(part,'calls'):5.2f} {average(part,'files'):5.2f} {average(part,'chars'):7.0f} {average(part,'guides'):5.2f} {average(part,'invalid'):5.2f} {average(part,'in'):11.0f} {average(part,'out'):5.0f} {average(part,'seconds'):5.1f}  {sum(r['sectionRight'] for r in part)}/{len(part)}")
