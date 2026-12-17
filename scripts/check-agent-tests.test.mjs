import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';
import test from 'node:test';

const hook = fileURLToPath(new URL('./check-agent-tests.mjs', import.meta.url));
const smokePath = 'tests/AutoSpan.PackageSmoke/Program.cs';
const testPath = 'tests/AutoSpan.Tests/ExampleTests.cs';

const oldTest = [
    'public class ExampleTests',
    '{',
    '    [Fact]',
    '    public void OldTest()',
    '    {',
    '        Assert.Equal(1, Example.Value());',
    '    }',
    '}'
].join('\n');

const smokeProgram = [
    'class Program',
    '{',
    '    private static async Task<int> Main()',
    '    {',
    '        // Arrange',
    '        var consumer = new Example();',
    '        // Act',
    '        var result = await consumer.Run();',
    '        // Assert',
    '        Assert.NotNull(result);',
    '        return 0;',
    '    }',
    '}'
].join('\n');

const organizedTest = [
    '    [Theory]',
    '    [InlineData(2)]',
    '    public void NewTest(int expected)',
    '    {',
    '        // Arrange',
    '        var service = new Example();',
    '        // Act',
    '        var actual = service.Value();',
    '        // Assert',
    '        Assert.Equal(expected, actual);',
    '    }',
    ''
].join('\n');

function fixture(t) {
    const root = mkdtempSync(join(tmpdir(), 'autospan-test-hook-'));
    t.after(() => rmSync(root, { recursive: true, force: true }));
    const git = (...args) => execFileSync('git', args, { cwd: root, encoding: 'utf8' }).trim();
    const write = (p, value) => {
        const f = join(root, p);
        mkdirSync(dirname(f), { recursive: true });
        writeFileSync(f, value);
    };
    git('init', '-q');
    git('config', 'user.name', 'AutoSpan fixture');
    git('config', 'user.email', 'fixture@example.invalid');
    write('src/Example.cs', 'class Example { }');
    write(testPath, oldTest);
    git('add', '.');
    git('commit', '-qm', 'Baseline');
    git('update-ref', 'refs/remotes/origin/main', 'HEAD');

    return {
        git,
        root,
        write,
        remove: p => rmSync(join(root, p)),
        productionChange: () => write('src/Example.cs', 'class Example { int Value() => 2; }'),
        appendTest: value => write(testPath, oldTest.slice(0, -1) + '\n' + value + '}'),
        run: (active = false, subdir = '', nodeArgs = []) => JSON.parse(execFileSync(process.execPath, [...nodeArgs, hook], {
            encoding: 'utf8',
            input: JSON.stringify({ cwd: join(root, subdir), stop_hook_active: active })
        }))
    };
}

test('docs-only changes do not require new tests or reformat legacy tests', t => {
    const f = fixture(t);
    f.write('README.md', 'Documentation only.');
    assert.deepEqual(f.run(), {});
});

test('missing tests block once and report instead of looping', t => {
    const f = fixture(t);
    f.productionChange();
    assert.match(f.run().reason, /no xUnit test/);
    const retry = f.run(true);
    assert.equal(retry.decision, undefined);
    assert.match(retry.systemMessage, /one retry/);
});

test('a new AAA test satisfies committed production changes, even from a subdirectory', t => {
    const f = fixture(t);
    f.productionChange();
    f.git('add', 'src/Example.cs');
    f.git('commit', '-qm', 'Production behavior');
    f.appendTest(organizedTest);
    assert.deepEqual(f.run(false, 'src'), {});
});

test('the first changed test must use AAA in order', t => {
    const f = fixture(t);
    f.appendTest(organizedTest.replace('// Act', '// Assert').replace(/\/\/ Assert\n        Assert/, '// Act\n        Assert'));
    const output = f.run();
    assert.equal(output.decision, 'block');
    assert.match(output.reason, /Arrange, \/\/ Act, \/\/ Assert/);
    assert.match(output.reason, /NewTest/);
    assert.doesNotMatch(output.reason, /OldTest/);
});

test('marker-shaped text inside raw strings does not count as AAA', t => {
    const f = fixture(t);
    f.productionChange();
    f.appendTest([
        '    [Fact]',
        '    public void RawString()',
        '    {',
        '        var text = """',
        '            // Arrange',
        '            // Act',
        '            // Assert',
        '            }',
        '            """;',
        '        Assert.NotEmpty(text);',
        '    }',
        ''
    ].join('\n'));
    const output = f.run();
    assert.equal(output.decision, 'block');
    assert.match(output.reason, /RawString/);
});

