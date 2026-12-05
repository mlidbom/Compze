"""Reports how much of a full CI run repeats the same tests, from what fetch_ci_evidence.py and classify_tests.py wrote:

1. the green run's runner time, split by phase from each job's log;
2. the test time of the 24 jobs by the class of tests it went to: which pluggable components the tests exercise;
3. how much of each class repeats a case with the same values of every component the test exercises;
4. each job's estimated time if it ran only the cases no other job runs (the proposal in README.md).

Usage: python -I report.py <evidence folder>
"""
import collections, json, os, re, sys
from datetime import datetime

CLASSES = ['no component', 'serializer only', 'DI container/serializer only', 'transport, no persistence',
           'persistence, no transport', 'persistence and transport']

# The share of today's cases of a test that are distinct in the components it exercises: (Linux, Windows).
# Linux has 18 jobs of 4 DI containers each: 5 persistence layers x 3 transports with System.Text.Json, and SqliteMemory x 3
# transports with Newtonsoft. Windows has 6: SqliteMemory and Sqlite x 3 transports, System.Text.Json.
DISTINCT_SHARE = {
    'no component': (1 / 18, 1 / 6),                    # once for each operating system
    'serializer only': (1 / 18, 1 / 6),                 # [PCTSerializer] runs both serializers in each job
    'DI container/serializer only': (8 / 72, 4 / 24),   # 4 DI x 2 serializers; Windows 4 DI x 1
    'transport, no persistence': (24 / 72, 12 / 24),    # 4 DI x 2 serializers x 3 transports; Windows 4 x 3
    'persistence, no transport': (24 / 72, 8 / 24),     # 4 DI x (5 layers + SqliteMemory with Newtonsoft); Windows 4 x 2
    'persistence and transport': (1.0, 1.0),
}
SECONDS_TO_START_A_TEST_ASSEMBLY = 2.0  # measured: the test step's time outside the assemblies' reported durations / their number


def class_of(test):
    if test['kind'] in ('plain', 'theory'): return 'no component'
    if test['kind'] == 'PCTSerializer': return 'serializer only'
    if test['persistence'] and test['transport']: return 'persistence and transport'
    if test['persistence']: return 'persistence, no transport'
    if test['transport']: return 'transport, no persistence'
    return 'DI container/serializer only'


def job_configuration(name):
    """'dumps-Linux-PgSql-SystemTextJson-Tcp' or 'Test (PgSqlevery DI containerSystemTextJsonTcp)' -> (os, layer, serializer, transport)"""
    if name.startswith('dumps-'):
        return tuple(name.split('-')[1:5])
    match = re.match(r'(Windows )?Test \((\w+?)every DI container(\w+?)(AspNetCore|NamedPipes|Tcp)\)', name)
    return ('Windows' if match.group(1) else 'Linux', match.group(2), match.group(3), match.group(4))


def runs_in_lean_matrix(configuration, test_class):
    """Whether a job of the proposal runs a test's cases: each test runs on the matrix's first value of every component it
    doesn't exercise. The first values: SqliteMemory, AspNetCore; the Linux Release job (SqliteMemory, Newtonsoft,
    AspNetCore) and Windows' SqliteMemory, AspNetCore job run the tests that use no component."""
    os_, layer, serializer, transport = configuration
    primary = layer == 'SqliteMemory' and transport == 'AspNetCore' and (os_ == 'Windows' or serializer == 'Newtonsoft')
    return {'no component': primary, 'serializer only': primary,
            'DI container/serializer only': layer == 'SqliteMemory' and transport == 'AspNetCore',
            'transport, no persistence': layer == 'SqliteMemory',
            'persistence, no transport': transport == 'AspNetCore',
            'persistence and transport': True}[test_class]


def log_timestamp(line):
    match = re.match(r'(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{6})\d*Z', line)
    return datetime.fromisoformat(match.group(1)).timestamp() if match else None


def green_run_phases(folder):
    phases = {}
    for file in sorted(os.listdir(folder)):
        if not file.endswith('.txt') or 'Test (' not in file:
            continue
        lines = open(os.path.join(folder, file), encoding='utf-8', errors='replace').read().splitlines()
        times = [t for t in map(log_timestamp, lines) if t]
        marks, assembly_seconds, assemblies = {}, 0.0, 0
        for line in lines:
            if '##[group]Run dotnet build' in line: marks['build'] = log_timestamp(line)
            elif '##[group]Run # The PostgreSQL, MySQL' in line: marks['tests'] = log_timestamp(line)
            elif '===== The slowest tests of the run' in line: marks['after'] = log_timestamp(line)
            elif ('Passed!' in line or 'Failed!' in line) and 'Duration: ' in line:
                assemblies += 1
                for value, unit in re.findall(r'(\d+) (ms|s|m)\b', line.split('Duration: ')[1].split(' - ')[0]):
                    assembly_seconds += int(value) * {'m': 60, 's': 1, 'ms': 0.001}[unit]
        phases[job_configuration(re.sub(r'^\d+_', '', file[:-4]))] = {
            'total': times[-1] - times[0], 'setup': marks['build'] - times[0], 'build': marks['tests'] - marks['build'],
            'test step': marks['after'] - marks['tests'], 'in test assemblies': assembly_seconds,
            'after': times[-1] - marks['after'], 'assemblies': assemblies}
    return phases


