"""Downloads what the measurement of CI's repeated tests reads, with the gh CLI, into a folder of its own:

- the jobs and the logs of a green CI run: each job's phases (setup, build, tests) come from its log's timestamps;
- for each test job configuration, the newest of its failure artifacts (dumps-<OS>-<persistence>-<serializer>-<transport>):
  CI uploads a job's TestResults folder only when the job fails, and its TRX files are the only record of each test's
  duration and captured output.

Usage: python -I fetch_ci_evidence.py <green run id> <output folder>
"""
import io, json, os, subprocess, sys, zipfile

REPOSITORY = 'mlidbom/Compze'


def gh_api(path, binary=False):
    return subprocess.run(['gh', 'api', '--allow-escape-sequences', path], check=True, capture_output=True).stdout if binary else \
           json.loads(subprocess.run(['gh', 'api', path], check=True, capture_output=True, text=True, encoding='utf-8').stdout)


def unzip(content, folder):
    os.makedirs(folder, exist_ok=True)
    zipfile.ZipFile(io.BytesIO(content)).extractall(folder)


def main(green_run, output):
    os.makedirs(output, exist_ok=True)
    json.dump(gh_api(f'repos/{REPOSITORY}/actions/runs/{green_run}/jobs?per_page=100'), open(os.path.join(output, 'green-run-jobs.json'), 'w'))
    unzip(gh_api(f'repos/{REPOSITORY}/actions/runs/{green_run}/logs', binary=True), os.path.join(output, 'green-run-logs'))

    newest = {}
    for page in range(1, 11):
        artifacts = gh_api(f'repos/{REPOSITORY}/actions/artifacts?per_page=100&page={page}')['artifacts']
        if not artifacts:
            break
        for artifact in artifacts:
            name = artifact['name']
            if artifact['expired'] or not (name.startswith('dumps-Linux-') or name.startswith('dumps-Windows-')):
                continue
            if name not in newest or artifact['created_at'] > newest[name]['created_at']:
                newest[name] = artifact
    for name, artifact in sorted(newest.items()):
        print(f"{name}: artifact {artifact['id']} of run {artifact['workflow_run']['id']}, {artifact['created_at']}", file=sys.stderr)
        unzip(gh_api(f"repos/{REPOSITORY}/actions/artifacts/{artifact['id']}/zip", binary=True), os.path.join(output, 'artifacts', name))
    json.dump({name: {'artifact': a['id'], 'run': a['workflow_run']['id'], 'created_at': a['created_at']} for name, a in newest.items()},
              open(os.path.join(output, 'artifacts.json'), 'w'), indent=1)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