test('deleting a test or editing just a comment does not satisfy the gate', t => {
    const f = fixture(t);
    f.productionChange();
    f.write(testPath, oldTest.replace('        Assert', '        // Arrange\n        Assert'));
    assert.match(f.run().reason, /no xUnit test/);
    f.remove(testPath);
    assert.match(f.run().reason, /no xUnit test/);
});

test('an untracked production file and an untracked test are both checked', t => {
    const f = fixture(t);
    f.write('src/Added.cs', 'class Added { }');
    assert.equal(f.run().decision, 'block');
    f.write('tests/AutoSpan.Tests/NewTests.cs', 'class NewTests {\n' + organizedTest + '}\n');
    assert.deepEqual(f.run(), {});
});

test('a missing base warns without retrying', t => {
    const f = fixture(t);
    f.git('update-ref', '-d', 'refs/remotes/origin/main');
    assert.match(f.run().systemMessage, /origin\/main/);
});

test('a Task<int> package smoke entry point can provide a test with AAA sections', t => {
    const f = fixture(t);
    f.productionChange();
    f.write(smokePath, smokeProgram);
    assert.deepEqual(f.run(), {});
});

test('moving an unchanged Main to the smoke entry path does not count as a new scenario', t => {
    const f = fixture(t);
    const original = 'tests/AutoSpan.PackageSmoke/OldProgram.cs';
    f.write(original, smokeProgram);
    f.git('add', original);
    f.git('commit', '-qm', 'Existing smoke scenario');
    f.git('update-ref', 'refs/remotes/origin/main', 'HEAD');

    f.git('mv', original, smokePath);
    f.productionChange();

    assert.match(f.run().reason, /no xUnit test/);
});

test('braces and comment-like text inside interpolated and verbatim strings are ignored', t => {
    const f = fixture(t);
    const withStrings = organizedTest.replace('        var actual = service.Value();', [
        '        var label = $"{{ // Arrange }} {expected}";',
        '        var verbatim = @"',
        '        // Assert',
        '        }";',
        '        var actual = service.Value();'
    ].join('\n'));

    f.productionChange();
    f.appendTest(withStrings.replace('        // Assert\n        Assert.Equal', '        Assert.Equal'));

    assert.match(f.run().reason, /Use \/\/ Arrange/);
    f.appendTest(withStrings);
    assert.deepEqual(f.run(), {});
});

test('a shared deadline warns instead of blocking after successive Git steps', t => {
    const f = fixture(t);
    f.productionChange();
    const clock = 'clock.mjs';
    f.write(clock, [
        "import { performance } from 'node:perf_hooks';",
        "let now = 0;",
        "Object.defineProperty(performance, 'now', { value: () => (now += 3000) });"
    ].join('\n'));

    const output = f.run(false, '', ['--import', join(f.root, clock)]);

    assert.equal(output.decision, undefined);
    assert.match(output.systemMessage, /time budget/);
});

test('both agent configurations launch the same guard from a directory with spaces', t => {
    const f = fixture(t);
    const root = mkdtempSync(join(tmpdir(), 'autospan config path '));
    t.after(() => rmSync(root, { recursive: true, force: true }));
    const currentRoot = dirname(dirname(hook));
    f.productionChange();
    const configuredRoot = f.git('rev-parse', '--show-toplevel');
    const nested = join(configuredRoot, 'src');
    const input = JSON.stringify({ cwd: nested, stop_hook_active: false });
    const codex = JSON.parse(readFileSync(join(currentRoot, '.codex/hooks.json'), 'utf8')).hooks.Stop[0].hooks[0];
    const claude = JSON.parse(readFileSync(join(currentRoot, '.claude/settings.json'), 'utf8')).hooks.Stop[0].hooks[0];
    assert.match(codex.command, /scripts\/check-agent-tests\.mjs/);
    const relocated = join(root, 'scripts', 'check-agent-tests.mjs');
    mkdirSync(dirname(relocated), { recursive: true });
    writeFileSync(relocated, readFileSync(hook));
    const expandedArgs = claude.args.map(arg => arg.replace(
        '$' + '{CLAUDE_PROJECT_DIR}',
        root
    ));
    const expected = JSON.parse(execFileSync(process.execPath, [hook], { input, encoding: 'utf8' }));
    assert.deepEqual(JSON.parse(execFileSync(claude.command, expandedArgs, { input, encoding: 'utf8' })), expected);

    assert.equal(expected.decision, 'block');
    mkdirSync(join(configuredRoot, 'scripts'));
    writeFileSync(join(configuredRoot, 'scripts', 'check-agent-tests.mjs'), readFileSync(hook));
    if (process.platform !== 'win32') {
        const actual = execFileSync(codex.command, { shell: true, cwd: nested, input, encoding: 'utf8' });
        assert.deepEqual(JSON.parse(actual), expected);
    }
});
