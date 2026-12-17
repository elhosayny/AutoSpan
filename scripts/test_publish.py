"""Offline checks for the inline publish steps (requires Bash and Python 3)."""

from email.message import Message
import io
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import textwrap
import unittest
from unittest.mock import patch
from urllib.error import HTTPError


WORKFLOW = (Path(__file__).resolve().parents[1] / '.github/workflows/publish.yml').read_text()
STEPS = WORKFLOW.split('\n      - ')[1:]
INDEX = 'https://api.nuget.org/v3-flatcontainer/autospan/index.json'


def script(step):
    return textwrap.dedent(step.split('run: |\n', 1)[1])


class PublishTests(unittest.TestCase):
    def validate(self, tag, ref_type='tag'):
        self.assertIn('id: version', STEPS[0])
        with TemporaryDirectory(dir=Path(__file__).parent) as directory:
            output = Path(directory) / 'output'
            output.touch()
            bash = Path('C:/Program Files/Git/bin/bash.exe') if os.name == 'nt' else 'bash'
            result = subprocess.run([bash, '-e', '-c', script(STEPS[0])], text=True,
                                    capture_output=True, check=False,
                                    env=dict(os.environ, GITHUB_REF_TYPE=ref_type,
                                             GITHUB_REF_NAME=tag, GITHUB_OUTPUT=output.as_posix()))
            return result, output.read_text().strip()

    def preflight(self, response, tag='v0.1.0-beta.7'):
        result, output = self.validate(tag)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(output, 'value=' + tag[1:])
        step = STEPS[1]
        self.assertIn('shell: python', step)
        self.assertIn('PACKAGE_VERSION: ${{ steps.version.outputs.value }}', step)
        with patch.dict(os.environ, PACKAGE_VERSION=output.split('=')[1]), \
             patch('urllib.request.urlopen') as fetch:
            if isinstance(response, Exception):
                fetch.side_effect = response
            else:
                fetch.return_value = io.BytesIO(response)
            try:
                exec(script(step), {})
            finally:
                fetch.assert_called_once()
                self.assertEqual(fetch.call_args.args, (INDEX,))
                self.assertGreater(fetch.call_args.kwargs['timeout'], 0)

    def test_existing_version_requires_new_dispatch(self):
        with self.assertRaises(SystemExit) as failure:
            self.preflight(b'{"versions":["0.1.0-beta.7","0.1.0-beta.10"]}')
        for phrase in ('v0.1.0-beta.7', 'already', 'new', 'Tags', 'Re-run jobs'):
            self.assertIn(phrase, str(failure.exception))

    def test_absent_version(self):
        self.preflight(b'{"versions":["0.1.0-beta.6"]}')

    def test_exact_match_not_prefix(self):
        self.preflight(b'{"versions":["0.1.0-beta.10"]}', 'v0.1.0-beta.1')

    def test_invalid_refs_stop_at_validation(self):
        for tag, kind in [('v0.1.0', 'branch'), ('v0.1.0-beta.01', 'tag'), ('main', 'tag')]:
            result, output = self.validate(tag, kind)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn('Select a release tag', result.stdout)
            self.assertEqual(output, '')

    def test_unreliable_index_requires_retry(self):
        for response in (HTTPError(INDEX, 503, 'Unavailable', Message(), None), TimeoutError(),
                         b'{', b'[]', b'{}', b'{"versions":null}', b'{"versions":"0.1.0"}',
                         b'{"versions":["00.1.0-beta.7"]}', b'{"versions":["0.1.0.0-beta.7"]}',
                         b'{"versions":["0.1.0-beta.07"]}',
                         b'{"versions":["0.1.0-beta.6"],"other":NaN}',
                         b'{"versions":["0.1.0-beta.7",42]}', b'{"versions":["bad"]}'):
            with self.subTest(response=response), self.assertRaisesRegex(SystemExit, 'retry'):
                self.preflight(response)

    def test_failure_gates_all_later_steps(self):
        self.assertTrue(STEPS[2].startswith('uses: actions/checkout@'))
        for marker in ('dotnet build', 'NuGet/login@', 'dotnet nuget push'):
            self.assertIn(marker, ''.join(STEPS[3:]))
        self.assertNotIn('continue-on-error:', WORKFLOW)
        self.assertNotIn('if:', WORKFLOW)
        self.assertNotIn('--skip-duplicate', WORKFLOW)


if __name__ == '__main__':
    unittest.main()
