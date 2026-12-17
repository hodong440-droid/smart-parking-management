// No npm install, SQL Server, browser or user configuration required.
const { spawnSync } = require('node:child_process');
const { readFileSync, readdirSync } = require('node:fs');
const { join, resolve } = require('node:path');
process.chdir(resolve(__dirname, '..'));

function run(program, args) {
  const result = spawnSync(program, args, { stdio: 'inherit' });
  if (result.error) throw result.error;
  if (result.status !== 0) process.exit(result.status ?? 1);
}

function stage(name, action) {
  console.log(process.env.GITHUB_ACTIONS ? '::group::' + name : '--- ' + name);
  action();
  if (process.env.GITHUB_ACTIONS) console.log('::endgroup::');
}

function* scripts(dir) {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const file = join(dir, entry.name);
    if (entry.isDirectory() && !['node_modules', 'bin', 'obj'].includes(entry.name)) {
      yield* scripts(file);
    } else if (entry.isFile() && /\.[cm]?js$/i.test(entry.name)) {
      yield file;
    }
  }
}

const node = readFileSync('.node-version', 'utf8').trim();
if (process.versions.node !== node) throw new Error('Cần Node.js ' + node);
stage('JavaScript', () => {
  const files = [...scripts('wwwroot/js'), ...scripts('tests')];
  for (const file of files) run(process.execPath, ['--check', file]);
  console.log('PASS JS', files.length);
});
stage('Đánh giá ngoại tuyến', () => run(process.execPath, ['tests/Acceptance/evaluate.test.cjs']));
const rules = 'tests/Rules/Rules.csproj';
stage('Release', () => run('dotnet', ['build', rules, '-c', 'Release', '--nologo']));
stage('Rules', () => run('dotnet', ['run', '--project', rules, '-c', 'Release', '--no-build']));
