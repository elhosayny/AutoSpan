import { execFileSync } from 'node:child_process';
import { lstatSync, readFileSync, realpathSync } from 'node:fs';
import { isAbsolute, relative, resolve } from 'node:path';
import { performance } from 'node:perf_hooks';

const SMOKE_ENTRY = 'tests/AutoSpan.PackageSmoke/Program.cs';
// Leave time to emit a warning before either agent's 10-second hook timeout.
const CHECK_BUDGET_MS = 7000;
const GIT_TIMEOUT_MS = 2500;
const SECTION_ORDER = ['Arrange', 'Act', 'Assert'];
const SOURCE = /^src\/.*\.cs$/i;
const TEST = /^tests\/AutoSpan\.Tests\/.*\.cs$/i;

function blank(token) {
    return token.replace(/[^\r\n]/g, ' ');
}

// Match AutoSpan's ordinary C# test declarations, not arbitrary languages or generated tests.
function testMethods(source, smoke) {
    const comments = [];
    const hidden = /\/\/[^\r\n]*|\/\*[\s\S]*?\*\/|("{3,})[\s\S]*?\1|@"(?:[^"]|"")*"|"(?:\\[\s\S]|[^"\\])*"|'(?:\\[\s\S]|[^'\\])*'/g;
    const masked = source.replace(hidden, (token, _, offset) => {
        if (token.startsWith('//') || token.startsWith('/*')) {
            const section = /^\/\/[ \t]*(Arrange|Act|Assert)(?:[ \t]*:.*|[ \t]*)$/.exec(token);
            const prefix = source.slice(source.lastIndexOf('\n', offset - 1) + 1, offset);
            comments.push({ offset, length: token.length, marker: prefix.trim() === '' ? section?.[1] : undefined });
        }

        return blank(token);
    });
    const starts = smoke
        ? [...masked.matchAll(/^[ \t]*(?:private|internal|public)?[ \t]*static[ \t]+(?:async[ \t]+)?(?:(?:System\.Threading\.Tasks\.)?Task(?:\s*<\s*int\s*>)?|void|int)[ \t]+Main\s*\(/gm)]
        : [...masked.matchAll(/^[ \t]*\[(?:Xunit\.)?(?:Fact|Theory)(?:Attribute)?(?=[\s(\],])/gm)];

    return starts.flatMap(({ index: start }, i) => {
        let from = start;
        if (!smoke) {
            from += masked.slice(from).search(/\S/);
            while (masked[from] === '[') {
                let depth = 1;
                for (from++; from < masked.length && depth; from++) {
                    if (masked[from] === '[') {
                        depth++;
                    } else if (masked[from] === ']') {
                        depth--;
                    }
                }
                while (/\s/.test(masked[from] ?? '')) {
                    from++;
                }
            }
        }

        const limit = starts[i + 1]?.index ?? masked.length;
        const signature = /\b([A-Za-z_]\w*)\s*\(/.exec(masked.slice(from, limit));
        if (!signature) {
            return [];
        }

        let close = from + signature.index + signature[0].length;
        let depth = 1;
        for (; close < limit && depth; close++) {
            if (masked[close] === '(') {
                depth++;
            } else if (masked[close] === ')') {
                depth--;
            }
        }

        const opening = /\{|=>|;/.exec(masked.slice(close, limit));
        if (!opening || opening[0] === ';') {
            return [];
        }

        const body = close + opening.index;
        let end = limit;
        if (opening[0] === '{') {
            depth = 1;
            for (end = body + 1; end < limit && depth; end++) {
                if (masked[end] === '{') {
                    depth++;
                } else if (masked[end] === '}') {
                    depth--;
                }
            }
        } else {
            const semicolon = masked.indexOf(';', body);
            end = semicolon >= 0 && semicolon < limit ? semicolon + 1 : limit;
        }

        const localComments = comments.filter(c => c.offset >= start && c.offset < end);
        let cursor = start;
        let code = '';
        for (const comment of localComments) {
            code += source.slice(cursor, comment.offset).replace(/\s+$/, '') + ' ';
            cursor = comment.offset + comment.length;
        }
        code += source.slice(cursor, end);
        const sections = localComments.filter(c => c.offset > body && c.marker).map(c => c.marker);
        // Keep string contents significant, but ignore whitespace between tokens.
        const fingerprint = code.replace(hidden, token => JSON.stringify(token))
            .replace(/"(?:\\[\s\S]|[^"\\])*"|\s+/g, token => token.startsWith('"') ? token : '');
        const first = sections.indexOf(SECTION_ORDER[0]);
        const second = sections.indexOf(SECTION_ORDER[1]);
        const last = sections.indexOf(SECTION_ORDER[2]);
        return [{ name: signature[1], fingerprint, arranged: first >= 0 && second > first && last > second }];
    });
}

function readDelta(cwd) {
    const deadline = performance.now() + CHECK_BUDGET_MS;
    const remaining = () => {
        const milliseconds = Math.floor(deadline - performance.now());
        if (milliseconds <= 0) {
            throw new Error('Test delta check exceeded its time budget.');
        }
        return milliseconds;
    };
    const git = (...args) => execFileSync('git', args, {
        cwd, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'],
        timeout: Math.min(GIT_TIMEOUT_MS, remaining())
    });
    cwd = realpathSync(git('rev-parse', '--show-toplevel').trim());
    const base = git('merge-base', 'HEAD', 'refs/remotes/origin/main').trim();
    const delta = git('diff', '--name-status', '-z', '--find-renames', base, '--').split('\0');
    const changed = new Map();
    for (let i = 0; delta[i];) {
        const status = delta[i++];
        const original = delta[i++];
        const path = /^[RC]/.test(status) ? delta[i++] : original;
        changed.set(path, status === 'A' ? null : original);
    }
    for (const path of git('ls-files', '--others', '--exclude-standard', '-z').split('\0').filter(Boolean)) {
        if (!changed.has(path)) {
            changed.set(path, null);
        }
    }

    const tests = [];
    for (const [path, original] of changed) {
        if (!TEST.test(path) && path !== SMOKE_ENTRY) {
            continue;
        }

        const file = resolve(cwd, path);
        if (!lstatSync(file, { throwIfNoEntry: false })?.isFile()) {
            continue;
        }

        const localPath = relative(cwd, realpathSync(file));
        if (isAbsolute(localPath) || localPath === '..' || /^\.\.[/\\]/.test(localPath)) {
            continue;
        }

        remaining();
        const smoke = path === SMOKE_ENTRY;
        const previous = original === null ? '' : git('show', base + ':' + original);
        const baseline = new Set(testMethods(previous, smoke).map(test => test.fingerprint));
        for (const test of testMethods(readFileSync(file, 'utf8'), smoke)) {
            if (!baseline.has(test.fingerprint)) {
                tests.push({ path, ...test });
            }
        }
    }

    const sourceChanged = [...changed].some(([path, original]) =>
        SOURCE.test(path) || (original !== null && SOURCE.test(original)));
    remaining();
    return { sourceChanged, tests };
}

function evaluate(input) {
    const { sourceChanged, tests } = readDelta(input.cwd);
    const problems = [];
    if (sourceChanged && tests.length === 0) {
        problems.push('Production C# changed but no xUnit test or package smoke scenario changed. Add or update a test that would fail without the behavior change.');
    }

    const malformed = tests.filter(test => !test.arranged);
    if (malformed.length > 0) {
        const locations = malformed.slice(0, 5)
            .map(test => test.path.replace(/[^\w./-]/g, '?') + ' (' + test.name + ')').join(', ');
        problems.push('Use // Arrange, // Act, // Assert in that order in each new or behaviorally edited test: ' + locations + '.');
    }

    if (problems.length === 0) {
        return {};
    }
    if (input.stop_hook_active) {
        return { systemMessage: 'Test hook stopped after one retry. ' + problems.join(' ') };
    }
    return {
        decision: 'block',
        reason: problems.join(' ') + ' Run dotnet test. Do not add dummy assertions; if existing coverage is sufficient or testing is blocked, explain why.'
    };
}

try {
    const input = JSON.parse(readFileSync(0, 'utf8'));
    console.log(JSON.stringify(evaluate(input)));
} catch {
    console.log(JSON.stringify({
        systemMessage: 'Could not check the test delta. Verify Git, Node.js, and the local origin/main ref. Large diffs may exceed the hook time budget.'
    }));
}