def main(evidence):
    phases = green_run_phases(os.path.join(evidence, 'green-run-logs'))
    print('1. The green run: runner minutes by phase')
    for phase in ('total', 'setup', 'build', 'test step', 'in test assemblies', 'after'):
        print(f'   {phase:20} {sum(p[phase] for p in phases.values()) / 60:6.0f} min')
    print(f"   between test assemblies {sum(p['test step'] - p['in test assemblies'] for p in phases.values()) / 60:3.0f} min\n")

    data = json.load(open(os.path.join(evidence, 'classification.json')))
    tests = data['tests']
    summed = collections.defaultdict(lambda: collections.defaultdict(float))  # (job, assembly) -> class -> summed test seconds
    assemblies_with_matrix_tests = set()
    for test in tests.values():
        if test['kind'] in ('PCT', 'PCTSerializer'): assemblies_with_matrix_tests.add(test['assembly'])
        for job, seconds in test['seconds_per_job'].items():
            summed[(job, test['assembly'])][class_of(test)] += seconds
    wall = collections.defaultdict(float)  # (job, assembly) -> seconds from the TRX's start to its finish
    for key, seconds in data['assembly_wall'].items():
        job, assemblies = key.split('|', 1)
        for assembly in assemblies.split(';'):
            wall[(job, assembly)] += seconds / len(assemblies.split(';'))
    # A job's test time per class: each assembly's wall time shared out by its classes' summed test durations, since an
    # assembly's tests run in parallel.
    per_job = collections.defaultdict(lambda: collections.defaultdict(float))
    for (job, assembly), seconds in wall.items():
        total = sum(summed[(job, assembly)].values())
        for test_class, class_seconds in summed[(job, assembly)].items():
            per_job[job][test_class] += seconds * class_seconds / total if total else 0

    print('2./3. Test time of the 24 jobs by class, and what repeats a case with the same values of what the test exercises')
    print(f"   {'class':30} {'tests':>6} {'Linux':>7} {'Windows':>8} {'share':>6} {'distinct':>9} {'repeated':>9}")
    counts = collections.Counter(class_of(t) for t in tests.values())
    grand_total = sum(sum(v.values()) for v in per_job.values())
    totals = collections.Counter()
    for test_class in CLASSES:
        linux = sum(v[test_class] for job, v in per_job.items() if '-Linux-' in job)
        windows = sum(v[test_class] for job, v in per_job.items() if '-Windows-' in job)
        distinct = linux * DISTINCT_SHARE[test_class][0] + windows * DISTINCT_SHARE[test_class][1]
        totals['all'] += linux + windows; totals['distinct'] += distinct
        print(f'   {test_class:30} {counts[test_class]:6} {linux / 60:5.0f}m {windows / 60:6.0f}m {(linux + windows) / grand_total:6.0%} '
              f'{distinct / 60:7.0f}m {(linux + windows - distinct) / 60:7.0f}m')
    print(f"   {'all':30} {sum(counts.values()):6} {totals['all'] / 60:14.0f}m {'':6} {totals['distinct'] / 60:7.0f}m "
          f"{(totals['all'] - totals['distinct']) / 60:7.0f}m ({1 - totals['distinct'] / totals['all']:.0%})\n")

    print('4. Each job today (green run) and estimated with only the cases no other job runs')
    all_assemblies = {assembly for _, assembly in wall}
    totals = collections.Counter()
    for job in sorted(per_job):
        configuration = job_configuration(job)
        share_kept = sum(s for c, s in per_job[job].items() if runs_in_lean_matrix(configuration, c)) / sum(per_job[job].values())
        green = phases[configuration]
        starts_saved = 0 if runs_in_lean_matrix(configuration, 'no component') else \
            len(all_assemblies - assemblies_with_matrix_tests) * SECONDS_TO_START_A_TEST_ASSEMBLY
        lean = green['total'] - green['in test assemblies'] * (1 - share_kept) - starts_saved
        totals['today'] += green['total']; totals['lean'] += lean
        totals['longest today'] = max(totals['longest today'], green['total']); totals['longest lean'] = max(totals['longest lean'], lean)
        print(f"   {':'.join(configuration):38} {green['total'] / 60:5.1f} -> {lean / 60:5.1f} min  (keeps {share_kept:4.0%} of its test time)")
    print(f"   runner minutes {totals['today'] / 60:.0f} -> {totals['lean'] / 60:.0f} ({1 - totals['lean'] / totals['today']:.0%} less); "
          f"longest job {totals['longest today'] / 60:.1f} -> {totals['longest lean'] / 60:.1f} min")


if __name__ == '__main__':
    main(sys.argv[1])
