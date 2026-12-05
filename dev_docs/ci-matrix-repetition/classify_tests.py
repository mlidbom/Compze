"""Classifies every test of the CI suite by which pluggable components it exercised, from the TRX files of the CI job
failure artifacts that fetch_ci_evidence.py downloads, and records each test's time in each job.

What a [PCT] case exercised is read from the logs captured into its TRX StdOut:
  persistence: it reserved a pool database (DbPool.Prepare, DbPool.PrepareAsync);
  transport:   a transport server started, or a tessaging connection or server connection ran.
A test is classified by the union over all its cases in all jobs. A test outside [PCT] and [PCTSerializer] can't reach the
pluggable components at all: TestEnv's components exist only inside the matrix's cases.

Usage: python -I classify_tests.py <evidence folder>   (writes classification.json into it)
"""
import collections, json, os, re, sys
import xml.etree.ElementTree as ET
from datetime import datetime

NS = '{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}'
SQL_LAYERS = {'SqliteMemory', 'Sqlite', 'PgSql', 'MySql', 'MsSql'}
DI_CONTAINERS = {'Microsoft', 'Autofac', 'DryIoc', 'LightInject'}
SERIALIZERS = {'SystemTextJson', 'Newtonsoft'}
TRANSPORTS = {'AspNetCore', 'NamedPipes', 'Tcp'}
PERSISTENCE_MARKERS = ('DbPool.Prepare',)
TRANSPORT_MARKERS = ('FramedConnectionServer.StartAsync', 'TessagingConnection', 'ServerConnection.', 'Transport server listening')


def timestamp(text):
    return datetime.fromisoformat(re.sub(r'(\.\d{6})\d+', r'\1', text)).timestamp()


def seconds(duration):
    hours, minutes, rest = duration.split(':')
    return int(hours) * 3600 + int(minutes) * 60 + float(rest)


def kind_of(parameters):
    if parameters is None:
        return 'plain'
    parts = parameters.split(':')
    if len(parts) == 4 and parts[0] in SQL_LAYERS and parts[1] in DI_CONTAINERS and parts[2] in SERIALIZERS and parts[3] in TRANSPORTS:
        return 'PCT'
    if parameters in SERIALIZERS:
        return 'PCTSerializer'
    return 'theory'


def read_trx(path):
    definitions, results, times = {}, [], None
    for _, element in ET.iterparse(path, events=('end',)):
        tag = element.tag[len(NS):] if element.tag.startswith(NS) else element.tag
        if tag == 'Times' and times is None:
            times = (element.get('start'), element.get('finish'))
        elif tag == 'UnitTestResult':
            output = element.find(f'{NS}Output/{NS}StdOut')
            text = output.text if output is not None and output.text else ''
            results.append({'test_id': element.get('testId'), 'name': element.get('testName'), 'duration': element.get('duration'),
                            'outcome': element.get('outcome'), 'had_output': bool(text),
                            'persistence': any(marker in text for marker in PERSISTENCE_MARKERS),
                            'transport': any(marker in text for marker in TRANSPORT_MARKERS)})
            element.clear()
        elif tag == 'UnitTest':
            method = element.find(NS + 'TestMethod')
            definitions[element.get('id')] = (os.path.basename(element.get('storage')).replace('.dll', ''), method.get('className'), method.get('name'))
            element.clear()
    return definitions, results, times


def main(evidence):
    tests = {}
    assembly_wall = collections.defaultdict(float)
    artifacts = os.path.join(evidence, 'artifacts')
    for job in sorted(os.listdir(artifacts)):
        for root, _, files in os.walk(os.path.join(artifacts, job)):
            for file in (f for f in files if f.endswith('.trx')):
                definitions, results, times = read_trx(os.path.join(root, file))
                assemblies = set()
                for result in results:
                    assembly, test_class, method = definitions[result['test_id']]
                    assemblies.add(assembly)
                    match = re.search(r'\(([^()]*)\)$', result['name'])
                    kind = kind_of(match.group(1) if match else None)
                    test = tests.setdefault(f'{assembly}|{test_class}.{method}', {
                        'assembly': assembly, 'kind': kind, 'persistence': False, 'transport': False, 'had_output': False,
                        'seconds_per_job': {}, 'outcomes': collections.Counter()})
                    if test['kind'] == 'plain' and kind != 'plain':
                        test['kind'] = kind
                    test['persistence'] |= result['persistence']
                    test['transport'] |= result['transport']
                    test['had_output'] |= result['had_output']
                    test['seconds_per_job'][job] = test['seconds_per_job'].get(job, 0.0) + (seconds(result['duration']) if result['duration'] else 0.0)
                    test['outcomes'][result['outcome']] += 1
                if times and times[0] and times[1] and assemblies:
                    assembly_wall[f"{job}|{';'.join(sorted(assemblies))}"] += timestamp(times[1]) - timestamp(times[0])
        print(job, file=sys.stderr)
    json.dump({'tests': tests, 'assembly_wall': assembly_wall}, open(os.path.join(evidence, 'classification.json'), 'w'))


if __name__ == '__main__':
    main(sys.argv[1])
